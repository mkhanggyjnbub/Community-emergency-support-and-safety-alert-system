import '../models/pending_registration.dart';
import 'package:flutter/foundation.dart';

import '../data/repositories/auth_repository.dart';
import '../models/app_failure.dart';
import '../models/device_login_verification.dart';
import '../models/password_status.dart';
import 'session_provider.dart';

class AuthProvider extends ChangeNotifier {
  AuthProvider({
    required this.repository,
    required SessionProvider sessionProvider,
  }) : _sessionProvider = sessionProvider;

  final AuthRepository repository;
  final SessionProvider _sessionProvider;
  DeviceLoginVerification? deviceLoginVerification;
  bool deviceLoginOtpSent = false;
  bool _checkingDeviceLogin = false;

  PendingRegistration? pendingRegistration;
  String? registrationRecoveryWarning;
  int _registrationRevision = 0;
  Future<void> restorePendingRegistration() async {
    final repository = this.repository;
    if (repository is! RegistrationRecoveryRepository) return;
    final revision = ++_registrationRevision;
    try {
      final pending = await (repository as RegistrationRecoveryRepository)
          .readPendingRegistration();
      if (_disposed || revision != _registrationRevision) return;
      pendingRegistration = pending;
      registrationRecoveryWarning =
          (repository as RegistrationRecoveryRepository)
              .registrationRecoveryWarning;
    } catch (_) {
      if (_disposed || revision != _registrationRevision) return;
      registrationRecoveryWarning =
          'Could not restore email verification. Please try again.';
    }
    if (!_disposed) notifyListeners();
  }

  Future<bool> cancelPendingRegistration() async {
    if (_isLoading) return false;
    final recovery = repository;
    if (recovery is! RegistrationRecoveryRepository) return true;
    _registrationRevision++;
    try {
      await (recovery as RegistrationRecoveryRepository)
          .discardPendingRegistration();
      if (_disposed) return false;
      pendingRegistration = null;
      registrationRecoveryWarning = null;
      notifyListeners();
      return true;
    } catch (_) {
      if (!_disposed) {
        registrationRecoveryWarning =
            'Could not remove saved verification. Please retry.';
        notifyListeners();
      }
      return false;
    }
  }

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
    } on DeviceLoginVerification catch (verification) {
      _beginDeviceVerification(verification);
      return false;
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
    } on DeviceLoginVerification catch (verification) {
      _beginDeviceVerification(verification);
      return false;
    } catch (error) {
      _fail(error);
      return false;
    }
  }

  void _beginDeviceVerification(DeviceLoginVerification verification) {
    deviceLoginVerification = verification;
    deviceLoginOtpSent = false;
    _succeed();
  }

  void cancelDeviceVerification() {
    if (_isLoading || _checkingDeviceLogin) return;
    deviceLoginVerification = null;
    deviceLoginOtpSent = false;
    _succeed();
  }

  Future<void> sendDeviceLoginOtp() async {
    final challenge = deviceLoginVerification;
    final source = repository;
    if (_isLoading || challenge == null || source is! DeviceLoginRepository) {
      return;
    }
    final devices = source as DeviceLoginRepository;
    _begin();
    try {
      await devices.sendDeviceLoginOtp(challenge);
      if (_disposed || deviceLoginVerification != challenge) return;
      deviceLoginOtpSent = true;
      _succeed();
    } catch (error) {
      if (_disposed || deviceLoginVerification != challenge) return;
      _fail(error);
    }
  }

  Future<void> completeDeviceVerification({
    String? otp,
    bool automatic = false,
  }) async {
    final challenge = deviceLoginVerification;
    final source = repository;
    if (_isLoading ||
        _checkingDeviceLogin ||
        challenge == null ||
        source is! DeviceLoginRepository) {
      return;
    }
    final devices = source as DeviceLoginRepository;
    _checkingDeviceLogin = true;
    if (!automatic) _begin();
    try {
      final result = await devices.completeDeviceLogin(challenge, otp);
      if (_disposed || deviceLoginVerification != challenge) return;
      if (result != null) {
        await _sessionProvider.establishSession(
          result.user,
          result.accessToken,
          refreshToken: result.refreshToken,
        );
        deviceLoginVerification = null;
        deviceLoginOtpSent = false;
      }
      if (!automatic || result != null) _succeed();
    } on AppFailure catch (error) {
      if (_disposed || deviceLoginVerification != challenge) return;
      if (error.statusCode == 401 || error.statusCode == 409) {
        deviceLoginVerification = null;
        deviceLoginOtpSent = false;
        _fail(error);
      } else if (!automatic) {
        _fail(error);
      }
    } catch (error) {
      if (!automatic && !_disposed) _fail(error);
    } finally {
      _checkingDeviceLogin = false;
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
      _registrationRevision++;
      await repository.register(fullName, phone, email, password);
      await restorePendingRegistration();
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
      _registrationRevision++;
      await repository.verifyOtp(email, otp);
      pendingRegistration = null;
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
      _registrationRevision++;
      await repository.resendRegistrationOtp(email);
      await restorePendingRegistration();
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
