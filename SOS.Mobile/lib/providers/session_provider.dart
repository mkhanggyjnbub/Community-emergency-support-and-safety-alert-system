import 'package:flutter/foundation.dart';

import '../data/repositories/session_repository.dart';
import '../models/user_model.dart';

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
      currentUser = user;
      final hasDevelopmentSession = kDebugMode && user != null;
      state =
          user == null ||
              (accessToken?.isEmpty != false && !hasDevelopmentSession)
          ? SessionState.unauthenticated
          : SessionState.authenticated;
    } catch (_) {
      if (_disposed) return;
      currentUser = null;
      state = SessionState.error;
      errorMessage = 'Unable to restore your session.';
    }
    _notify();
  }

  Future<void> establishSession(UserModel user, String accessToken) async {
    await _repository.establishSession(user, accessToken);
    if (_disposed) return;
    currentUser = user;
    state = SessionState.authenticated;
    errorMessage = null;
    _notify();
  }

  Future<void> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
  }) async {
    final updatedUser = await _repository.updateSosSettings(
      message: message,
      autoRecordEvidence: autoRecordEvidence,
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
