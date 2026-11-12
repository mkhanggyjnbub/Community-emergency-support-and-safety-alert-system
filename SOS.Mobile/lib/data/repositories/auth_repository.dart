import '../../models/pending_registration.dart';
import '../../models/login_result.dart';
import '../../models/password_status.dart';

abstract interface class AuthRepository {
  Future<PasswordStatus> getPasswordStatus();
  Future<LoginResult> login(String email, String password);
  Future<LoginResult?> loginWithGoogle([String? existingPassword]);
  Future<void> logout(String token);
  Future<LoginResult> refreshToken(String refreshToken);
  Future<void> register(
    String fullName,
    String phone,
    String email,
    String password,
  );
  Future<void> verifyOtp(String email, String otp);
  Future<void> resendRegistrationOtp(String email);
  Future<void> requestPasswordReset(String email);
  Future<String> verifyForgotPasswordOtp(String email, String otp);
  Future<void> resetPassword(
    String email,
    String resetToken,
    String newPassword,
    String confirmPassword,
  );
  Future<void> changePassword(
    String currentPassword,
    String newPassword,
    String confirmPassword,
  );
}

// Optional capability for validating an existing access token without rotating it.
abstract interface class AuthSessionValidator {
  Future<String> validateSession();
}

// Optional capability; existing offline/demo repositories need not implement recovery.
abstract interface class RegistrationRecoveryRepository {
  Future<PendingRegistration?> readPendingRegistration();
  Future<void> discardPendingRegistration();
  String? get registrationRecoveryWarning;
}
