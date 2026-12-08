import 'dart:async';
import 'dart:convert';

import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/services/google_sign_in_service.dart'
    as shared;
import 'package:community_emergency_sos/staff/data/remote/api_client.dart';
import 'package:community_emergency_sos/staff/data/remote/auth_api.dart';
import 'package:community_emergency_sos/staff/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/staff/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/staff/providers/auth_provider.dart';
import 'package:community_emergency_sos/staff/providers/session_provider.dart';
import 'package:community_emergency_sos/staff/presentation/screens/auth/staff_login_screen.dart';
import 'package:community_emergency_sos/staff/services/google_sign_in_service.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "shared Google token creates and persists only a Staff session": "[UT517-04] StaffGoogleAuthentication_AndPersistsOnlyAStaffSession_CreatesAndPersistsOnlyAStaffSession",
  "canceling shared Google sign-in sends no request or session": "[UT517-02] StaffGoogleAuthentication_CancelingSharedGoogleSignInSendsNoRequestOrSession_CancelingSharedGoogleSignInSendsNoRequestOrSession",
  "retry clears cancellation feedback before starting Google again": "[UT515-02] StaffGoogleSignInInterface_RetryClearsCancellationFeedbackBeforeStartingGoogleAgain_RetryClearsCancellationFeedbackBeforeStartingGoogleAgain",
  "shared configuration errors remain visible and can be retried": "[UT515-03] StaffGoogleSignInInterface_SharedConfigurationErrorsRemainVisibleAndCanBeRetried_SharedConfigurationErrorsRemainVisibleAndCanBeRetried",
  "repeated taps share one pending Google sign-in": "[UT515-01] StaffGoogleSignInInterface_RepeatedTapsShareOnePendingGoogleSignIn_RepeatedTapsShareOnePendingGoogleSignIn",
  "a User response cannot become a Staff session": "[UT517-01] StaffGoogleAuthentication_AUserResponseCannotBecomeAStaffSession_AUserResponseCannotBecomeAStaffSession",
  "disposing Staff auth before Google returns sends no request": "[UT517-03] StaffGoogleAuthentication_SendsNoRequest_ReturnsSendsNoRequest"
};


class _GoogleStub extends shared.GoogleSignInService {
  Future<String?> Function() onAuthenticate = () async => 'google-id-token';
  int calls = 0;

  @override
  Future<String?> authenticate() {
    calls++;
    return onAuthenticate();
  }
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const authDeviceChannel = MethodChannel('community_sos/auth_device');

  void mockAndroidId(String? androidId) {
    debugDefaultTargetPlatformOverride = TargetPlatform.android;
    final messenger =
        TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
    messenger.setMockMethodCallHandler(authDeviceChannel, (call) async {
      expect(call.method, 'getAndroidId');
      return androidId;
    });
    addTearDown(() {
      debugDefaultTargetPlatformOverride = null;
      messenger.setMockMethodCallHandler(authDeviceChannel, null);
    });
  }

  late _GoogleStub google;
  late ApiClient client;
  late SessionRepository storage;
  late SessionProvider session;
  late AuthProvider auth;
  late List<http.Request> requests;
  late Map<String, String> response;

  setUp(() async {
    FlutterSecureStorage.setMockInitialValues({});
    requests = [];
    response = {
      'loginType': 'STAFF',
      'userId': 'staff-id',
      'fullName': 'Staff member',
      'role': 'Dispatcher',
      'token': 'staff-access',
      'refreshToken': 'staff-refresh',
    };
    client = ApiClient(
      client: MockClient((request) async {
        requests.add(request);
        return http.Response(jsonEncode({'data': response}), 200);
      }),
    );
    storage = SessionRepository();
    final repository = AuthRepository(AuthApi(client));
    session = SessionProvider(storage, repository);
    await session.restore();
    google = _GoogleStub();
    auth = AuthProvider(
      repository,
      storage,
      session,
      GoogleSignInService(google: google),
    );
  });

  tearDown(() {
    auth.dispose();
    session.dispose();
    client.close();
  });

  test(
    reportCaseTitle('shared Google token creates and persists only a Staff session', reportTitles),
    () async {
      await auth.signInWithGoogle('existing-password');

      final request = requests.single;
      final body = jsonDecode(request.body) as Map<String, dynamic>;
      expect(request.url.path, '/api/auth/google');
      expect(request.method, 'POST');
      expect(body['idToken'], 'google-id-token');
      expect(body['loginType'], 'STAFF');
      expect(body['existingPassword'], 'existing-password');
      expect(body['deviceIdentifier'], isNotEmpty);
      expect(session.session?.id, 'staff-id');
      expect(session.session?.role, 'Dispatcher');
      expect((await storage.read())?.accessToken, 'staff-access');
      expect(auth.error, isNull);
      expect(auth.signingIn, isFalse);
    },
  );

  test(
    'Staff Android sends its own Android identity for both sign-in methods',
    () async {
      mockAndroidId('01abcdef12345678');
      const identifier =
          'android-id:v1:93979ad1f07d075918e7e557ff9b8ed3a6ee3661a4fc951a0a9acd488ae26b95';
      await auth.signIn('staff@example.test', 'password');
      await auth.signInWithGoogle('');

      expect(requests.map((request) => request.url.path), [
        '/api/auth/login',
        '/api/auth/google',
      ]);
      for (final request in requests) {
        final body = jsonDecode(request.body) as Map<String, dynamic>;
        expect(body['loginType'], 'STAFF');
        expect(body['platform'], 'android');
        expect(body['deviceIdentifier'], identifier);
      }
      expect(session.session?.id, 'staff-id');
      expect(auth.error, isNull);
    },
  );

  test(
    'Staff Android preserves the installation ID if Android ID is unavailable',
    () async {
      mockAndroidId(null);
      FlutterSecureStorage.setMockInitialValues({
        'staff_installation': 'existing-staff-installation',
      });

      await auth.signIn('staff@example.test', 'password');
      final body = jsonDecode(requests.single.body) as Map<String, dynamic>;
      expect(body['platform'], 'android');
      expect(body['deviceIdentifier'], 'existing-staff-installation');
    },
  );

  test(reportCaseTitle('canceling shared Google sign-in sends no request or session', reportTitles), () async {
    google.onAuthenticate = () async => null;

    await auth.signInWithGoogle('');

    expect(requests, isEmpty);
    expect(session.session, isNull);
    expect(await storage.read(), isNull);
    expect(auth.error, isNull);
    expect(auth.googleFeedback, contains('canceled or did not complete'));
    expect(auth.signingIn, isFalse);
  });

  test(
    reportCaseTitle('retry clears cancellation feedback before starting Google again', reportTitles),
    () async {
      google.onAuthenticate = () async => null;
      await auth.signInWithGoogle('');
      expect(auth.googleFeedback, isNotNull);

      final token = Completer<String?>();
      google.onAuthenticate = () => token.future;
      final attempt = auth.signInWithGoogle('');
      expect(auth.googleFeedback, isNull);
      expect(auth.signingIn, isTrue);

      token.complete('google-id-token');
      await attempt;
      expect(auth.googleFeedback, isNull);
      expect(auth.error, isNull);
      expect(requests, hasLength(1));
      expect(session.session?.id, 'staff-id');
    },
  );

  testWidgets(
    reportCaseTitle('Staff shows incomplete Google sign-in feedback on a small phone', reportTitles),
    (tester) async {
      await tester.binding.setSurfaceSize(const Size(320, 568));
      addTearDown(() => tester.binding.setSurfaceSize(null));
      google.onAuthenticate = () async => null;
      await tester.pumpWidget(
        MaterialApp(
          home: ListenableBuilder(
            listenable: auth,
            builder: (_, _) => StaffLoginScreen(
              signIn: auth.signIn,
              signInWithGoogle: auth.signInWithGoogle,
              signingIn: auth.signingIn,
              error: auth.error,
              googleFeedback: auth.googleFeedback,
            ),
          ),
        ),
      );
      final button = find.widgetWithText(OutlinedButton, 'Sign in with Google');
      await tester.ensureVisible(button);
      await tester.tap(button);
      await tester.pumpAndSettle();

      final feedback = find.byKey(const ValueKey('staff-google-feedback'));
      expect(feedback, findsOneWidget);
      expect(find.text(auth.googleFeedback!), findsOneWidget);
      expect(auth.error, isNull);
      expect(requests, isEmpty);
      expect(tester.widget<OutlinedButton>(button).onPressed, isNotNull);
      expect(tester.getRect(feedback).top, greaterThanOrEqualTo(0));
      expect(tester.getRect(feedback).bottom, lessThanOrEqualTo(568));
      expect(tester.takeException(), isNull);
    },
  );

  test(
    reportCaseTitle('shared configuration errors remain visible and can be retried', reportTitles),
    () async {
      const message =
          'Google sign-in configuration does not match this app build.';
      google.onAuthenticate = () async =>
          throw const AppFailure(FailureKind.unauthorized, message);

      await auth.signInWithGoogle('');

      expect(auth.error, message);
      expect(auth.signingIn, isFalse);
      expect(requests, isEmpty);
      expect(await storage.read(), isNull);

      google.onAuthenticate = () async => 'google-id-token';
      await auth.signInWithGoogle('');

      expect(requests, hasLength(1));
      expect(auth.error, isNull);
      expect(session.session?.id, 'staff-id');
    },
  );

  test(reportCaseTitle('repeated taps share one pending Google sign-in', reportTitles), () async {
    final token = Completer<String?>();
    google.onAuthenticate = () => token.future;

    final attempt = auth.signInWithGoogle('');
    await auth.signInWithGoogle('');
    expect(google.calls, 1);
    expect(auth.signingIn, isTrue);

    token.complete('google-id-token');
    await attempt;

    expect(requests, hasLength(1));
    expect(auth.signingIn, isFalse);
  });

  test(reportCaseTitle('a User response cannot become a Staff session', reportTitles), () async {
    response['loginType'] = 'USER';

    await auth.signInWithGoogle('');

    expect(auth.error, 'Sign in with a staff account.');
    expect(session.session, isNull);
    expect(await storage.read(), isNull);
  });

  test(reportCaseTitle('disposing Staff auth before Google returns sends no request', reportTitles), () async {
    final token = Completer<String?>();
    google.onAuthenticate = () => token.future;
    final disposedAuth = AuthProvider(
      AuthRepository(AuthApi(client)),
      storage,
      session,
      GoogleSignInService(google: google),
    );

    final attempt = disposedAuth.signInWithGoogle('');
    disposedAuth.dispose();
    token.complete('google-id-token');
    await attempt;

    expect(requests, isEmpty);
    expect(session.session, isNull);
    expect(await storage.read(), isNull);
  });
}
