import 'api_client.dart';

class AuthApi {
  const AuthApi(this._client);

  final ApiClient _client;

  Future<Map<String, dynamic>> login(Map<String, String> body) async =>
      _data(await _client.send('POST', 'auth/login', body: body));

  Future<Map<String, dynamic>> loginWithGoogle(
    Map<String, String> body,
  ) async => _data(await _client.send('POST', 'auth/google', body: body));

  Future<Map<String, dynamic>> refresh(String refreshToken) async => _data(
    await _client.send(
      'POST',
      'auth/refresh',
      body: {'refreshToken': refreshToken},
    ),
  );

  Future<Map<String, dynamic>> getSession(String accessToken) async => _data(
    await _client.send('GET', 'auth/session', accessToken: accessToken),
  );

  Future<void> logout(String accessToken) async {
    await _client.send('POST', 'auth/logout', accessToken: accessToken);
  }

  Map<String, dynamic> _data(Object? json) =>
      (json as Map<String, dynamic>)['data'] as Map<String, dynamic>;
}
