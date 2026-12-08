import 'package:community_emergency_sos/models/dangerous_route_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "parses a two-point dangerous route and ownership state": "[UT417-03] DangerousRouteGeometryAndIdentity_ParsesATwoPointDangerousRouteAndOwnershipState_ParsesATwoPointDangerousRouteAndOwnershipState",
  "rejects a route whose two points are identical": "[UT417-04] DangerousRouteGeometryAndIdentity_ARouteWhoseTwoPointsAreIdentical_RejectsARouteWhoseTwoPointsAreIdentical",
  "detects dangerous routes sharing the same road segment": "[UT417-02] DangerousRouteGeometryAndIdentity_DetectsDangerousRoutesSharingTheSameRoadSegment_DetectsDangerousRoutesSharingTheSameRoadSegment",
  "calculates distance from a user to the route path": "[UT417-01] DangerousRouteGeometryAndIdentity_CalculatesDistanceFromAUserToTheRoutePath_CalculatesDistanceFromAUserToTheRoutePath"
};


void main() {
  test(reportCaseTitle('parses a two-point dangerous route and ownership state', reportTitles), () {
    final route = DangerousRouteModel.fromJson({
      'routeId': 'route-1',
      'routeName': 'Flooded road',
      'startLatitude': 10.1,
      'startLongitude': 106.1,
      'endLatitude': 10.2,
      'endLongitude': 106.2,
      'pathCoordinates': [
        {'latitude': 10.1, 'longitude': 106.1},
        {'latitude': 10.15, 'longitude': 106.18},
        {'latitude': 10.2, 'longitude': 106.2},
      ],
      'riskLevel': 'high',
      'status': 'pending',
      'isOwnedByCurrentUser': true,
      'createdAt': '2026-10-27T00:00:00Z',
      'expiresAt': '2026-10-28T00:00:00Z',
      'verificationEligibleAt': '2026-10-27T20:00:00Z',
      'visibility': 'private',
    });

    expect(route.hasValidCoordinates, isTrue);
    expect(route.isOwnedByCurrentUser, isTrue);
    expect(route.endLongitude, 106.2);
    expect(route.displayPath, hasLength(3));
    expect(route.expiresAt, DateTime.utc(2026, 10, 28));
    expect(route.visibility, 'private');
    expect(
      route.isSafetyVerificationDue(DateTime.utc(2026, 10, 27, 22)),
      isTrue,
    );
  });

  test(reportCaseTitle('rejects a route whose two points are identical', reportTitles), () {
    final route = DangerousRouteModel(
      id: 'route-1',
      name: 'Invalid',
      startLatitude: 10,
      startLongitude: 106,
      endLatitude: 10,
      endLongitude: 106,
      riskLevel: 'low',
      status: 'pending',
      createdAt: DateTime.utc(2026, 10, 27),
    );

    expect(route.hasValidCoordinates, isFalse);
  });

  test(reportCaseTitle('detects dangerous routes sharing the same road segment', reportTitles), () {
    DangerousRouteModel route(String id, List<DangerousRoutePoint> path) =>
        DangerousRouteModel(
          id: id,
          name: id,
          startLatitude: path.first.latitude,
          startLongitude: path.first.longitude,
          endLatitude: path.last.latitude,
          endLongitude: path.last.longitude,
          pathCoordinates: path,
          riskLevel: 'high',
          status: 'approved',
          createdAt: DateTime.utc(2026, 10, 27),
        );
    final first = route('first', const [
      DangerousRoutePoint(latitude: 10.0, longitude: 106.0),
      DangerousRoutePoint(latitude: 10.001, longitude: 106.001),
      DangerousRoutePoint(latitude: 10.002, longitude: 106.002),
    ]);
    final overlapping = route('overlapping', const [
      DangerousRoutePoint(latitude: 10.001, longitude: 106.001),
      DangerousRoutePoint(latitude: 10.002, longitude: 106.002),
      DangerousRoutePoint(latitude: 10.003, longitude: 106.003),
    ]);
    final separate = route('separate', const [
      DangerousRoutePoint(latitude: 10.01, longitude: 106.01),
      DangerousRoutePoint(latitude: 10.011, longitude: 106.011),
    ]);

    expect(first.overlaps(overlapping), isTrue);
    expect(first.overlaps(separate), isFalse);
  });

  test(reportCaseTitle('calculates distance from a user to the route path', reportTitles), () {
    final route = DangerousRouteModel(
      id: 'route-1',
      name: 'Flooded road',
      startLatitude: 10,
      startLongitude: 106,
      endLatitude: 10,
      endLongitude: 106.01,
      riskLevel: 'high',
      status: 'approved',
      createdAt: DateTime.utc(2026, 10, 28),
    );

    expect(route.distanceTo(10.0005, 106.005), closeTo(55.27, 2));
    expect(route.distanceTo(10.01, 106.005), greaterThan(1000));
  });
}
