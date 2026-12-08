import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/penalty_api.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "requests active penalties with the access token": "[UT399-01] ReadActivePenalties_RequestsActivePenaltiesWithTheAccessToken_RequestsActivePenaltiesWithTheAccessToken"
};


void main() {
  test(reportCaseTitle('requests active penalties with the access token', reportTitles), () async {
    late http.Request captured;
    final client = MockClient((request) async {
      captured = request;
      return http.Response(
        jsonEncode({
          'success': true,
          'data': {
            'totalItems': 1,
            'items': [
              {
                'penaltyId': 'penalty-1',
                'behaviorId': 'behavior-1',
                'behaviorCode': 'FALSE_SOS',
                'behaviorName': 'False SOS',
                'penaltyName': 'False SOS penalty',
                'credibilityDeduction': 50,
                'supportPointDeduction': 20,
                'suspensionMinutes': 10080,
                'isActive': true,
              },
            ],
          },
        }),
        200,
      );
    });
    final apiClient = ApiClient(
      client: client,
      accessTokenProvider: () async => 'access-token',
    );

    final result = await PenaltyApi(
      apiClient,
    ).list(search: 'false', audience: 'supporter');

    expect(captured.url.path, '/api/penalties');
    expect(captured.url.queryParameters['isActive'], 'true');
    expect(captured.url.queryParameters['pageSize'], '100');
    expect(captured.url.queryParameters['search'], 'false');
    expect(captured.url.queryParameters['audience'], 'supporter');
    expect(captured.headers['Authorization'], 'Bearer access-token');
    expect(result.items.single.credibilityDeduction, 50);
    expect(result.items.single.supportPointDeduction, 20);
  });
}
