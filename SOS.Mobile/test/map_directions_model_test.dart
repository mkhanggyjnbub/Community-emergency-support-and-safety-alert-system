import 'package:community_emergency_sos/models/map_directions_model.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('parses route geometry, travel time, arrival and steps', () {
    final route = MapDirectionsPlan.fromJson({
      'geometry': {
        'type': 'LineString',
        'coordinates': [
          [106.0, 10.0],
          [106.1, 10.1],
        ],
      },
      'distanceMeters': 1500,
      'durationSeconds': 600,
      'estimatedArrivalAt': '2026-11-01T09:30:00Z',
      'steps': [
        {
          'instruction': 'Turn right',
          'roadName': 'Example road',
          'distanceMeters': 500,
          'durationSeconds': 120,
        },
      ],
    });

    expect(route.coordinates, hasLength(2));
    expect(route.coordinates.first.longitude, 106.0);
    expect(route.coordinates.first.latitude, 10.0);
    expect(route.durationSeconds, 600);
    expect(route.estimatedArrivalAt.isUtc, isTrue);
    expect(route.steps.single.instruction, 'Turn right');
  });

  test('rejects a route with fewer than two coordinates', () {
    expect(
      () => MapDirectionsPlan.fromJson({
        'geometry': {
          'type': 'LineString',
          'coordinates': [
            [106.0, 10.0],
          ],
        },
        'distanceMeters': 0,
        'durationSeconds': 0,
        'estimatedArrivalAt': '2026-11-01T09:30:00Z',
        'steps': <Object?>[],
      }),
      throwsFormatException,
    );
  });

  test('parses the recommended safe route and hazard warnings', () {
    final route = MapDirectionsPlan.fromSafeDirectionsJson({
      'recommendedRouteId': 'safe-1',
      'recommendationReason': 'Avoids the highest-risk area.',
      'routes': [
        {
          'routeId': 'safe-1',
          'isRecommended': true,
          'route': {
            'geometry': {
              'type': 'LineString',
              'coordinates': [
                [106.0, 10.0],
                [106.1, 10.1],
              ],
            },
            'distanceMeters': 1600,
            'durationSeconds': 650,
            'estimatedArrivalAt': '2026-11-01T09:30:00Z',
            'steps': <Object?>[],
          },
          'riskAssessment': {
            'riskScore': 42.5,
            'riskLevel': 'high',
            'warnings': [
              {
                'type': 'danger_zone',
                'targetId': 'zone-1',
                'name': 'Flooded area',
                'severity': 'high',
                'message': 'The route overlaps this danger zone.',
                'overlapMeters': 120,
              },
              {
                'type': 'checkpoint',
                'targetId': 'checkpoint-1',
                'name': 'Unsafe bridge',
                'severity': 'medium',
                'message': 'The route passes near this checkpoint.',
                'distanceMeters': 18,
              },
            ],
          },
        },
      ],
    });

    expect(route.routeId, 'safe-1');
    expect(route.recommendationReason, 'Avoids the highest-risk area.');
    expect(route.riskAssessment?.score, 42.5);
    expect(route.riskAssessment?.level, 'high');
    expect(route.riskAssessment?.warnings, hasLength(2));
    expect(route.riskAssessment?.warnings.first.type, 'danger_zone');
    expect(route.riskAssessment?.warnings.last.distanceMeters, 18);
  });
}
