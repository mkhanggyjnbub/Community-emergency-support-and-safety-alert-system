import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../data/repositories/session_repository.dart';
import '../models/app_failure.dart';
import '../models/user_model.dart';
import '../utils/jwt_access_token.dart';

enum SessionState { initializing, authenticated, unauthenticated, error }

class SessionProvider extends ChangeNotifier {
  SessionProvider(this._repository);

  final SessionRepository _repository;
  bool _disposed = false;

  SessionState state = SessionState.initializing;
  UserModel? currentUser;
  String? accessToken;
  String? errorMessage;

  Future<void> initialize() async {
    state = SessionState.initializing;
    errorMessage = null;
    _notify();
    try {
      final user = await _repository.readCurrentUser();
      final storedAccessToken = await _repository.readAccessToken();
      if (_disposed) return;
      final tokenUserId = storedAccessToken == null
          ? null
          : JwtAccessToken.activeSubject(storedAccessToken);
      final hasDevelopmentSession =
          kDebugMode && user != null && storedAccessToken?.isNotEmpty == true;
      currentUser = user;
      state = user != null && (tokenUserId == user.id || hasDevelopmentSession)
          ? SessionState.authenticated
          : SessionState.unauthenticated;
      accessToken = state == SessionState.authenticated
          ? storedAccessToken
          : null;
    } catch (_) {
      if (_disposed) return;
      currentUser = null;
      accessToken = null;
      state = SessionState.error;
      errorMessage = 'Unable to restore your session.';
    }
    _notify();
  }

  Future<bool> attemptRefresh(AuthRepository authRepository) async {
    final repository = _repository;
    if (repository is! RefreshTokenSessionRepository) return false;
    final refreshRepository = repository as RefreshTokenSessionRepository;
    final refreshToken = await refreshRepository.readRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) return false;

    try {
      final result = await authRepository.refreshToken(refreshToken);
      await establishSession(
        result.user,
        result.accessToken,
        refreshToken: result.refreshToken,
      );
      return true;
    } on AppFailure catch (error) {
      if (error.kind == FailureKind.unauthorized ||
          error.kind == FailureKind.validation) {
        await signOut();
      }
      return false;
    } catch (_) {
      return false;
    }
  }

  Future<void> establishSession(
    UserModel user,
    String accessToken, {
    String? refreshToken,
  }) async {
    if (JwtAccessToken.activeSubject(accessToken) != user.id) {
      throw StateError('Access token does not belong to the signed-in user.');
    }
    await _repository.establishSession(user, accessToken);
    if (refreshToken != null && _repository is RefreshTokenSessionRepository) {
      await (_repository as RefreshTokenSessionRepository).writeRefreshToken(
        refreshToken,
      );
    }
    if (_disposed) return;
    currentUser = user;
    this.accessToken = accessToken;
    state = SessionState.authenticated;
    errorMessage = null;
    _notify();
  }

  Future<void> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool useContactSettings,
    required bool shareLiveLocation,
  }) async {
    final updatedUser = await _repository.updateSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
      notifyContacts: notifyContacts,
      useContactSettings: useContactSettings,
      shareLiveLocation: shareLiveLocation,
    );
    if (_disposed) return;
    currentUser = updatedUser;
    _notify();
  }

  Future<void> refreshProfile() async {
    final user = await _repository.readCurrentUser();
    if (_disposed) return;
    currentUser = user;
    state = user == null
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    _notify();
  }

  Future<void> updateUserLocally(UserModel updatedUser) async {
    final repository = _repository;
    if (repository is MutableSessionRepository) {
      await (repository as MutableSessionRepository).writeCurrentUser(
        updatedUser,
      );
    }
    if (_disposed) return;
    currentUser = updatedUser;
    _notify();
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

  Future<void> signOut() async {
    await _repository.clearSession();
    if (_disposed) return;
    currentUser = null;
    accessToken = null;
    state = SessionState.unauthenticated;
    errorMessage = null;
    _notify();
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
