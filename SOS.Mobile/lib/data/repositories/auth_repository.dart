abstract interface class AuthRepository {
  Future<Map<String, dynamic>> login(String email, String password);
  Future<Map<String, dynamic>> refreshToken(String refreshToken);
  Future<void> register(
    String fullName,
    String phone,
    String email,
    String password,
  );
  Future<void> verifyOtp(String email, String otp);
  Future<void> requestPasswordReset(String email);
  Future<String> verifyForgotPasswordOtp(String email, String otp);
  Future<void> resetPassword(String email, String resetToken, String newPassword, String confirmPassword);
  Future<void> changePassword(String currentPassword, String newPassword, String confirmPassword);
}
