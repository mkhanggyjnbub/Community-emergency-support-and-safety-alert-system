import '../../constants/api_constants.dart';
import 'api_client.dart';

class NotificationApi {
  const NotificationApi(this._client);

  final ApiClient _client;

  Future<Object?> getAll() => _client.get(ApiConstants.notifications);
}
