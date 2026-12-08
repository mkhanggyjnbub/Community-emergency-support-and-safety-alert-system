import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../data/repositories/session_repository.dart';
import '../models/staff_api_error.dart';
import '../models/staff_session.dart';
import '../services/google_sign_in_service.dart';
import 'session_provider.dart';

class AuthProvider extends ChangeNotifier {
  AuthProvider(this._repository, this._storage, this._session, this._google);

  final AuthRepository _repository;
  final SessionRepository _storage;
  final SessionProvider _session;
  final GoogleSignInService _google;
  bool _disposed = false;
  bool _signingIn = false;
  String? _error;
  String? _googleFeedback;

  bool get signingIn => _signingIn;
  String? get error => _error ?? _session.error;
  String? get googleFeedback => _googleFeedback;

  String get _platform => switch (defaultTargetPlatform) {
    TargetPlatform.android => 'android',
    TargetPlatform.iOS => 'ios',
    _ => 'web',
  };

  Future<void> signIn(String email, String password) => _signIn(() async {
    return _repository.login(
      email: email,
      password: password,
      platform: _platform,
      deviceIdentifier: await _storage.loginDeviceIdentifier(),
    );
  });

  Future<void> signInWithGoogle(String existingPassword) => _signIn(() async {
    final token = await _google.authenticate();
    if (_disposed) return null;
    if (token == null) {
      _googleFeedback =
          'Google sign-in was canceled or did not complete. Please try again.';
      return null;
    }
    return _repository.loginWithGoogle(
      idToken: token,
      platform: _platform,
      deviceIdentifier: await _storage.loginDeviceIdentifier(),
      existingPassword: existingPassword,
    );
  });

  Future<void> _signIn(Future<StaffSession?> Function() authenticate) async {
    if (_disposed || _signingIn || _session.signingOut || _session.restoring) {
      return;
    }
    _signingIn = true;
    _error = null;
    _googleFeedback = null;
    _session.dismissError();
    notifyListeners();
    try {
      final result = await authenticate();
      if (!_disposed && result != null) await _session.open(result);
    } catch (error) {
      _error = StaffApiError.messageFor(error);
    } finally {
      _signingIn = false;
      if (!_disposed) notifyListeners();
    }
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}
