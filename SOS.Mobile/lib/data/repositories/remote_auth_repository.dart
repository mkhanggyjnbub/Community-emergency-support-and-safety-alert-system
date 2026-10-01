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
    
    throw Exception(response is Map<String, dynamic> ? response['message'] : 'Login failed');
  }

  @override
  Future<Map<String, dynamic>> refreshToken(String refreshToken) async {
    final response = await _authApi.refreshToken({
      'refreshToken': refreshToken,
    });

    if (response is Map<String, dynamic> && response['success'] == true) {
      return response['data'] as Map<String, dynamic>;
    }
    
    throw Exception((response as Map<String, dynamic>?)?['message'] ?? 'Refresh failed');
  }

  @override
  Future<void> requestPasswordReset(String email) async {
    throw UnimplementedError();
  }
}
