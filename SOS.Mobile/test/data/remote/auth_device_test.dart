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
import '../../unit_case_titles.dart';

const reportTitles = {
  "expired reset session keeps HTTP 410 for recovery in provider": "[UT390-01] ExpiredPasswordResetSessionTransport_HTTP410ForRecoveryInProvider_KeepsHTTP410ForRecoveryInProvider",
  "login sends device identity and platform through repository": "[UT392-01] SendDeviceIdentityOnLogin_LoginSendsDeviceIdentityAndPlatformThroughRepository_LoginSendsDeviceIdentityAndPlatformThroughRepository",
  "registration challenge follows resend into OTP verification": "[UT391-01] RegistrationChallengeResendAndVerification_RegistrationChallengeFollowsResendIntoOTPVerification_RegistrationChallengeFollowsResendIntoOTPVerification",
  "device identity survives token deletion and a new storage service": "[UT511-01] InstallationIdentityStorage_DeviceIdentitySurvivesTokenDeletionAndANewStorageService_DeviceIdentitySurvivesTokenDeletionAndANewStorageService"
};


void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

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

  test(reportCaseTitle('login sends device identity and platform through repository', reportTitles), () async {
    Map<String, dynamic>? sent;
    final client = ApiClient(
      client: MockClient((request) async {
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
      'loginType': 'USER',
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
    reportCaseTitle('device identity survives token deletion and a new storage service', reportTitles),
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
