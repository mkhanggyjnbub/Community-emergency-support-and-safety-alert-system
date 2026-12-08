import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/violation_behavior_api.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "requests active violation behaviors with the access token": "[UT401-01] ReadActiveViolationBehaviors_RequestsActiveViolationBehaviorsWithTheAccessToken_RequestsActiveViolationBehaviorsWithTheAccessToken"
};


void main() {
  test(reportCaseTitle('requests active violation behaviors with the access token', reportTitles), () async {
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
                'behaviorId': 'behavior-1',
                'behaviorCode': 'FALSE_SOS_REPORT',
                'behaviorName': 'False SOS report',
                'description': 'Creates a false emergency request.',
                'severity': 'high',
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

    final result = await ViolationBehaviorApi(
      apiClient,
    ).list(search: 'false report', severity: 'high', audience: 'customer');

    expect(captured.url.path, '/api/violation-behaviors');
    expect(captured.url.queryParameters['isActive'], 'true');
    expect(captured.url.queryParameters['pageSize'], '100');
    expect(captured.url.queryParameters['search'], 'false report');
    expect(captured.url.queryParameters['audience'], 'customer');
    expect(captured.headers['Authorization'], 'Bearer access-token');
    expect(result.items.single.behaviorCode, 'FALSE_SOS_REPORT');
  });
}
