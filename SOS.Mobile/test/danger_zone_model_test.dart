import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/models/danger_zone_model.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "parses an approved danger zone polygon": "[UT416-01] DangerZoneBoundaryParsing_ParsesAnApprovedDangerZonePolygon_ParsesAnApprovedDangerZonePolygon"
};


void main() {
  test(reportCaseTitle('parses an approved danger zone polygon', reportTitles), () {
    final zone = DangerZoneModel.fromJson({
      'zoneId': 'zone-1',
      'zoneName': 'Flood area',
      'riskLevel': 'high',
      'status': 'approved',
      'updatedAt': '2026-10-28T12:00:00Z',
      'expiresAt': '2026-10-29T12:00:00Z',
      'verificationEligibleAt': '2026-10-29T00:00:00Z',
      'boundary': [
        {'latitude': 10.0, 'longitude': 106.0},
        {'latitude': 10.0, 'longitude': 106.1},
        {'latitude': 10.1, 'longitude': 106.0},
        {'latitude': 10.0, 'longitude': 106.0},
      ],
    });

    expect(zone.id, 'zone-1');
    expect(zone.hasValidBoundary, isTrue);
    expect(zone.expiresAt, DateTime.utc(2026, 10, 29, 12));
    expect(
      zone.isSafetyVerificationDue(DateTime.utc(2026, 10, 29, 1)),
      isTrue,
    );
    expect(zone.distanceTo(10.01, 106.01), 0);
  });
}
