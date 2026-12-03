import 'dart:convert';
import 'dart:async';
import 'dart:io';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/auth_api.dart';
import 'package:community_emergency_sos/data/repositories/remote_auth_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/device_login_verification.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  test(
    'device approval response requires email OTP without re-sending credentials',
    () async {
      final paths = <String>[];
      final client = ApiClient(
        client: MockClient((request) async {
          final path = request.url.path.split('/').last;
          paths.add(path);
          if (path == 'login') {
            return http.Response(
              jsonEncode({
                'success': true,
                'data': {'accountId': 'account', 'verificationToken': 'proof'},
              }),
              202,
            );
          }
          final proof = jsonDecode(request.body);
          expect(proof['accountId'], 'account');
          expect(proof['verificationToken'], 'proof');
          expect(proof.containsKey('password'), isFalse);
          if (path == 'otp') return http.Response('', 204);
          expect(proof['otp'], '123456');
          return http.Response(
            jsonEncode({
              'success': true,
              'data': {
                'userId': 'account',
                'fullName': 'Mobile User',
                'token': 'confirmed-access',
                'refreshToken': 'confirmed-refresh',
              },
            }),
            200,
          );
        }),
      );
      addTearDown(client.close);
      final repository = RemoteAuthRepository(AuthApi(client));
      await expectLater(
        repository.login('mobile@example.test', 'secret'),
        throwsA(isA<DeviceLoginVerification>()),
      );
      const challenge = DeviceLoginVerification('account', 'proof');
      await repository.sendDeviceLoginOtp(challenge);
      final confirmed = await repository.completeDeviceLogin(
        challenge,
        '123456',
      );
      expect(confirmed?.accessToken, 'confirmed-access');
      expect(paths, ['login', 'otp', 'complete']);
    },
  );

  for (final status in [307, 404, 405]) {
    test(
      'email login exposes HTTP $status without leaking response data',
      () async {
        const sensitiveResponse = 'private server response with credentials';
        final client = ApiClient(
          client: MockClient(
            (_) async => http.Response(sensitiveResponse, status),
          ),
        );
        addTearDown(client.close);
        final repository = RemoteAuthRepository(AuthApi(client));

        await expectLater(
          repository.login('synthetic@example.invalid', 'test-only'),
          throwsA(
            isA<AppFailure>()
                .having((error) => error.statusCode, 'status', status)
                .having(
                  (error) => error.message,
                  'message',
                  contains('HTTP $status'),
                )
                .having(
                  (error) => error.message,
                  'safe message',
                  isNot(contains(sensitiveResponse)),
                ),
          ),
        );
      },
    );
  }
  for (final status in [401, 403, 500]) {
    test('Google login classifies backend HTTP $status', () async {
      final client = ApiClient(
        client: MockClient((_) async => http.Response('{}', status)),
      );
      addTearDown(client.close);
      final repository = RemoteAuthRepository(
        AuthApi(client),
        googleTokenProvider: () async => 'test-id-token',
      );
      await expectLater(
        repository.loginWithGoogle(),
        throwsA(
          isA<AppFailure>().having(
            (e) => e.kind,
            'kind',
            status == 500 ? FailureKind.server : FailureKind.unauthorized,
          ),
        ),
      );
    });
  }
  for (final error in [
    const HandshakeException('certificate rejected'),
    const SocketException('offline'),
    TimeoutException('timeout'),
    http.ClientException('disconnected'),
  ]) {
    test('Google login classifies network ${error.runtimeType}', () async {
      final client = ApiClient(client: MockClient((_) async => throw error));
      addTearDown(client.close);
      final repository = RemoteAuthRepository(
        AuthApi(client),
        googleTokenProvider: () async => 'test-id-token',
      );
      await expectLater(
        repository.loginWithGoogle(),
        throwsA(
          isA<AppFailure>().having((e) => e.kind, 'kind', FailureKind.network),
        ),
      );
    });
  }
  test('refresh exchanges the SOS refresh token after Google login', () async {
    final client = ApiClient(
      client: MockClient((request) async {
        if (request.url.path.endsWith('/refresh')) {
          expect(jsonDecode(request.body)['refreshToken'], 'refresh');
        } else {
          expect(jsonDecode(request.body)['idToken'], 'google-id');
        }
        return http.Response(
          jsonEncode({
            'success': true,
            'data': {
              'token': 'access',
              'refreshToken': 'refresh',
              'userId': 'user',
              'fullName': 'User',
              'role': 'Customer',
            },
          }),
          200,
        );
      }),
    );
    addTearDown(client.close);
    final repository = RemoteAuthRepository(
      AuthApi(client),
      googleTokenProvider: () async => 'google-id',
    );
    final login = await repository.loginWithGoogle();
    final refreshed = await repository.refreshToken(login!.refreshToken);
    expect(refreshed.accessToken, 'access');
  });
  test(
    'an unexpected STAFF success response is rejected before a Mobile session is created',
    () async {
      final api = AuthApi(
        ApiClient(
          client: MockClient(
            (_) async => http.Response(
              jsonEncode({
                'success': true,
                'data': {
                  'loginType': 'STAFF',
                  'role': 'Administrator',
                  'token': 'test-token',
                  'refreshToken': 'test-refresh',
                  'userId': 'staff',
                  'fullName': 'Test',
                },
              }),
              200,
              headers: {'content-type': 'application/json'},
            ),
          ),
        ),
      );
      final repository = RemoteAuthRepository(
        api,
        googleTokenProvider: () async => 'test-google-token',
      );
      await expectLater(
        repository.loginWithGoogle(),
        throwsA(
          isA<AppFailure>().having(
            (e) => e.message,
            'message',
            'You do not have permission to access this application.',
          ),
        ),
      );
    },
  );

  test(
    'Google login uses USER domain and preserves the access denied error',
    () async {
      const message = 'You do not have permission to access this application.';
      final api = AuthApi(
        ApiClient(
          client: MockClient((request) async {
            expect((jsonDecode(request.body) as Map)['loginType'], 'USER');
            return http.Response(
              jsonEncode({'success': false, 'message': message}),
              403,
              headers: {'content-type': 'application/json'},
            );
          }),
        ),
      );
      final repository = RemoteAuthRepository(
        api,
        googleTokenProvider: () async => 'test-token',
      );
      await expectLater(
        repository.loginWithGoogle(),
        throwsA(isA<AppFailure>().having((e) => e.message, 'message', message)),
      );
    },
  );

  test('password status is read from the shared profile endpoint', () async {
    final api = AuthApi(
      ApiClient(
        client: MockClient((request) async {
          expect(request.url.path.toLowerCase(), endsWith('/profile'));
          return http.Response(
            jsonEncode({
              'success': true,
              'data': {
                'fullName': 'Nguyễn Minh Ánh',
                'hasPassword': false,
                'isGoogleLinked': true,
              },
            }),
            200,
            headers: {'content-type': 'application/json'},
          );
        }),
      ),
    );
    final status = await RemoteAuthRepository(api).getPasswordStatus();
    expect(status.hasPassword, isFalse);
    expect(status.isGoogleLinked, isTrue);
  });
  test(
    'Google sign-in preserves backend user identity and cancellation sends no request',
    () async {
      var calls = 0;
      final api = AuthApi(
        ApiClient(
          client: MockClient((request) async {
            calls++;
            expect(request.url.path, endsWith('/auth/google'));
            expect(jsonDecode(request.body)['idToken'], 'google-id-token');
            return http.Response(
              jsonEncode({
                'success': true,
                'data': {
                  'token': 'jwt',
                  'refreshToken': 'refresh',
                  'userId': 'existing-user',
                  'email': 'user@gmail.com',
                  'fullName': 'User',
                  'role': 'Customer',
                },
              }),
              200,
              headers: {'content-type': 'application/json'},
            );
          }),
        ),
      );
      final repository = RemoteAuthRepository(
        api,
        googleTokenProvider: () async => 'google-id-token',
      );
      final result = await repository.loginWithGoogle();
      expect(result!.user.id, 'existing-user');
      expect(result.refreshToken, 'refresh');
      final cancelled = RemoteAuthRepository(
        api,
        googleTokenProvider: () async => null,
      );
      expect(await cancelled.loginWithGoogle(), isNull);
      expect(calls, 1);
    },
  );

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
