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
import '../../unit_case_titles.dart';

const reportTitles = {
  "[UT001-80] Login_NewDeviceProof_CompletesWithoutResendingPassword": "[UT410-01] Login_NewDeviceProof_CompletesWithoutResendingPassword",
  "[UT001-81] Login_Http307_HidesResponseBody": "[UT409-01] Login_Http307_HidesResponseBody",
  "[UT001-82] Login_Http404_HidesResponseBody": "[UT409-02] Login_Http404_HidesResponseBody",
  "[UT001-83] Login_Http405_HidesResponseBody": "[UT409-03] Login_Http405_HidesResponseBody",
  "[UT094-80] GoogleLogin_Http401_MapsFailureKind": "[UT411-01] LoginWithGoogle_Http401_MapsFailureKind",
  "[UT094-81] GoogleLogin_Http403_MapsFailureKind": "[UT411-02] LoginWithGoogle_Http403_MapsFailureKind",
  "[UT094-82] GoogleLogin_Http500_MapsFailureKind": "[UT411-03] LoginWithGoogle_Http500_MapsFailureKind",
  "[UT094-83] GoogleLogin_HandshakeException_MapsNetworkFailure": "[UT411-04] LoginWithGoogle_HandshakeException_MapsNetworkFailure",
  "[UT094-84] GoogleLogin_SocketException_MapsNetworkFailure": "[UT411-05] LoginWithGoogle_SocketException_MapsNetworkFailure",
  "[UT094-85] GoogleLogin_TimeoutException_MapsNetworkFailure": "[UT411-06] LoginWithGoogle_TimeoutException_MapsNetworkFailure",
  "[UT094-86] GoogleLogin_ClientException_MapsNetworkFailure": "[UT411-07] LoginWithGoogle_ClientException_MapsNetworkFailure",
  "[UT094-87] GoogleLogin_ExistingRefreshToken_ExchangesSosToken": "[UT412-01] RefreshToken_ExistingRefreshToken_ExchangesSosToken",
  "[UT094-88] GoogleLogin_UnexpectedStaffResponse_RejectsMobileSession": "[UT411-08] LoginWithGoogle_UnexpectedStaffResponse_RejectsMobileSession",
  "[UT094-89] GoogleLogin_AccessDenied_PreservesUserDomainAndMessage": "[UT411-09] LoginWithGoogle_AccessDenied_PreservesUserDomainAndMessage",
  "[UT046-80] ViewProfile_PasswordStatus_ReadsSharedProfile": "[UT408-01] GetPasswordStatus_PasswordStatus_ReadsSharedProfile",
  "[UT094-90] GoogleLogin_IdentityOrCancellation_UsesServerIdentity": "[UT411-10] LoginWithGoogle_IdentityOrCancellation_UsesServerIdentity",
  "[UT001-84] Login_ValidUserResponse_MapsIdentityAndSosSettings": "[UT409-04] Login_ValidUserResponse_MapsIdentityAndSosSettings",
  "[UT001-85] Login_InvalidCredentials_MapsUnauthorizedFailure": "[UT409-05] Login_InvalidCredentials_MapsUnauthorizedFailure"
};


void main() {
  test(
    reportCaseTitle('[UT001-80] Login_NewDeviceProof_CompletesWithoutResendingPassword', reportTitles),
    () async {
      // Arrange: Chuẩn bị máy chủ yêu cầu xác minh thiết bị bằng OTP.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh chỉ gửi bằng chứng thiết bị và OTP, không gửi lại mật khẩu.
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
      reportCaseTitle('[${const {307: 'UT001-81', 404: 'UT001-82', 405: 'UT001-83'}[status]}] Login_Http${status}_HidesResponseBody', reportTitles),
      () async {
        // Arrange: Chuẩn bị phản hồi HTTP có nội dung nhạy cảm.
        // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
        // Assert: Xác minh giữ mã HTTP nhưng ẩn nội dung phản hồi.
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
    test(
      reportCaseTitle('[${const {401: 'UT094-80', 403: 'UT094-81', 500: 'UT094-82'}[status]}] GoogleLogin_Http${status}_MapsFailureKind', reportTitles),
      () async {
        // Arrange: Chuẩn bị API đăng nhập Google trả mã HTTP lỗi.
        // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
        // Assert: Xác minh ánh xạ đúng nhóm lỗi ứng dụng.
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
      },
    );
  }
  for (final error in [
    const HandshakeException('certificate rejected'),
    const SocketException('offline'),
    TimeoutException('timeout'),
    http.ClientException('disconnected'),
  ]) {
    test(
      reportCaseTitle('[${const {'HandshakeException': 'UT094-83', 'SocketException': 'UT094-84', 'TimeoutException': 'UT094-85', 'ClientException': 'UT094-86'}[error.runtimeType.toString()]}] GoogleLogin_${error.runtimeType}_MapsNetworkFailure', reportTitles),
      () async {
        // Arrange: Chuẩn bị kết nối đăng nhập Google bị lỗi.
        // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
        // Assert: Xác minh phân loại đúng lỗi mạng.
        final client = ApiClient(client: MockClient((_) async => throw error));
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
              FailureKind.network,
            ),
          ),
        );
      },
    );
  }
  test(
    reportCaseTitle('[UT094-87] GoogleLogin_ExistingRefreshToken_ExchangesSosToken', reportTitles),
    () async {
      // Arrange: Chuẩn bị người dùng đã đăng nhập Google và có token làm mới.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh gửi token làm mới của ứng dụng.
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
    },
  );
  test(
    reportCaseTitle('[UT094-88] GoogleLogin_UnexpectedStaffResponse_RejectsMobileSession', reportTitles),
    () async {
      // Arrange: Chuẩn bị API trả thành công nhưng thuộc vai trò nhân viên.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh từ chối phiên không phù hợp với ứng dụng Mobile.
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
    reportCaseTitle('[UT094-89] GoogleLogin_AccessDenied_PreservesUserDomainAndMessage', reportTitles),
    () async {
      // Arrange: Chuẩn bị API trả từ chối quyền đăng nhập.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh gửi đúng loại USER và giữ thông báo từ máy chủ.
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

  test(reportCaseTitle('[UT046-80] ViewProfile_PasswordStatus_ReadsSharedProfile', reportTitles), () async {
    // Arrange: Chuẩn bị API hồ sơ trả cờ liên kết Google và mật khẩu.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh đọc đúng endpoint và hai cờ trạng thái.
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
    reportCaseTitle('[UT094-90] GoogleLogin_IdentityOrCancellation_UsesServerIdentity', reportTitles),
    () async {
      // Arrange: Chuẩn bị đăng nhập Google thành công hoặc người dùng hủy.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh giữ danh tính từ backend và không gọi API khi hủy.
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

  test(
    reportCaseTitle('[UT001-84] Login_ValidUserResponse_MapsIdentityAndSosSettings', reportTitles),
    () async {
      // Arrange: Chuẩn bị API trả hồ sơ và cấu hình SOS hợp lệ.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh ánh xạ đúng token, hồ sơ, vai trò và cấu hình SOS.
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
    },
  );

  test(reportCaseTitle('[UT001-85] Login_InvalidCredentials_MapsUnauthorizedFailure', reportTitles), () async {
    // Arrange: Chuẩn bị đăng nhập bằng mật khẩu sai.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh phân loại lỗi HTTP 401 là không được phép.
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
  });
}
