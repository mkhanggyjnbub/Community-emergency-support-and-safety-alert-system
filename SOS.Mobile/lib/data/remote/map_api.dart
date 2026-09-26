import '../../constants/api_constants.dart';
import 'api_client.dart';

class MapApi {
  const MapApi(this._client);

  final ApiClient _client;

  Future<Object?> getMarkers() => _client.get('${ApiConstants.map}/markers');
}
