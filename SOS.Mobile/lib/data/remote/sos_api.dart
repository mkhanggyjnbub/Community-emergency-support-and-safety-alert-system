import '../../constants/api_constants.dart';
import '../../models/sos_model.dart';
import 'api_client.dart';

class SosApi {
  const SosApi(this._client);

  final ApiClient _client;

  Future<Object?> getActive() =>
      _client.get('${ApiConstants.sosRequests}/active');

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

  Future<void> close(SosModel request, DateTime closedAt) async {
    await _client.put(
      '${ApiConstants.sosRequests}/${request.id}/close',
      body: {
        'requesterUserId': request.ownerUserId,
        'closedAt': closedAt.toUtc().toIso8601String(),
      },
    );
  }
}
