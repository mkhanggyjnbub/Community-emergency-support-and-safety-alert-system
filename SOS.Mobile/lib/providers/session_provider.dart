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
  String? errorMessage;

  Future<void> initialize() async {
    state = SessionState.initializing;
    errorMessage = null;
    _notify();
    try {
      final user = await _repository.readCurrentUser();
      final accessToken = await _repository.readAccessToken();
      if (_disposed) return;
      final tokenUserId = accessToken == null
          ? null
          : JwtAccessToken.activeSubject(accessToken);
      final hasDevelopmentSession =
          kDebugMode && user != null && accessToken?.isNotEmpty == true;
      currentUser = user;
      state = user != null && (tokenUserId == user.id || hasDevelopmentSession)
          ? SessionState.authenticated
          : SessionState.unauthenticated;
    } catch (_) {
      if (_disposed) return;
      currentUser = null;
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
    state = SessionState.authenticated;
    errorMessage = null;
    _notify();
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
