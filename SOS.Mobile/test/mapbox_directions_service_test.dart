import 'package:community_emergency_sos/services/mapbox_directions_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  test('returns the full GeoJSON road path from Mapbox Directions', () async {
    final client = MockClient((request) async {
      expect(request.url.path, contains('/directions/v5/mapbox/driving/'));
      expect(request.url.queryParameters['geometries'], 'geojson');
      expect(request.url.queryParameters['overview'], 'full');
      return http.Response(
        '{"routes":[{"geometry":{"type":"LineString","coordinates":'
        '[[106.0,10.0],[106.05,10.02],[106.1,10.1]]}}]}',
        200,
      );
    });
    final service = MapboxDirectionsService(client: client);

    final path = await service.getDrivingPath(
      accessToken: 'test-token',
      startLatitude: 10,
      startLongitude: 106,
      endLatitude: 10.1,
      endLongitude: 106.1,
    );

    expect(path, hasLength(3));
    expect(path[1].latitude, 10.02);
    expect(path[1].longitude, 106.05);
  });
}
