import '../../models/user_model.dart';
import '../remote/auth_api.dart';
import 'auth_repository.dart';

class RemoteAuthRepository implements AuthRepository {
  const RemoteAuthRepository(this._authApi);

  final AuthApi _authApi;

  @override
  Future<Map<String, dynamic>> login(String email, String password) async {
    final response = await _authApi.login({
      'username': email,
      'password': password,
      'loginType': 'User',
    });

    if (response is Map<String, dynamic> && response['success'] == true) {
      return response['data'] as Map<String, dynamic>;
    }

    throw Exception(
      response is Map<String, dynamic> ? response['message'] : 'Login failed',
    );
  }

  @override
  Future<Map<String, dynamic>> refreshToken(String refreshToken) async {
    final response = await _authApi.refreshToken({
      'refreshToken': refreshToken,
    });

    if (response is Map<String, dynamic> && response['success'] == true) {
      return response['data'] as Map<String, dynamic>;
    }

    throw Exception(
      (response as Map<String, dynamic>?)?['message'] ?? 'Refresh failed',
    );
  }

  @override
  Future<void> register(
    String fullName,
    String phone,
    String email,
    String password,
  ) async {
    final response = await _authApi.register({
      'fullName': fullName,
      'phone': phone,
      'email': email,
      'password': password,
    });

    if (response is Map<String, dynamic> && response['success'] == true) {
      return;
    }

    throw Exception(
      (response as Map<String, dynamic>?)?['message'] ?? 'Registration failed',
    );
  }

  @override
  Future<void> verifyOtp(String email, String otp) async {
    final response = await _authApi.verifyOtp({'email': email, 'otp': otp});

    if (response is Map<String, dynamic> && response['success'] == true) {
      return;
    }

    throw Exception(
      (response as Map<String, dynamic>?)?['message'] ??
          'OTP Verification failed',
    );
  }

  @override
  Future<void> requestPasswordReset(String email) async {
    final response = await _authApi.forgotPassword({'email': email, 'loginType': 'User'});
    if (response is Map<String, dynamic> && response['success'] == true) return;
    throw Exception((response as Map<String, dynamic>?)?['message'] ?? 'Forgot password request failed');
  }

  @override
  Future<String> verifyForgotPasswordOtp(String email, String otp) async {
    final response = await _authApi.verifyForgotPasswordOtp({'email': email, 'otp': otp, 'loginType': 'User'});
    if (response is Map<String, dynamic> && response['success'] == true) {
      return response['data']['resetToken'] as String;
    }
    throw Exception((response as Map<String, dynamic>?)?['message'] ?? 'OTP Verification failed');
  }

  @override
  Future<void> resetPassword(String email, String resetToken, String newPassword, String confirmPassword) async {
    final response = await _authApi.resetPassword({
      'email': email,
      'resetToken': resetToken,
      'newPassword': newPassword,
      'loginType': 'User',
    });
    if (response is Map<String, dynamic> && response['success'] == true) return;
    throw Exception((response as Map<String, dynamic>?)?['message'] ?? 'Reset password failed');
  }

  @override
  Future<void> changePassword(String currentPassword, String newPassword, String confirmPassword) async {
    final response = await _authApi.changePassword({
      'oldPassword': currentPassword,
      'newPassword': newPassword,
    });
    if (response is Map<String, dynamic> && response['success'] == true) return;
    throw Exception((response as Map<String, dynamic>?)?['message'] ?? 'Change password failed');
  }
}
