import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../models/app_failure.dart';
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

  bool get isLoading => _isLoading;
  bool get isSubmitting => _isLoading;
  String? get error => _error;
  String? get errorMessage => _error;
  String? get accessToken => _sessionProvider.accessToken;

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

  Future<bool> requestPasswordReset(String email) async {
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
    _begin();
    try {
      await repository.changePassword(
        currentPassword,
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

  void _begin() {
    _isLoading = true;
    _error = null;
    notifyListeners();
  }

  void _succeed() {
    _isLoading = false;
    _error = null;
    notifyListeners();
  }

  void _fail(Object error) {
    _isLoading = false;
    _error = error is AppFailure
        ? error.message
        : error.toString().replaceFirst('Exception: ', '');
    notifyListeners();
  }
}
