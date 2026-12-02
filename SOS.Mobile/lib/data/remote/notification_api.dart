import '../../constants/api_constants.dart';
import 'api_client.dart';

class NotificationApi {
  const NotificationApi(this._client);

  final ApiClient _client;

  Future<Object?> getAll() => _client.get(ApiConstants.notifications);
  Future<Object?> getDetail(String id) =>
      _client.get('${ApiConstants.notifications}/${Uri.encodeComponent(id)}');
  Future<void> delete(String id) async {
    await _client.delete(
      '${ApiConstants.notifications}/${Uri.encodeComponent(id)}',
    );
  }

  Future<void> registerPushToken(String token) async {
    await _client.put(
      '${ApiConstants.notifications}/push-token',
      body: {'token': token},
    );
  }

  Future<void> unregisterPushToken() async {
    await _client.delete('${ApiConstants.notifications}/push-token');
  }
}
