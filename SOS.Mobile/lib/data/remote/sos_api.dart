import '../../constants/api_constants.dart';
import '../../models/sos_model.dart';
import 'api_client.dart';

class SosApi {
  const SosApi(this._client);

  final ApiClient _client;

  Future<List<ActiveSosMapItem>> getActive() async {
    final response = await _client.get('${ApiConstants.sosRequests}/active');
    if (response is! List) {
      throw const FormatException('Active SOS API response must be a list.');
    }
    return response
        .map(
          (item) => ActiveSosMapItem.fromApiJson(
            Map<String, Object?>.from(item as Map),
          ),
        )
        .toList(growable: false);
  }

  Future<SosMapDetails> getMapDetails(String sosRequestId) async {
    final response = await _client.get(
      '${ApiConstants.sosRequests}/${Uri.encodeComponent(sosRequestId)}/map-details',
    );
    if (response is! Map) {
      throw const FormatException('SOS map detail response must be an object.');
    }
    return SosMapDetails.fromApiJson(Map<String, Object?>.from(response));
  }

  Future<SosTrackingSnapshot> getTracking(String sosRequestId) async {
    final response = await _client.get(
      '${ApiConstants.sosRequests}/${Uri.encodeComponent(sosRequestId)}/tracking',
    );
    if (response is! Map) {
      throw const FormatException(
        'SOS tracking API response must be an object.',
      );
    }
    return SosTrackingSnapshot.fromApiJson(Map<String, Object?>.from(response));
  }

  Future<SosCompletionDecision> confirmCompletion(String sosRequestId) async {
    final response = await _client.post(
      '${ApiConstants.sosRequests}/${Uri.encodeComponent(sosRequestId)}/completion-confirmation/confirm',
    );
    if (response is! Map) {
      throw const FormatException('SOS completion decision must be an object.');
    }
    return SosCompletionDecision.fromApiJson(
      Map<String, Object?>.from(response),
    );
  }

  Future<SosCompletionDecision> continueSupport(
    String sosRequestId, {
    required String reason,
    String? description,
    String? imagePath,
  }) async {
    final response = await _client.postMultipart(
      '${ApiConstants.sosRequests}/${Uri.encodeComponent(sosRequestId)}/completion-confirmation/continue',
      fields: {
        'reason': reason,
        if (description?.trim().isNotEmpty == true)
          'description': description!.trim(),
      },
      filePath: imagePath,
      fileField: 'image',
    );
    if (response is! Map) {
      throw const FormatException(
        'SOS continuation decision must be an object.',
      );
    }
    return SosCompletionDecision.fromApiJson(
      Map<String, Object?>.from(response),
    );
  }

  Future<String> create(SosModel request) async {
    final response = await _client.post(
      ApiConstants.sosRequests,
      body: request.toApiJson(),
      headers: {'Idempotency-Key': request.id},
    );
    if (response is! Map) {
      throw const FormatException('SOS API response must be an object.');
    }

    final root = Map<String, Object?>.from(response);
    final data = root['data'] is Map
        ? Map<String, Object?>.from(root['data']! as Map)
        : root;
    final serverId = data['sosRequestId'] ?? data['sosId'] ?? data['id'];
    if (serverId is! String || serverId.isEmpty) {
      throw const FormatException('SOS API response does not contain an ID.');
    }
    return serverId;
  }

  Future<void> updateLocation(
    String sosRequestId, {
    required double latitude,
    required double longitude,
    required double accuracyM,
    required DateTime capturedAt,
  }) async {
    await _client.put(
      '${ApiConstants.sosRequests}/${Uri.encodeComponent(sosRequestId)}/location',
      body: {
        'latitude': latitude,
        'longitude': longitude,
        'locationAccuracyM': accuracyM,
        'locationCapturedAt': capturedAt.toUtc().toIso8601String(),
      },
    );
  }

  Future<void> close(
    SosModel request,
    DateTime closedAt, {
    required String reasonCode,
    String? reasonDetail,
  }) async {
    await _client.put(
      '${ApiConstants.sosRequests}/${request.id}/close',
      body: {
        'closedAt': closedAt.toUtc().toIso8601String(),
        'reasonCode': reasonCode,
        'reasonDetail': ?reasonDetail,
      },
    );
  }
}
