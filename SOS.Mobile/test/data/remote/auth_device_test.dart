import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/auth_api.dart';
import 'package:community_emergency_sos/data/repositories/remote_auth_repository.dart';
import 'package:community_emergency_sos/services/secure_storage_service.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  test(
    'expired reset session keeps HTTP 410 for recovery in provider',
    () async {
      final client = ApiClient(
        client: MockClient(
          (request) async => http.Response(
            jsonEncode({
              'success': false,
              'message': 'Please request a new OTP.',
            }),
            410,
            headers: {'content-type': 'application/json'},
          ),
        ),
      );
      addTearDown(client.close);
      final repository = RemoteAuthRepository(AuthApi(client));
      await expectLater(
        repository.resetPassword(
          'u@example.com',
          'expired',
          'Str0ng! Pass',
          'Str0ng! Pass',
        ),
        throwsA(
          isA<AppFailure>().having((error) => error.statusCode, 'status', 410),
        ),
      );
    },
  );

  test('login sends device identity and platform through repository', () async {
    Map<String, dynamic>? sent;
    final client = ApiClient(
      client: MockClient((request) async {
        expect(request.url.path, '/api/auth/login_user');
        sent = jsonDecode(request.body) as Map<String, dynamic>;
        return http.Response(
          jsonEncode({
            'success': true,
            'data': {
              'token': 'jwt',
              'refreshToken': 'refresh',
              'userId': 'id',
              'fullName': 'User',
            },
          }),
          200,
        );
      }),
    );
    addTearDown(client.close);
    final repository = RemoteAuthRepository(
      AuthApi(client),
      deviceInfoProvider: () async => {
        'deviceIdentifier': 'phone-A',
        'deviceName': 'SOS android',
        'platform': 'android',
      },
    );
    await repository.login(' user@example.com ', 'password');
    expect(sent, {
      'deviceIdentifier': 'phone-A',
      'deviceName': 'SOS android',
      'platform': 'android',
      'username': 'user@example.com',
      'password': 'password',
    });
  });

  test('registration challenge follows resend into OTP verification', () async {
    final sent = <Map<String, dynamic>>[];
    final client = ApiClient(
      client: MockClient((request) async {
        sent.add(jsonDecode(request.body) as Map<String, dynamic>);
        final challenge = request.url.path.endsWith('/register')
            ? 'first-id'
            : 'renewed-id';
        return http.Response(
          jsonEncode({
            'success': true,
            'data': {'challengeId': challenge},
          }),
          200,
        );
      }),
    );
    addTearDown(client.close);
    final repository = RemoteAuthRepository(AuthApi(client));
    await repository.register(
      'User',
      '0918765432',
      'user@example.test',
      'Str0ng!Pass',
    );
    await repository.resendRegistrationOtp('USER@example.test');
    expect(sent[1]['challengeId'], 'first-id');
    await repository.verifyOtp('user@example.test', '123456');
    expect(sent[2]['challengeId'], 'renewed-id');
  });

  test(
    'device identity survives token deletion and a new storage service',
    () async {
      FlutterSecureStorage.setMockInitialValues({});
      debugDefaultTargetPlatformOverride = TargetPlatform.android;
      addTearDown(() => debugDefaultTargetPlatformOverride = null);
      final storage = SecureStorageService();
      final before = await storage.loginDeviceInfo();
      expect(before['platform'], 'android');
      expect(before['deviceIdentifier'], matches(RegExp(r'^[0-9a-f]{64}$')));
      await storage.writeAccessToken('jwt');
      await storage.writeRefreshToken('refresh');
      await storage.deleteAccessToken();
      await storage.deleteRefreshToken();
      final after = await SecureStorageService().loginDeviceInfo();
      expect(after, before);
      expect(await storage.readRefreshToken(), isNull);
    },
  );
}
