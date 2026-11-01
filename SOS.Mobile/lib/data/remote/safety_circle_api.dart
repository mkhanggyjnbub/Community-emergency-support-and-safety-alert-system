import 'api_client.dart';

class SafetyCircleApi {
  const SafetyCircleApi(this._client);
  final ApiClient _client;

  Future<Object?> getOverview() =>
      _client.get('/SafetyCircle/overview', background: true);
  Future<Object?> getMemberships() =>
      _client.get('/SafetyCircle/memberships', background: true);
  Future<Object?> previewCode(String code) => _client.get(
    '/SafetyCircle/member-preview?code=${Uri.encodeQueryComponent(code)}',
  );
  Future<Object?> addMemberByCode(String code) =>
      _client.post('/SafetyCircle/members/by-code', body: {'code': code});
  Future<Object?> getJoinPreview(String code) => _client.get(
    '/SafetyCircle/join-preview?code=${Uri.encodeQueryComponent(code)}',
  );
  Future<Object?> requestToJoin(String code) =>
      _client.post('/SafetyCircle/join-requests', body: {'code': code});
  Future<Object?> updateName(String memberId, String name) => _client.patch(
    '/SafetyCircle/${Uri.encodeComponent(memberId)}/name',
    body: {'newName': name},
  );
  Future<void> deleteMember(String memberId) async {
    await _client.delete('/SafetyCircle/${Uri.encodeComponent(memberId)}');
  }

  Future<void> reviewRequest(String memberId, bool approve) async {
    await _client.post(
      '/SafetyCircle/join-requests/${Uri.encodeComponent(memberId)}/${approve ? 'approve' : 'decline'}',
    );
  }

  Future<Object?> getStatus() => _client.get('/SafetyCircle/live-location/me');
  Future<Object?> getLiveLocations() =>
      _client.get('/SafetyCircle/live-locations');
  Future<Object?> start(Map<String, Object?> body) =>
      _client.post('/SafetyCircle/live-location', body: body);
  Future<Object?> update(Map<String, Object?> body) =>
      _client.put('/SafetyCircle/live-location', body: body);
  Future<void> stop() async {
    await _client.delete('/SafetyCircle/live-location');
  }

  Future<Object?> updateConsent(String circleId, bool consent) => _client.patch(
    '/SafetyCircle/$circleId/location-consent',
    body: {'consent': consent},
  );
}
