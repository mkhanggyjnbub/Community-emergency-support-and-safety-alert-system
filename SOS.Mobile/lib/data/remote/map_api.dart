import '../../constants/api_constants.dart';
import '../../models/checkpoint_model.dart';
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

  Future<List<CheckpointModel>> getCheckpoints() async {
    final response = await _client.get('${ApiConstants.map}/checkpoints');
    return _asJsonList(response)
        .map((item) => CheckpointModel.fromJson(_asJsonObject(item)))
        .where((item) => item.id.isNotEmpty && item.hasValidCoordinates)
        .toList(growable: false);
  }

  Future<List<CheckpointModel>> getOwnedCheckpoints() async {
    final response = await _client.get('${ApiConstants.map}/checkpoints/mine');
    return _asJsonList(response)
        .map((item) => CheckpointModel.fromJson(_asJsonObject(item)))
        .where((item) => item.id.isNotEmpty && item.hasValidCoordinates)
        .toList(growable: false);
  }

  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) async {
    final response = await _client.uploadFile(
      '${ApiConstants.map}/checkpoints',
      filePath: input.imagePath,
      fileField: 'image',
      headers: {'Idempotency-Key': input.clientRequestId},
      fields: {
        'clientRequestId': input.clientRequestId,
        'checkpointName': input.name,
        'description': input.description ?? '',
        'latitude': input.latitude.toString(),
        'longitude': input.longitude.toString(),
        'currentLatitude': input.currentLatitude.toString(),
        'currentLongitude': input.currentLongitude.toString(),
        'riskLevel': input.riskLevel,
      },
    );
    return CheckpointModel.fromJson(_asJsonObject(response));
  }

  Future<CheckpointChangeRequestModel> requestCheckpointUpdate(
    String checkpointId,
    UpdateCheckpointInput input,
  ) async {
    final response = await _client.postMultipart(
      '${ApiConstants.map}/checkpoints/$checkpointId/change-requests',
      filePath: input.imagePath,
      fileField: 'image',
      fields: {
        'requestType': 'update',
        'checkpointName': input.name,
        'description': input.description ?? '',
        'latitude': input.latitude.toString(),
        'longitude': input.longitude.toString(),
        'riskLevel': input.riskLevel,
      },
    );
    return CheckpointChangeRequestModel.fromJson(_asJsonObject(response));
  }

  Future<CheckpointChangeRequestModel> requestCheckpointDelete(
    String checkpointId,
  ) async {
    final response = await _client.postMultipart(
      '${ApiConstants.map}/checkpoints/$checkpointId/change-requests',
      fields: const {'requestType': 'delete'},
    );
    return CheckpointChangeRequestModel.fromJson(_asJsonObject(response));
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
