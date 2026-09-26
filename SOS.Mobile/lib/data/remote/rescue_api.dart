import '../../constants/api_constants.dart';
import 'api_client.dart';

class RescueApi {
  const RescueApi(this._client);

  final ApiClient _client;

  Future<Object?> getAll() => _client.get(ApiConstants.rescues);
}
