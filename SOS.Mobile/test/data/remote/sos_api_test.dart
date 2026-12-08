import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/sos_api.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "live SOS location uses PUT, server SOS ID and UTC sample time, accepting 204": "[UT400-01] SendCurrentSOSPosition_LiveSOSLocationUsesPUTServerSOSIDAndUTCSampleTimeAccepting204_LiveSOSLocationUsesPUTServerSOSIDAndUTCSampleTimeAccepting204"
};


void main() {
  test(
    reportCaseTitle('live SOS location uses PUT, server SOS ID and UTC sample time, accepting 204', reportTitles),
    () async {
      final capturedAt = DateTime.utc(2026, 11, 30, 4);
      final client = MockClient((request) async {
        expect(request.method, 'PUT');
        expect(request.url.path, '/api/sosrequest/server-sos/location');
        expect(jsonDecode(request.body), {
          'latitude': 10.78,
          'longitude': 106.71,
          'locationAccuracyM': 5.0,
          'locationCapturedAt': capturedAt.toIso8601String(),
        });
        return http.Response('', 204);
      });
      addTearDown(client.close);
      await SosApi(ApiClient(client: client)).updateLocation(
        'server-sos',
        latitude: 10.78,
        longitude: 106.71,
        accuracyM: 5,
        capturedAt: capturedAt,
      );
    },
  );
}
