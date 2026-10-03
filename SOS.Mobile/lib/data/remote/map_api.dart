import '../../constants/api_constants.dart';
import '../../models/location_model.dart';
import 'api_client.dart';

class MapApi {
  const MapApi(this._client);

  final ApiClient _client;

  Future<MapConfiguration> getConfiguration() async {
    final response = await _client.get('${ApiConstants.map}/configuration');
    return MapConfiguration.fromJson(_asJsonObject(response));
  }

  Future<List<LocationSuggestion>> searchPlaces(String query) async {
    final parameters = Uri(queryParameters: {'query': query}).query;
    final response = await _client.get(
      '${ApiConstants.map}/places/search?$parameters',
    );
    return _asJsonList(response)
        .map((item) => LocationSuggestion.fromJson(_asJsonObject(item)))
        .where((item) => item.refId.isNotEmpty)
        .toList(growable: false);
  }

  Future<LocationDetail> getPlaceDetail(String refId) async {
    final parameters = Uri(queryParameters: {'refId': refId}).query;
    final response = await _client.get(
      '${ApiConstants.map}/places/detail?$parameters',
    );
    return LocationDetail.fromJson(_asJsonObject(response));
  }

  static Map<String, Object?> _asJsonObject(Object? value) {
    if (value is! Map) {
      throw const FormatException('The map API returned an invalid object.');
    }
    return value.map((key, item) => MapEntry(key.toString(), item));
  }

  static List<Object?> _asJsonList(Object? value) {
    if (value is! List) {
      throw const FormatException('The map API returned an invalid list.');
    }
    return value.cast<Object?>();
  }
}
