import 'dart:async';
import 'dart:convert';

import 'package:community_emergency_sos/main.dart' as entrypoint;
import 'package:community_emergency_sos/staff/app/app.dart';
import 'package:community_emergency_sos/staff/data/remote/api_client.dart';
import 'package:community_emergency_sos/staff/data/remote/auth_api.dart';
import 'package:community_emergency_sos/staff/data/remote/notification_api.dart';
import 'package:community_emergency_sos/staff/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/staff/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/staff/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/staff/models/staff_session.dart';
import 'package:community_emergency_sos/staff/presentation/screens/auth/staff_login_screen.dart';
import 'package:community_emergency_sos/staff/presentation/screens/notifications/staff_inbox_screen.dart';
import 'package:community_emergency_sos/staff/providers/notification_provider.dart';
import 'package:community_emergency_sos/staff/providers/session_provider.dart';
import 'package:community_emergency_sos/staff/services/notification_service.dart';
import 'package:community_emergency_sos/staff/services/signalr_service.dart';
import 'package:flutter/services.dart' show MethodChannel, appFlavor;
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../unit_case_titles.dart';

const reportTitles = {
  "sign-in uses the staff account domain and mobile installation": "[UT516-01] StaffPasswordSignIn_SignInUsesTheStaffAccountDomainAndMobileInstallation_SignInUsesTheStaffAccountDomainAndMobileInstallation",
  "Google sign-in sends the ID token in the Staff account domain": "[UT514-01] StaffGoogleSignIn_GoogleSignInSendsTheIDTokenInTheStaffAccountDomain_GoogleSignInSendsTheIDTokenInTheStaffAccountDomain"
};


void main() {
  setUp(() {
    FlutterSecureStorage.setMockInitialValues({});
    SharedPreferences.setMockInitialValues({});
  });

  testWidgets(reportCaseTitle('staff form fits a small phone and validates credentials', reportTitles), (
    tester,
  ) async {
    await tester.binding.setSurfaceSize(const Size(320, 568));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    if (appFlavor == 'staff') {
      await entrypoint.main();
    } else {
      await tester.pumpWidget(const StaffApp());
    }
    await tester.pumpAndSettle();

    expect(find.text('Staff Login'), findsOneWidget);
    expect(find.text('Staff email address'), findsOneWidget);
    expect(find.text('Forgot password?'), findsOneWidget);
    await tester.ensureVisible(find.text('Sign in with Google'));
    expect(tester.takeException(), isNull);

    final submit = find.widgetWithText(FilledButton, 'Login as Staff');
    await tester.ensureVisible(submit);
    await tester.tap(submit);
    await tester.pumpAndSettle();
    expect(find.text('Enter your staff email address.'), findsOneWidget);
    expect(find.text('Enter your password.'), findsOneWidget);

    await tester.enterText(find.byKey(const ValueKey('staff-email')), 'wrong');
    await tester.ensureVisible(submit);
    await tester.tap(submit);
    await tester.pumpAndSettle();
    expect(find.text('Enter a valid email address.'), findsOneWidget);
  });

  testWidgets(reportCaseTitle('staff can toggle the password without clearing it', reportTitles), (
    tester,
  ) async {
    await tester.pumpWidget(const StaffApp());
    await tester.pumpAndSettle();
    final password = find.byKey(const ValueKey('staff-password'));
    final editable = find.descendant(
      of: password,
      matching: find.byType(EditableText),
    );

    await tester.enterText(password, 'sample-password');
    expect(tester.widget<EditableText>(editable).obscureText, isTrue);

    await tester.tap(find.byTooltip('Show password'));
    await tester.pumpAndSettle();
    expect(tester.widget<EditableText>(editable).obscureText, isFalse);
    expect(
      tester.widget<EditableText>(editable).controller.text,
      'sample-password',
    );

    await tester.tap(find.byTooltip('Hide password'));
    await tester.pumpAndSettle();
    expect(tester.widget<EditableText>(editable).obscureText, isTrue);
  });

  testWidgets(reportCaseTitle('staff home opens and reads the selected system notification', reportTitles), (
    tester,
  ) async {
    const id = '27f2050e-6729-4688-9b36-1b45678e801b';
    const preview =
        'Your shift begins soon. Please bring your radio to dispatch.';
    const storedSession = StaffSession(
      id: 'staff',
      name: 'Staff member',
      role: 'Dispatcher',
      accessToken: 'staff-expired',
      refreshToken: 'staff-refresh',
    );
    FlutterSecureStorage.setMockInitialValues({
      'staff_session': jsonEncode(storedSession.toJson()),
    });
    var detailReads = 0;
    var refreshes = 0;
    final client = ApiClient(
      client: MockClient((request) async {
        final authorization = request.headers['Authorization'];
        if (request.url.path == '/api/auth/refresh') {
          refreshes++;
          expect(jsonDecode(request.body), {'refreshToken': 'staff-refresh'});
          return http.Response(
            jsonEncode({
              'data': {...storedSession.toJson(), 'token': 'staff-access'},
            }),
            200,
          );
        }
        if (request.url.path == '/api/auth/session') {
          if (authorization == 'Bearer staff-expired') {
            return http.Response('', 401);
          }
          expect(authorization, 'Bearer staff-access');
          return http.Response(
            jsonEncode({
              'data': {'userId': 'staff', 'loginType': 'STAFF'},
            }),
            200,
          );
        }
        expect(authorization, 'Bearer staff-access');
        if (request.url.path == '/api/auth/logout') {
          return http.Response('', 204);
        }
        final detail = request.url.path.endsWith('/$id');
        if (detail) detailReads++;
        final item = {
          'notificationId': id,
          'title': 'Shift reminder',
          'summary':
              'Your shift begins soon.\nPlease bring your radio to dispatch.',
          'senderName': 'Dispatch',
          'createdAt': '2026-12-03T08:00:00Z',
          'isRead': detailReads > 0,
          if (detail) 'content': 'Report to the dispatch desk at 08:30.',
        };
        return http.Response(jsonEncode(detail ? item : [item]), 200);
      }),
    );
    final storage = SessionRepository();
    final session = SessionProvider(storage, AuthRepository(AuthApi(client)));
    await session.restore();
    expect(refreshes, 1);
    expect((await storage.read())?.accessToken, 'staff-access');
    final notifications = NotificationProvider(
      NotificationRepository(NotificationApi(client)),
      session,
      NotificationService(),
      _StubSignalR(),
    );
    addTearDown(() {
      notifications.dispose();
      session.dispose();
      client.close();
    });
    await notifications.reload();
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: session),
          ChangeNotifierProvider.value(value: notifications),
        ],
        child: const MaterialApp(home: StaffInboxScreen()),
      ),
    );
    expect(find.text('Notifications'), findsOneWidget);
    expect(find.text('Shift reminder'), findsOneWidget);
    final previewText = tester.widget<Text>(find.text(preview));
    expect(previewText.maxLines, 1);
    expect(previewText.overflow, TextOverflow.ellipsis);
    expect(notifications.notifications.single.isRead, isFalse);

    notifications.openNotification.value = id;
    await tester.pumpAndSettle();
    expect(find.text('Report to the dispatch desk at 08:30.'), findsOneWidget);
    expect(detailReads, 1);
    expect(notifications.notifications.single.isRead, isTrue);

    await session.signOut();
    await tester.pumpAndSettle();
    expect(find.text('Report to the dispatch desk at 08:30.'), findsNothing);
    expect(notifications.notifications, isEmpty);
    expect(await storage.read(), isNull);
  });

  test(
    reportCaseTitle('sign-in uses the staff account domain and mobile installation', reportTitles),
    () async {
      final client = ApiClient(
        client: MockClient((request) async {
          expect(request.url.path, '/api/auth/login');
          expect(request.method, 'POST');
          final body = jsonDecode(request.body) as Map<String, dynamic>;
          expect(body['loginType'], 'STAFF');
          expect(body['platform'], 'android');
          expect(body['deviceIdentifier'], 'staff-device');
          return http.Response(
            jsonEncode({
              'data': {
                'loginType': 'STAFF',
                'userId': 'staff',
                'fullName': 'Staff member',
                'role': 'Dispatcher',
                'token': 'staff-access',
                'refreshToken': 'staff-refresh',
              },
            }),
            200,
          );
        }),
      );
      addTearDown(client.close);
      final session = await AuthRepository(AuthApi(client)).login(
        email: 'staff@example.test',
        password: 'test-password',
        platform: 'android',
        deviceIdentifier: 'staff-device',
      );
      expect(session.accessToken, 'staff-access');
    },
  );

  testWidgets(reportCaseTitle('Google sign-in can start without an email or password', reportTitles), (
    tester,
  ) async {
    String? existingPassword;
    await tester.pumpWidget(
      MaterialApp(
        home: StaffLoginScreen(
          signIn: (_, _) async => fail('Unexpected password sign-in'),
          signInWithGoogle: (password) async {
            existingPassword = password;
          },
        ),
      ),
    );
    final google = find.text('Sign in with Google');
    await tester.ensureVisible(google);
    await tester.tap(google);
    await tester.pumpAndSettle();
    expect(existingPassword, '');
    expect(find.text('Enter your staff email address.'), findsNothing);
  });

  test(
    reportCaseTitle('Google sign-in sends the ID token in the Staff account domain', reportTitles),
    () async {
      final client = ApiClient(
        client: MockClient((request) async {
          expect(request.url.path, '/api/auth/google');
          expect(request.method, 'POST');
          expect(jsonDecode(request.body), {
            'idToken': 'test-google-id-token',
            'existingPassword': 'test-existing-password',
            'deviceIdentifier': 'staff-device',
            'deviceName': 'Community SOS Staff',
            'platform': 'android',
            'loginType': 'STAFF',
          });
          return http.Response(
            jsonEncode({
              'data': {
                'loginType': 'STAFF',
                'userId': 'staff',
                'fullName': 'Staff member',
                'role': 'Dispatcher',
                'token': 'staff-access',
                'refreshToken': 'staff-refresh',
              },
            }),
            200,
          );
        }),
      );
      addTearDown(client.close);
      final session = await AuthRepository(AuthApi(client)).loginWithGoogle(
        idToken: 'test-google-id-token',
        existingPassword: 'test-existing-password',
        platform: 'android',
        deviceIdentifier: 'staff-device',
      );
      expect(session.accessToken, 'staff-access');
    },
  );

  testWidgets(
    reportCaseTitle('asks before login and remembers a denied notification permission', reportTitles),
    (tester) async {
      AndroidFlutterLocalNotificationsPlugin.registerWith();
      const channel = MethodChannel(
        'dexterous.com/flutter/local_notifications',
      );
      final messenger = tester.binding.defaultBinaryMessenger;
      final decision = Completer<bool>();
      var requests = 0;
      messenger.setMockMethodCallHandler(channel, (call) async {
        switch (call.method) {
          case 'areNotificationsEnabled':
            return false;
          case 'requestNotificationsPermission':
            requests++;
            return decision.future;
          default:
            return null;
        }
      });
      addTearDown(() => messenger.setMockMethodCallHandler(channel, null));

      await tester.pumpWidget(const StaffApp());
      await tester.pump();
      expect(requests, 1);
      expect(find.text('Staff Login'), findsNothing);

      decision.complete(false);
      await tester.pumpAndSettle();
      expect(find.text('Staff Login'), findsOneWidget);

      await tester.pumpWidget(const SizedBox.shrink());
      await tester.pumpWidget(const StaffApp());
      await tester.pumpAndSettle();
      expect(find.text('Staff Login'), findsOneWidget);
      expect(requests, 1);
    },
    variant: const TargetPlatformVariant({TargetPlatform.android}),
  );
}

class _StubSignalR extends Fake implements SignalRService {
  @override
  Future<void> connect({
    required Future<String> Function() accessToken,
    required void Function(String?) onNotification,
    required void Function() onReconnected,
  }) async {
    expect(await accessToken(), 'staff-access');
  }

  @override
  Future<void> stop() async {}
}
