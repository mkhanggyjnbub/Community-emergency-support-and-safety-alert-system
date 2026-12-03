import '../../models/staff_api_error.dart';
import '../../models/staff_session.dart';
import '../remote/auth_api.dart';

class AuthRepository {
  const AuthRepository(this._api);

  final AuthApi _api;

  Future<StaffSession> login({
    required String email,
    required String password,
    required String platform,
    required String deviceIdentifier,
  }) async {
    try {
      return StaffSession.fromJson(
        await _api.login({
          ..._device(platform, deviceIdentifier),
          'username': email,
          'password': password,
        }),
      );
    } on StaffApiError catch (error) {
      if (error.status == 401) {
        throw const StaffApiError('Check your staff email and password.', 401);
      }
      rethrow;
    }
  }

  Future<StaffSession> loginWithGoogle({
    required String idToken,
    required String platform,
    required String deviceIdentifier,
    String existingPassword = '',
  }) async {
    try {
      return StaffSession.fromJson(
        await _api.loginWithGoogle({
          ..._device(platform, deviceIdentifier),
          'idToken': idToken,
          if (existingPassword.isNotEmpty) 'existingPassword': existingPassword,
        }),
      );
    } on StaffApiError catch (error) {
      switch (error.status) {
        case 401:
          throw const StaffApiError(
            'Use a Google account associated with your Staff account.',
            401,
          );
        case 409:
          throw const StaffApiError(
            'Use the linked Google account, or enter your existing Staff password to link it.',
            409,
          );
        default:
          rethrow;
      }
    }
  }

  Map<String, String> _device(String platform, String deviceIdentifier) => {
    'deviceIdentifier': deviceIdentifier,
    'deviceName': 'Community SOS Staff',
    'platform': platform,
    'loginType': 'STAFF',
  };

  Future<StaffSession> refresh(StaffSession session) async {
    final refreshed = StaffSession.fromJson(
      await _api.refresh(session.refreshToken),
    );
    if (refreshed.id != session.id) {
      throw const StaffApiError('Sign in again to continue.', 401);
    }
    return refreshed;
  }

  Future<void> validateSession(StaffSession session) async {
    final data = await _api.getSession(session.accessToken);
    if (data['loginType'] != 'STAFF' || data['userId'] != session.id) {
      throw const StaffApiError('Your staff session has expired.', 401);
    }
  }

  Future<void> logout(StaffSession session) => _api.logout(session.accessToken);
}
