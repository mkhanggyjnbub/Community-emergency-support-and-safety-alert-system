import '../../constants/api_constants.dart';
import 'api_client.dart';

class AuthApi {
  const AuthApi(this._client);

  final ApiClient _client;

  Future<Object?> login(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/login', body: request);
      
  Future<Object?> refreshToken(Map<String, Object?> request) =>
      _client.post('${ApiConstants.auth}/refresh', body: request);
}
