import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../data/repositories/session_repository.dart';
import '../models/app_failure.dart';
import '../models/user_model.dart';
import '../utils/jwt_access_token.dart';

enum SessionState {
  initializing,
  authenticated,
  authenticatedOffline,
  unauthenticated,
  error,
}

class SessionProvider extends ChangeNotifier {
  SessionProvider(this._repository);

  final SessionRepository _repository;
  Future<void> Function()? beforeSignOut;
  bool _disposed = false;
  int _sessionVersion = 0;
  bool _signingOut = false;
  Future<bool>? _refreshFuture;
  Future<void> _sessionMutation = Future.value();
  UserModel? _unpersistedUser;
  int? _unpersistedVersion;
  int get sessionVersion => _sessionVersion;

  SessionState state = SessionState.initializing;
  UserModel? currentUser;
  String? accessToken;
  String? errorMessage;

  bool get hasAuthenticatedSession =>
      state == SessionState.authenticated ||
      state == SessionState.authenticatedOffline;

  bool get canUseRemoteServices => state == SessionState.authenticated;

  Future<void> initialize() async {
    if (_disposed || _signingOut) return;
    final version = _sessionVersion;
    state = SessionState.initializing;
    errorMessage = null;
    _notify();
    try {
      final user = await _repository.readCurrentUser();
      final storedAccessToken = await _repository.readAccessToken();
      if (_disposed || _signingOut || version != _sessionVersion) return;
      final tokenUserId = storedAccessToken == null
          ? null
          : JwtAccessToken.activeSubject(storedAccessToken);
      currentUser = user;
      // Local token inspection restores cached/offline access only. The backend
      // must confirm the session before remote services are enabled.
      state = user != null && tokenUserId == user.id
          ? SessionState.authenticatedOffline
          : SessionState.unauthenticated;
      accessToken = null;
    } catch (_) {
      if (_disposed || _signingOut || version != _sessionVersion) return;
      currentUser = null;
      accessToken = null;
      state = SessionState.error;
      errorMessage = 'Unable to restore your session.';
    }
    _notify();
  }

  Future<bool> restoreOfflineSession() async {
    if (_disposed || _signingOut || state != SessionState.unauthenticated) {
      return false;
    }
    final version = _sessionVersion;
    final repository = _repository;
    if (repository is! RefreshTokenSessionRepository) return false;
    final refreshRepository = repository as RefreshTokenSessionRepository;

    try {
      final user = currentUser ?? await repository.readCurrentUser();
      final refreshToken = await refreshRepository.readRefreshToken();
      final storedAccessToken = await repository.readAccessToken();
      if (_disposed || _signingOut || version != _sessionVersion) return false;
      if (user == null || refreshToken == null || refreshToken.isEmpty) {
        return false;
      }
      final tokenOwner = storedAccessToken == null
          ? null
          : JwtAccessToken.subject(storedAccessToken);
      if (tokenOwner != user.id) return false;
      currentUser = user;
      accessToken = null;
      state = SessionState.authenticatedOffline;
      errorMessage = null;
      _notify();
      return true;
    } catch (_) {
      if (_disposed || _signingOut || version != _sessionVersion) return false;
      currentUser = null;
      accessToken = null;
      state = SessionState.error;
      errorMessage = 'Unable to restore your offline session.';
      _notify();
      return false;
    }
  }

  Future<void> useOfflineSession() async {
    if (_disposed || _signingOut) return;
    if (state == SessionState.authenticated && currentUser != null) {
      state = SessionState.authenticatedOffline;
      accessToken = null;
      _notify();
    } else if (state == SessionState.unauthenticated) {
      await restoreOfflineSession();
    }
  }

  Future<bool> validateOnlineSession(AuthRepository auth) async {
    if (_disposed || _signingOut) return false;
    final version = _sessionVersion;
    final user = currentUser;
    final token = await _repository.readAccessToken();
    if (_disposed || _signingOut || version != _sessionVersion) return false;
    if (user != null &&
        token != null &&
        JwtAccessToken.activeSubject(token) == user.id &&
        auth is AuthSessionValidator) {
      try {
        final owner = await (auth as AuthSessionValidator).validateSession();
        if (_disposed || _signingOut || version != _sessionVersion) {
          return false;
        }
        if (owner != user.id) {
          await signOut();
          return false;
        }
        final confirmedToken = await _repository.readAccessToken();
        if (_disposed || _signingOut || version != _sessionVersion) {
          return false;
        }
        if (confirmedToken != null &&
            JwtAccessToken.activeSubject(confirmedToken) == user.id) {
          accessToken = confirmedToken;
          state = SessionState.authenticated;
          errorMessage = null;
          _notify();
          return true;
        }
      } on AppFailure catch (error) {
        if (error.kind != FailureKind.unauthorized) rethrow;
        final refreshed = await attemptRefresh(
          auth,
          throwOnTransientError: true,
        );
        if (!refreshed && version == _sessionVersion) await signOut();
        return refreshed;
      }
    }
    return attemptRefresh(auth, throwOnTransientError: true);
  }

  Future<bool> attemptRefresh(
    AuthRepository authRepository, {
    bool throwOnTransientError = false,
  }) async {
    if (_signingOut || _disposed) return false;
    if (_refreshFuture != null) return _refreshFuture!;
    final pending = _attemptRefresh(authRepository, throwOnTransientError);
    _refreshFuture = pending;
    try {
      return await pending;
    } finally {
      if (identical(_refreshFuture, pending)) _refreshFuture = null;
    }
  }

  Future<bool> _attemptRefresh(
    AuthRepository authRepository,
    bool throwOnTransientError,
  ) async {
    final version = _sessionVersion;
    final repository = _repository;
    if (repository is! RefreshTokenSessionRepository) return false;
    final refreshRepository = repository as RefreshTokenSessionRepository;
    final refreshToken = await refreshRepository.readRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) return false;

    try {
      final result = await authRepository.refreshToken(refreshToken);
      if (_disposed || _signingOut || version != _sessionVersion) return false;
      if (currentUser != null && currentUser!.id != result.user.id) {
        await signOut();
        return false;
      }
      await _persistSession(
        result.user,
        result.accessToken,
        version,
        refreshToken: result.refreshToken,
      );
      return !_disposed && version == _sessionVersion;
    } on AppFailure catch (error) {
      if (error.kind == FailureKind.unauthorized ||
          error.kind == FailureKind.validation) {
        if (version == _sessionVersion) await signOut();
      } else if (throwOnTransientError) {
        rethrow;
      }
      return false;
    } catch (_) {
      if (throwOnTransientError) rethrow;
      return false;
    }
  }

  Future<void> establishSession(
    UserModel user,
    String accessToken, {
    String? refreshToken,
  }) async {
    _signingOut = false;
    final version = ++_sessionVersion;
    await _persistSession(
      user,
      accessToken,
      version,
      refreshToken: refreshToken,
    );
  }

  Future<void> _persistSession(
    UserModel user,
    String accessToken,
    int version, {
    String? refreshToken,
  }) async {
    if (JwtAccessToken.activeSubject(accessToken) != user.id) {
      throw StateError('Access token does not belong to the signed-in user.');
    }
    final persistedUser = _preserveLocalSosSettings(user);
    await _mutateSession(() async {
      if (_disposed || version != _sessionVersion) return;
      await _repository.establishSession(persistedUser, accessToken);
      if (refreshToken != null &&
          _repository is RefreshTokenSessionRepository) {
        await (_repository as RefreshTokenSessionRepository).writeRefreshToken(
          refreshToken,
        );
      }
    });
    if (_disposed || version != _sessionVersion) return;
    currentUser = persistedUser;
    this.accessToken = accessToken;
    state = SessionState.authenticated;
    errorMessage = null;
    _notify();
  }

  UserModel _preserveLocalSosSettings(UserModel remoteUser) {
    final localUser = currentUser;
    if (localUser == null ||
        localUser.id != remoteUser.id ||
        localUser.sosSettingsUpdatedAt == null) {
      return remoteUser;
    }
    return remoteUser.copyWith(
      contentTemplate: localUser.contentTemplate,
      countdownSeconds: localUser.countdownSeconds,
      autoRecordEvidence: localUser.autoRecordEvidence,
      notifyContacts: localUser.notifyContacts,
      notifySafetyCircle: localUser.notifySafetyCircle,
      useContactSettings: localUser.useContactSettings,
      sosSettingsUpdatedAt: localUser.sosSettingsUpdatedAt,
    );
  }

  Future<void> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  }) async {
    final updatedUser = await _repository.updateSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
      notifyContacts: notifyContacts,
      notifySafetyCircle: notifySafetyCircle,
      useContactSettings: useContactSettings,
    );
    if (_disposed) return;
    currentUser = updatedUser;
    _notify();
  }

  Future<void> refreshProfile() async {
    final version = _sessionVersion;
    final before = currentUser;
    // Never replace a confirmed server response with the older disk snapshot
    // after a local write failure. A successful later profile save/GET repairs it.
    if (before != null &&
        before.id == _unpersistedUser?.id &&
        version == _unpersistedVersion)
      return;
    await _mutateSession(() async {
      if (_disposed ||
          _signingOut ||
          version != _sessionVersion ||
          !identical(before, currentUser))
        return;
      final user = await _repository.readCurrentUser();
      if (_disposed ||
          _signingOut ||
          version != _sessionVersion ||
          !identical(before, currentUser))
        return;
      currentUser = user;
      if (user == null) {
        state = SessionState.unauthenticated;
        accessToken = null;
      } else if (!hasAuthenticatedSession) {
        state = SessionState.unauthenticated;
      }
      _notify();
    });
  }

  Future<void> updateUserLocally(
    UserModel updatedUser, {
    int? expectedSessionVersion,
    bool Function()? shouldApply,
    bool publishOnPersistenceFailure = false,
  }) async {
    final version = expectedSessionVersion ?? _sessionVersion;
    bool current() =>
        !_disposed &&
        !_signingOut &&
        (shouldApply?.call() ?? true) &&
        version == _sessionVersion &&
        currentUser?.id == updatedUser.id;
    if (!current()) return;
    await _mutateSession(() async {
      if (!current()) return;
      final repository = _repository;
      try {
        if (repository is MutableSessionRepository) {
          await (repository as MutableSessionRepository).writeCurrentUser(
            updatedUser,
          );
        }
      } catch (_) {
        if (current() && publishOnPersistenceFailure) {
          _unpersistedUser = updatedUser;
          _unpersistedVersion = version;
          currentUser = updatedUser;
          _notify();
        }
        rethrow;
      }
      if (!current()) return;
      _unpersistedUser = null;
      _unpersistedVersion = null;
      currentUser = updatedUser;
      _notify();
    });
  }

  Future<void> applyContactSmsContent(
    String ownerUserId,
    String content,
    DateTime updatedAt,
  ) async {
    final user = currentUser;
    if (_disposed || user == null || user.id != ownerUserId) return;
    // ContactRepository has already committed the message to SQLite. Updating
    // session state must not perform a second write or replace the SOS revision
    // with a local contact revision.
    currentUser = user.copyWith(contentTemplate: content);
    _notify();
  }

  Future<void> signOut([AuthRepository? auth]) async {
    if (_signingOut) return;
    // Renew an expired access token before revoking its session when online.
    if (auth != null && !_signingOut) {
      final accessToken = await _repository.readAccessToken();
      if (accessToken != null &&
          JwtAccessToken.activeSubject(accessToken) == null) {
        await attemptRefresh(auth);
      }
    }
    _signingOut = true;
    // Đánh dấu phiên cũ hết hiệu lực trước mọi bước bất đồng bộ của đăng xuất.
    // Một phiên đăng nhập mới không được bị thao tác xóa của phiên cũ ghi đè.
    final version = ++_sessionVersion;
    try {
      await beforeSignOut?.call();
    } catch (_) {
      // Local sign-out must continue if push token removal cannot reach the API.
    }
    if (_disposed || version != _sessionVersion) return;
    if (auth != null) {
      final token = await _repository.readAccessToken();
      if (_disposed || version != _sessionVersion) return;
      if (token != null) {
        try {
          await auth.logout(token);
        } catch (_) {
          // ignore network errors on logout to ensure local session is cleared
        }
      }
    }
    await _mutateSession(() async {
      if (version == _sessionVersion) await _repository.clearSession();
    });
    if (_disposed || version != _sessionVersion) return;
    currentUser = null;
    accessToken = null;
    state = SessionState.unauthenticated;
    errorMessage = null;
    _notify();
  }

  Future<void> _mutateSession(Future<void> Function() mutation) {
    final pending = _sessionMutation.then((_) => mutation());
    // Retain serialization even if one write fails; return the failure to its caller.
    _sessionMutation = pending.then((_) {}, onError: (Object error) {});
    return pending;
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}
