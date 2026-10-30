import '../../constants/api_constants.dart';
import 'api_client.dart';

class AuthApi {
  const AuthApi(this._client);

  final ApiClient _client;
  Future<Object?> passwordStatus() => _client.get(ApiConstants.profile);

  Future<Object?> googleLoginUser(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/google_user', body: request);

  Future<Object?> loginUser(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/login_user', body: request);

  Future<Object?> refreshToken(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/refresh', body: request);

  Future<Object?> register(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/register', body: request);

  Future<Object?> verifyOtp(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/verify-email', body: request);

  Future<Object?> resendRegistrationOtp(Map<String, Object?> request) => _client
      .post('${ApiConstants.auth}/resend-registration-otp', body: request);

  Future<Object?> logout(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/logout', body: request);

  Future<Object?> changePassword(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/change-password', body: request);

  Future<Object?> forgotPassword(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/forgot-password', body: request);

  Future<Object?> verifyForgotPasswordOtp(Map<String, Object?> request) =>
      _client.post(
        '${ApiConstants.auth}/verify-forgot-password-otp',
        body: request,
      );

  Future<Object?> resetPassword(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/reset-password', body: request);
}
