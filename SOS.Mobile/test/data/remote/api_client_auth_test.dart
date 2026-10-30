import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  test(
    'concurrent protected requests rotate once and replay the original bodies',
    () async {
      String? token = 'expired';
      var refreshCalls = 0;
      final payloads = <Object?>[];
      final client = ApiClient(
        accessTokenProvider: () async => token,
        client: MockClient((request) async {
          if (request.headers['Authorization'] == 'Bearer expired') {
            return http.Response('{}', 401);
          }
          payloads.add(jsonDecode(request.body));
          return http.Response('{"success":true}', 200);
        }),
      );
      addTearDown(client.close);
      client.refreshSession = () async {
        refreshCalls++;
        await Future<void>.delayed(const Duration(milliseconds: 10));
        token = 'renewed';
        return true;
      };
      await Future.wait([
        client.post('/contacts', body: {'name': 'A'}),
        client.post('/contacts', body: {'name': 'B'}),
      ]);
      expect(refreshCalls, 1);
      expect(payloads, [
        {'name': 'A'},
        {'name': 'B'},
      ]);
    },
  );

  test(
    'invalid refreshed access stops after one retry and invalidates local state',
    () async {
      String? token = 'expired';
      var calls = 0;
      var signOutCalls = 0;
      final client = ApiClient(
        accessTokenProvider: () async => token,
        client: MockClient((request) async {
          calls++;
          return http.Response('{}', 401);
        }),
      );
      addTearDown(client.close);
      client.refreshSession = () async {
        token = 'renewed';
        return true;
      };
      client.onUnauthorized = () async {
        signOutCalls++;
        token = null;
      };
      await expectLater(client.get('/contacts'), throwsA(isA<ApiException>()));
      expect(calls, 2);
      expect(signOutCalls, 1);
      expect(token, isNull);
    },
  );

  test('a failed login never attempts refresh', () async {
    var refreshCalls = 0;
    final client = ApiClient(
      accessTokenProvider: () async => 'old',
      client: MockClient((request) async => http.Response('{}', 401)),
    );
    addTearDown(client.close);
    client.refreshSession = () async {
      refreshCalls++;
      return true;
    };
    await expectLater(
      client.post('/auth/login_user', body: {}),
      throwsA(isA<ApiException>()),
    );
    expect(refreshCalls, 0);
  });

  test(
    'temporary refresh failure keeps the session and does not replay writes',
    () async {
      var calls = 0;
      var signedOut = false;
      final client = ApiClient(
        accessTokenProvider: () async => 'expired',
        client: MockClient((request) async {
          calls++;
          return http.Response('{}', 401);
        }),
      );
      addTearDown(client.close);
      client.refreshSession = () async =>
          throw const AppFailure(FailureKind.network, 'Offline');
      client.onUnauthorized = () async {
        signedOut = true;
      };
      await expectLater(
        client.post('/sosrequest', body: {'clientRequestId': 'stable-id'}),
        throwsA(isA<AppFailure>()),
      );
      expect(calls, 1);
      expect(signedOut, isFalse);
    },
  );

  test(
    'requests from a previous session cannot retry with a new account',
    () async {
      var version = 1;
      var calls = 0;
      final client = ApiClient(
        accessTokenProvider: () async => 'token',
        sessionVersionProvider: () => version,
        client: MockClient((request) async {
          calls++;
          version++;
          return http.Response('{}', 401);
        }),
      );
      addTearDown(client.close);
      client.refreshSession = () async => true;
      await expectLater(client.get('/contacts'), throwsA(isA<ApiException>()));
      expect(calls, 1);
    },
  );

  test('rate limiting carries Retry-After to consumers', () async {
    final client = ApiClient(
      client: MockClient(
        (request) async =>
            http.Response('{}', 429, headers: {'retry-after': '30'}),
      ),
    );
    addTearDown(client.close);
    await expectLater(
      client.post('/auth/resend-registration-otp', body: {}),
      throwsA(
        isA<ApiException>().having(
          (error) => error.retryAfterSeconds,
          'retryAfter',
          30,
        ),
      ),
    );
  });
}
