import 'dart:async';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/checkpoint_model.dart';
import '../../models/dangerous_route_model.dart';
import '../../models/danger_zone_model.dart';
import '../../models/location_model.dart';
import '../../models/map_directions_model.dart';
import '../../models/safety_verification_model.dart';
import '../remote/api_client.dart';
import '../../utils/credibility_access_error.dart';
import '../remote/map_api.dart';

abstract interface class MapRepository {
  Future<MapConfiguration> getConfiguration();

  Future<List<LocationSuggestion>> searchPlaces(String query);

  Future<LocationDetail> getPlaceDetail(String refId);

  Future<List<CheckpointModel>> getCheckpoints();

  Future<List<CheckpointModel>> getOwnedCheckpoints();

  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input);

  Future<CheckpointChangeRequestModel> requestCheckpointUpdate(
    String checkpointId,
    UpdateCheckpointInput input,
  );

  Future<CheckpointChangeRequestModel> requestCheckpointDelete(
    String checkpointId,
  );
}

abstract interface class DirectionsRepository {
  Future<MapDirectionsPlan> getDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  });
}

abstract interface class SafeDirectionsRepository {
  Future<MapDirectionsPlan> getSafeDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  });
}

abstract interface class SafetyVerificationRepository {
  Future<List<SafetyVerificationTarget>> getSubmittedSafetyVerifications();

  Future<SafetyVerificationResult> submitSafetyVerification({
    required String clientResponseId,
    required String targetType,
    required String targetId,
    required SafetyVerificationAnswer answer,
    required double latitude,
    required double longitude,
  });
}

abstract interface class DangerousRouteRepository {
  Future<List<DangerousRouteModel>> getDangerousRoutes();
  Future<List<DangerousRouteModel>> getOwnedDangerousRoutes();
  Future<DangerousRouteModel> createDangerousRoute(
    CreateDangerousRouteInput input,
  );
  Future<DangerousRouteChangeRequestModel> requestDangerousRouteUpdate(
    String routeId,
    CreateDangerousRouteInput input,
  );
  Future<DangerousRouteChangeRequestModel> requestDangerousRouteDelete(
    String routeId,
  );
}

abstract interface class DangerZoneRepository {
  Future<List<DangerZoneModel>> getDangerZones();
}

class RemoteMapRepository
    implements
        MapRepository,
        DangerousRouteRepository,
        DangerZoneRepository,
        SafetyVerificationRepository,
        DirectionsRepository,
        SafeDirectionsRepository {
  const RemoteMapRepository(this._api);

  final MapApi _api;

  @override
  Future<MapConfiguration> getConfiguration() => _guard(_api.getConfiguration);

  @override
  Future<List<LocationSuggestion>> searchPlaces(String query) =>
      _guard(() => _api.searchPlaces(query));

  @override
  Future<LocationDetail> getPlaceDetail(String refId) =>
      _guard(() => _api.getPlaceDetail(refId));

  @override
  Future<MapDirectionsPlan> getDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  }) => _guard(
    () => _api.getDirections(origin: origin, destination: destination),
  );

  @override
  Future<MapDirectionsPlan> getSafeDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  }) => _guard(
    () => _api.getSafeDirections(origin: origin, destination: destination),
  );

  @override
  Future<List<CheckpointModel>> getCheckpoints() => _guard(_api.getCheckpoints);

  @override
  Future<List<CheckpointModel>> getOwnedCheckpoints() =>
      _guard(_api.getOwnedCheckpoints);

  @override
  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) =>
      _guard(() => _api.createCheckpoint(input));

  @override
  Future<CheckpointChangeRequestModel> requestCheckpointUpdate(
    String checkpointId,
    UpdateCheckpointInput input,
  ) => _guard(() => _api.requestCheckpointUpdate(checkpointId, input));

  @override
  Future<CheckpointChangeRequestModel> requestCheckpointDelete(
    String checkpointId,
  ) => _guard(() => _api.requestCheckpointDelete(checkpointId));

  @override
  Future<SafetyVerificationResult> submitSafetyVerification({
    required String clientResponseId,
    required String targetType,
    required String targetId,
    required SafetyVerificationAnswer answer,
    required double latitude,
    required double longitude,
  }) => _guard(
    () => _api.submitSafetyVerification(
      clientResponseId: clientResponseId,
      targetType: targetType,
      targetId: targetId,
      answer: answer,
      latitude: latitude,
      longitude: longitude,
    ),
  );

  @override
  Future<List<SafetyVerificationTarget>> getSubmittedSafetyVerifications() =>
      _guard(_api.getSubmittedSafetyVerifications);

  @override
  Future<List<DangerousRouteModel>> getDangerousRoutes() =>
      _guard(_api.getDangerousRoutes);

  @override
  Future<List<DangerZoneModel>> getDangerZones() => _guard(_api.getDangerZones);

  @override
  Future<List<DangerousRouteModel>> getOwnedDangerousRoutes() =>
      _guard(_api.getOwnedDangerousRoutes);

  @override
  Future<DangerousRouteModel> createDangerousRoute(
    CreateDangerousRouteInput input,
  ) => _guard(() => _api.createDangerousRoute(input));

  @override
  Future<DangerousRouteChangeRequestModel> requestDangerousRouteUpdate(
    String routeId,
    CreateDangerousRouteInput input,
  ) => _guard(() => _api.requestDangerousRouteUpdate(routeId, input));

  @override
  Future<DangerousRouteChangeRequestModel> requestDangerousRouteDelete(
    String routeId,
  ) => _guard(() => _api.requestDangerousRouteDelete(routeId));

  Future<T> _guard<T>(Future<T> Function() request) async {
    try {
      return await request();
    } on ApiException catch (error) {
      throw AppFailure(
        _failureKind(error.statusCode),
        credibilityAccessMessage(
              error.code,
              retryAfterSeconds: error.retryAfterSeconds,
            ) ??
            _messageForStatus(error.statusCode),
        statusCode: error.statusCode,
        code: error.code,
        retryAfterSeconds: error.retryAfterSeconds,
      );
    } on TimeoutException {
      throw const AppFailure(
        FailureKind.network,
        'The map service took too long to respond. Please try again.',
      );
    } on SocketException {
      throw const AppFailure(
        FailureKind.network,
        'No connection to the map service. Check your network and API URL.',
      );
    } on FormatException {
      throw const AppFailure(
        FailureKind.server,
        'The map service returned invalid data.',
      );
    } on Exception {
      throw const AppFailure(
        FailureKind.network,
        'Unable to connect to the map service.',
      );
    }
  }

  static FailureKind _failureKind(int statusCode) {
    return switch (statusCode) {
      400 => FailureKind.validation,
      401 => FailureKind.unauthorized,
      403 => FailureKind.unauthorized,
      409 => FailureKind.conflict,
      404 => FailureKind.notFound,
      >= 500 => FailureKind.server,
      _ => FailureKind.network,
    };
  }

  static String _messageForStatus(int statusCode) {
    return switch (statusCode) {
      400 => 'The location request is not valid.',
      401 => 'Please sign in again to use location search.',
      403 => 'You do not have permission to perform this action.',
      409 => 'This checkpoint already has a request waiting for approval.',
      404 => 'This location is no longer available.',
      503 => 'Location providers are temporarily unavailable.',
      >= 500 => 'The map service is temporarily unavailable.',
      _ => 'Unable to load map data. Please try again.',
    };
  }
}
