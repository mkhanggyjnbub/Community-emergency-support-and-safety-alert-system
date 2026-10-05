import 'api_client.dart';

class SafetyCircleApi {
  const SafetyCircleApi(this._client);
  final ApiClient _client;

  Future<Object?> getOverview() => _client.get('/SafetyCircle/overview');
  Future<Object?> getMemberships() => _client.get('/SafetyCircle/memberships');
  Future<Object?> getStatus() => _client.get('/SafetyCircle/live-location/me');
  Future<Object?> getLiveLocations() => _client.get('/SafetyCircle/live-locations');
  Future<Object?> start(Map<String, Object?> body) =>
      _client.post('/SafetyCircle/live-location', body: body);
  Future<Object?> update(Map<String, Object?> body) =>
      _client.put('/SafetyCircle/live-location', body: body);
  Future<void> stop() async { await _client.delete('/SafetyCircle/live-location'); }
  Future<Object?> updateConsent(String circleId, bool consent) =>
      _client.patch('/SafetyCircle/$circleId/location-consent',
          body: {'consent': consent});
}
