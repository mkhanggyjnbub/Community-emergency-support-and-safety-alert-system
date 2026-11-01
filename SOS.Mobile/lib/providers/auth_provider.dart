import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../models/app_failure.dart';
import '../models/password_status.dart';
import 'session_provider.dart';

class AuthProvider extends ChangeNotifier {
  AuthProvider({
    required this.repository,
    required SessionProvider sessionProvider,
  }) : _sessionProvider = sessionProvider;

  final AuthRepository repository;
  final SessionProvider _sessionProvider;

  bool _isLoading = false;
  String? _error;
  int? _retryAfterSeconds;
  bool _disposed = false;
  bool _resetSessionExpired = false;
  bool get resetSessionExpired => _resetSessionExpired;
  int? get retryAfterSeconds => _retryAfterSeconds;

  bool get isLoading => _isLoading;
  bool get isSubmitting => _isLoading;
  String? get error => _error;
  String? get errorMessage => _error;
  String? get accessToken => _sessionProvider.accessToken;
  Future<PasswordStatus> getPasswordStatus() => repository.getPasswordStatus();

  Future<bool> loginWithGoogle([String? existingPassword]) async {
    if (_isLoading) return false;
    _begin();
    try {
      final result = await repository.loginWithGoogle(existingPassword);
      if (result == null) {
        _succeed();
        return false;
      }
      await _sessionProvider.establishSession(
        result.user,
        result.accessToken,
        refreshToken: result.refreshToken,
      );
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<bool> login(String email, String password) async {
    if (_isLoading) return false;
    _begin();
    try {
      final result = await repository.login(email, password);
      await _sessionProvider.establishSession(
        result.user,
        result.accessToken,
        refreshToken: result.refreshToken,
      );
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<bool> register(
    String fullName,
    String phone,
    String email,
    String password,
  ) async {
    if (_isLoading) return false;
    _begin();
    try {
      await repository.register(fullName, phone, email, password);
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<bool> verifyOtp(String email, String otp) async {
    if (_isLoading) return false;
    _begin();
    try {
      await repository.verifyOtp(email, otp);
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<bool> resendRegistrationOtp(String email) async {
    if (_isLoading) return false;
    _begin();
    try {
      await repository.resendRegistrationOtp(email);
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<bool> requestPasswordReset(String email) async {
    if (_isLoading) return false;
    _begin();
    try {
      await repository.requestPasswordReset(email);
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<String?> verifyForgotPasswordOtp(String email, String otp) async {
    if (_isLoading) return null;
    _begin();
    try {
      final token = await repository.verifyForgotPasswordOtp(email, otp);
      _succeed();
      return token;
    } catch (error) {
      _fail(error);
      return null;
    }
  }

  Future<bool> resetPassword(
    String email,
    String resetToken,
    String newPassword,
    String confirmPassword,
  ) async {
    if (_isLoading) return false;
    _begin();
    try {
      await repository.resetPassword(
        email,
        resetToken,
        newPassword,
        confirmPassword,
      );
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<bool> changePassword(
    String currentPassword,
    String newPassword,
    String confirmPassword,
  ) async {
    if (_isLoading) return false;
    _begin();
    try {
      await repository.changePassword(
        currentPassword,
        newPassword,
        confirmPassword,
      );
      await _sessionProvider.signOut();
      _succeed();
      return true;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  Future<void> logout() async {
    if (_isLoading) return;
    _begin();
    try {
      await _sessionProvider.signOut(repository);
      _succeed();
    } catch (error) {
      _fail(error);
      rethrow;
    }
  }

  void _begin() {
    _isLoading = true;
    _error = null;
    _retryAfterSeconds = null;
    _resetSessionExpired = false;
    if (!_disposed) notifyListeners();
  }

  void _succeed() {
    _isLoading = false;
    _error = null;
    if (!_disposed) notifyListeners();
  }

  void _fail(Object error) {
    _isLoading = false;
    _error = error is AppFailure
        ? error.message
        : error.toString().replaceFirst('Exception: ', '');
    _retryAfterSeconds = error is AppFailure ? error.retryAfterSeconds : null;
    _resetSessionExpired = error is AppFailure && error.statusCode == 410;
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    super.dispose();
  }
}
