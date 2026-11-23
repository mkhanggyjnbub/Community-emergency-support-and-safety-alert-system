import 'dart:convert';

import '../../constants/api_constants.dart';
import '../../models/checkpoint_model.dart';
import '../../models/dangerous_route_model.dart';
import '../../models/danger_zone_model.dart';
import '../../models/location_model.dart';
import '../../models/map_directions_model.dart';
import '../../models/safety_verification_model.dart';
import '../../utils/uuid_v7.dart';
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

  Future<MapDirectionsPlan> getDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  }) async {
    final query = Uri(
      queryParameters: {
        'originLatitude': origin.latitude.toString(),
        'originLongitude': origin.longitude.toString(),
        'destinationLatitude': destination.latitude.toString(),
        'destinationLongitude': destination.longitude.toString(),
        'profile': 'driving',
      },
    ).query;
    final response = await _client.get('${ApiConstants.map}/directions?$query');
    return MapDirectionsPlan.fromJson(_asJsonObject(response));
  }

  Future<MapDirectionsPlan> getSafeDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  }) async {
    final query = Uri(
      queryParameters: {
        'originLatitude': origin.latitude.toString(),
        'originLongitude': origin.longitude.toString(),
        'destinationLatitude': destination.latitude.toString(),
        'destinationLongitude': destination.longitude.toString(),
        'profile': 'driving',
      },
    ).query;
    final response = await _client.get(
      '${ApiConstants.map}/safe-directions?$query',
    );
    return MapDirectionsPlan.fromSafeDirectionsJson(_asJsonObject(response));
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
        'visibility': input.visibility,
        'expiresAt': input.expiresAt?.toUtc().toIso8601String() ?? '',
      },
    );
    return CheckpointModel.fromJson(_asJsonObject(response));
  }

  Future<CheckpointChangeRequestModel> requestCheckpointUpdate(
    String checkpointId,
    UpdateCheckpointInput input,
  ) async {
    final response = await _client.putMultipart(
      '${ApiConstants.map}/checkpoints/$checkpointId',
      fields: {
        'checkpointName': input.name,
        'description': input.description ?? '',
        'visibility': input.visibility,
        'expiresAt': input.expiresAt?.toUtc().toIso8601String() ?? '',
      },
    );
    return CheckpointChangeRequestModel.fromJson(_asJsonObject(response));
  }

  Future<CheckpointChangeRequestModel> requestCheckpointDelete(
    String checkpointId,
  ) async {
    final response = await _client.delete(
      '${ApiConstants.map}/checkpoints/$checkpointId',
    );
    return CheckpointChangeRequestModel.fromJson(_asJsonObject(response));
  }

  Future<List<DangerousRouteModel>> getDangerousRoutes() async {
    final response = await _client.get('${ApiConstants.map}/dangerous-routes');
    return _asJsonList(response)
        .map((item) => DangerousRouteModel.fromJson(_asJsonObject(item)))
        .where((item) => item.id.isNotEmpty && item.hasValidCoordinates)
        .toList(growable: false);
  }

  Future<List<DangerZoneModel>> getDangerZones() async {
    final response = await _client.get('${ApiConstants.map}/danger-zones');
    return _asJsonList(response)
        .map((item) => DangerZoneModel.fromJson(_asJsonObject(item)))
        .where((item) => item.id.isNotEmpty && item.hasValidBoundary)
        .toList(growable: false);
  }

  Future<List<DangerousRouteModel>> getOwnedDangerousRoutes() async {
    final response = await _client.get(
      '${ApiConstants.map}/dangerous-routes/mine',
    );
    return _asJsonList(response)
        .map((item) => DangerousRouteModel.fromJson(_asJsonObject(item)))
        .where((item) => item.id.isNotEmpty && item.hasValidCoordinates)
        .toList(growable: false);
  }

  Future<DangerousRouteModel> createDangerousRoute(
    CreateDangerousRouteInput input,
  ) async {
    if (input.imagePath == null || input.imagePath!.isEmpty) {
      throw const FormatException('A dangerous route photo is required.');
    }
    final requestId = UuidV7.generate();
    final response = await _client.uploadFile(
      '${ApiConstants.map}/dangerous-routes',
      filePath: input.imagePath!,
      fileField: 'image',
      headers: {'Idempotency-Key': requestId},
      fields: {
        'clientRequestId': requestId,
        'routeName': input.name,
        'description': input.description ?? '',
        'startLatitude': input.startLatitude.toString(),
        'startLongitude': input.startLongitude.toString(),
        'endLatitude': input.endLatitude.toString(),
        'endLongitude': input.endLongitude.toString(),
        'riskLevel': input.riskLevel,
        'visibility': input.visibility,
        'expiresAt': input.expiresAt?.toUtc().toIso8601String() ?? '',
        'pathCoordinates': jsonEncode(
          input.pathCoordinates.map((point) => point.toJson()).toList(),
        ),
      },
    );
    return DangerousRouteModel.fromJson(_asJsonObject(response));
  }

  Future<DangerousRouteChangeRequestModel> requestDangerousRouteUpdate(
    String routeId,
    CreateDangerousRouteInput input,
  ) async {
    final response = await _client.put(
      '${ApiConstants.map}/dangerous-routes/$routeId',
      body: {...input.toJson(), 'status': 'pending'},
    );
    return DangerousRouteChangeRequestModel.fromJson(_asJsonObject(response));
  }

  Future<DangerousRouteChangeRequestModel> requestDangerousRouteDelete(
    String routeId,
  ) async {
    final response = await _client.delete(
      '${ApiConstants.map}/dangerous-routes/$routeId',
    );
    return DangerousRouteChangeRequestModel.fromJson(_asJsonObject(response));
  }

  Future<SafetyVerificationResult> submitSafetyVerification({
    required String clientResponseId,
    required String targetType,
    required String targetId,
    required SafetyVerificationAnswer answer,
    required double latitude,
    required double longitude,
  }) async {
    final response = await _client.post(
      '${ApiConstants.map}/safety-verifications',
      body: {
        'clientResponseId': clientResponseId,
        'targetType': targetType,
        'targetId': targetId,
        'response': answer.name,
        'latitude': latitude,
        'longitude': longitude,
      },
    );
    return SafetyVerificationResult.fromJson(_asJsonObject(response));
  }

  Future<List<SafetyVerificationTarget>>
  getSubmittedSafetyVerifications() async {
    final response = await _client.get(
      '${ApiConstants.map}/safety-verifications/mine',
    );
    return _asJsonList(response)
        .map((item) => SafetyVerificationTarget.fromJson(_asJsonObject(item)))
        .where((item) => item.targetType.isNotEmpty && item.targetId.isNotEmpty)
        .toList(growable: false);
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
