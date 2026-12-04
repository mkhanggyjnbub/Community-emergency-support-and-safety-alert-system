import 'api_client.dart';

class NotificationApi {
  const NotificationApi(this._client);

  final ApiClient _client;

  Future<List<dynamic>> getAll(String accessToken) async =>
      await _client.send('GET', 'notifications', accessToken: accessToken)
          as List;

  Future<Map<String, dynamic>> getDetail(String accessToken, String id) async =>
      await _client.send(
            'GET',
            'notifications/${Uri.encodeComponent(id)}',
            accessToken: accessToken,
          )
          as Map<String, dynamic>;

  Future<void> registerPushToken(String accessToken, String token) async {
    await _client.send(
      'PUT',
      'notifications/push-token',
      accessToken: accessToken,
      body: {'token': token},
    );
  }
}
