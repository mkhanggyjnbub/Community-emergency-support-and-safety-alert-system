import 'dart:convert';

import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/auth_api.dart';
import 'package:community_emergency_sos/data/repositories/remote_auth_repository.dart';
import 'package:community_emergency_sos/services/secure_storage_service.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "expired reset session keeps HTTP 410 for recovery in provider": "[UT390-01] ExpiredPasswordResetSessionTransport_HTTP410ForRecoveryInProvider_KeepsHTTP410ForRecoveryInProvider",
  "password and Google login send the hashed Android identity": "[UT392-01] SendDeviceIdentityOnLogin_SendsHashedAndroidIdentity",
  "registration challenge follows resend into OTP verification": "[UT391-01] RegistrationChallengeResendAndVerification_RegistrationChallengeFollowsResendIntoOTPVerification_RegistrationChallengeFollowsResendIntoOTPVerification",
  "fallback installation identity survives token deletion and a new storage service": "[UT511-01] InstallationIdentityStorage_FallbackIdentitySurvivesTokenDeletion"
};


void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const authDeviceChannel = MethodChannel('community_sos/auth_device');
  const androidId = '01abcdef12345678';
  const androidIdentifier =
      'android-id:v1:e156426bc14f5e5399ec3260ff04783125bcad4a01043e46da6747b62874d3a3';

  void mockAndroidId(Future<Object?> Function(MethodCall)? handler) {
    final messenger =
        TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
    messenger.setMockMethodCallHandler(authDeviceChannel, handler);
    addTearDown(
      () => messenger.setMockMethodCallHandler(authDeviceChannel, null),
    );
  }

  test(
    reportCaseTitle('expired reset session keeps HTTP 410 for recovery in provider', reportTitles),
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

  test(reportCaseTitle('password and Google login send the hashed Android identity', reportTitles), () async {
    debugDefaultTargetPlatformOverride = TargetPlatform.android;
    addTearDown(() => debugDefaultTargetPlatformOverride = null);
    mockAndroidId((call) async {
      expect(call.method, 'getAndroidId');
      return androidId;
    });
    final sent = <Map<String, dynamic>>[];
    final client = ApiClient(
      client: MockClient((request) async {
        sent.add(jsonDecode(request.body) as Map<String, dynamic>);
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
      deviceInfoProvider: SecureStorageService().loginDeviceInfo,
      googleTokenProvider: () async => 'google-token',
    );
    await repository.login(' user@example.com ', 'password');
    await repository.loginWithGoogle();
    expect(sent.first, {
      'deviceIdentifier': androidIdentifier,
      'deviceName': 'SOS android',
      'platform': 'android',
      'username': 'user@example.com',
      'password': 'password',
      'loginType': 'USER',
    });
    expect(sent.last, {
      'deviceIdentifier': androidIdentifier,
      'deviceName': 'SOS android',
      'platform': 'android',
      'idToken': 'google-token',
      'loginType': 'USER',
      'existingPassword': null,
    });
  });

  test(reportCaseTitle('registration challenge follows resend into OTP verification', reportTitles), () async {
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
    reportCaseTitle(
      'fallback installation identity survives token deletion and a new storage service',
      reportTitles,
    ),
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

  test(
    'Android identity is stable with fresh app storage for the same OS ID',
    () async {
      debugDefaultTargetPlatformOverride = TargetPlatform.android;
      addTearDown(() => debugDefaultTargetPlatformOverride = null);
      var nativeId = androidId;
      mockAndroidId((_) async => nativeId);
      FlutterSecureStorage.setMockInitialValues({
        'login_device_identifier': 'previous-installation-id',
      });
      final first = await SecureStorageService().loginDeviceInfo();
      expect(first['deviceIdentifier'], androidIdentifier);

      FlutterSecureStorage.setMockInitialValues({});
      nativeId = '  1ABCDEF12345678  ';
      expect(await SecureStorageService().loginDeviceInfo(), first);

      nativeId = '11abcdef12345678';
      final different = await SecureStorageService().loginDeviceInfo();
      expect(different['deviceIdentifier'], isNot(androidIdentifier));
    },
  );

  test(
    'a missing Android ID keeps the existing installation identity',
    () async {
      debugDefaultTargetPlatformOverride = TargetPlatform.android;
      addTearDown(() => debugDefaultTargetPlatformOverride = null);
      mockAndroidId((_) async => null);
      FlutterSecureStorage.setMockInitialValues({
        'login_device_identifier': 'previous-installation-id',
      });

      final device = await SecureStorageService().loginDeviceInfo();
      expect(device['deviceIdentifier'], 'previous-installation-id');
      expect(device['platform'], 'android');
    },
  );

  test(
    'iOS uses its installation identity without reading Android settings',
    () async {
      debugDefaultTargetPlatformOverride = TargetPlatform.iOS;
      addTearDown(() => debugDefaultTargetPlatformOverride = null);
      mockAndroidId((_) async {
        fail('iOS should not invoke the Android settings channel');
      });
      FlutterSecureStorage.setMockInitialValues({
        'login_device_identifier': 'ios-installation-id',
      });

      final device = await SecureStorageService().loginDeviceInfo();
      expect(device['deviceIdentifier'], 'ios-installation-id');
      expect(device['platform'], 'ios');
    },
  );
}
