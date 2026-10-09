import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/auth_api.dart';
import 'package:community_emergency_sos/data/repositories/remote_auth_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  test('maps the authenticated API identity and SOS settings', () async {
    const userId = '018f47a0-7b7c-7000-8000-000000000099';
    final client = MockClient((request) async {
      final body = jsonDecode(request.body) as Map<String, Object?>;
      expect(body['username'], 'real.user@example.com');
      expect(body['password'], 'secret-password');
      expect(body['loginType'], 'USER');
      return http.Response(
        jsonEncode({
          'success': true,
          'data': {
            'token': 'signed-jwt',
            'refreshToken': 'refresh-token',
            'userId': userId,
            'fullName': 'Real User',
            'email': 'real.user@example.com',
            'role': 'Supporter',
            'credibilityScore': 91,
            'contentTemplate': 'Please help me',
            'countdownSeconds': 3,
            'autoRecordEvidence': true,
            'notifyContacts': false,
            'notifySafetyCircle': true,
            'useContactSettings': false,
            'sosSettingsUpdatedAt': '2026-10-01T10:00:00Z',
          },
        }),
        200,
        headers: {'content-type': 'application/json'},
      );
    });
    final apiClient = ApiClient(client: client);
    final repository = RemoteAuthRepository(AuthApi(apiClient));

    final result = await repository.login(
      'real.user@example.com',
      'secret-password',
    );

    expect(result.accessToken, 'signed-jwt');
    expect(result.refreshToken, 'refresh-token');
    expect(result.user.id, userId);
    expect(result.user.fullName, 'Real User');
    expect(result.user.userType, 'Supporter');
    expect(result.user.credibilityScore, 91);
    expect(result.user.contentTemplate, 'Please help me');
    expect(result.user.countdownSeconds, 3);
    expect(result.user.autoRecordEvidence, isTrue);
    expect(result.user.notifyContacts, isFalse);
    expect(result.user.notifySafetyCircle, isTrue);
    expect(result.user.useContactSettings, isFalse);
    apiClient.close();
  });

  test(
    'maps an invalid credential response to an unauthorized failure',
    () async {
      final client = MockClient(
        (_) async => http.Response(
          jsonEncode({'success': false, 'message': 'Invalid credentials.'}),
          401,
        ),
      );
      final apiClient = ApiClient(client: client);
      final repository = RemoteAuthRepository(AuthApi(apiClient));

      await expectLater(
        repository.login('user@example.com', 'wrong-password'),
        throwsA(
          isA<AppFailure>().having(
            (failure) => failure.kind,
            'kind',
            FailureKind.unauthorized,
          ),
        ),
      );
      apiClient.close();
    },
  );
}
