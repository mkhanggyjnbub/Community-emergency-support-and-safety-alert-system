import 'dart:async';
import 'dart:io';

import '../../models/app_failure.dart';
import '../../models/checkpoint_model.dart';
import '../../models/location_model.dart';
import '../remote/api_client.dart';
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

class RemoteMapRepository implements MapRepository {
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

  Future<T> _guard<T>(Future<T> Function() request) async {
    try {
      return await request();
    } on ApiException catch (error) {
      throw AppFailure(
        _failureKind(error.statusCode),
        _messageForStatus(error.statusCode),
        statusCode: error.statusCode,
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
