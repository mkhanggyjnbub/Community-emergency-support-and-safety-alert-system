import '../../models/login_result.dart';

abstract interface class AuthRepository {
  Future<LoginResult> login(String email, String password);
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
