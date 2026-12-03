import 'dart:convert';

import 'package:community_emergency_sos_staff/main.dart';
import 'package:community_emergency_sos_staff/staff_api.dart';
import 'package:community_emergency_sos_staff/staff_inbox_screen.dart';
import 'package:community_emergency_sos_staff/staff_login_screen.dart';
import 'package:community_emergency_sos_staff/staff_workspace.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  setUp(() => FlutterSecureStorage.setMockInitialValues({}));

  testWidgets('staff form fits a small phone and validates credentials', (
    tester,
  ) async {
    await tester.binding.setSurfaceSize(const Size(320, 568));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    await tester.pumpWidget(const StaffApp());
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

  testWidgets('staff can toggle the password without clearing it', (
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

  testWidgets('staff home opens and reads the selected system notification', (
    tester,
  ) async {
    const id = '27f2050e-6729-4688-9b36-1b45678e801b';
    var detailReads = 0;
    final api = StaffApi(
      client: MockClient((request) async {
        expect(request.headers['Authorization'], 'Bearer staff-access');
        final detail = request.url.path.endsWith('/$id');
        if (detail) detailReads++;
        final item = {
          'notificationId': id,
          'title': 'Shift reminder',
          'summary': 'Your shift begins soon.',
          'senderName': 'Dispatch',
          'createdAt': '2026-12-03T08:00:00Z',
          'isRead': detailReads > 0,
          if (detail) 'content': 'Report to the dispatch desk at 08:30.',
        };
        return http.Response(jsonEncode(detail ? item : [item]), 200);
      }),
    );
    final workspace = StaffWorkspace(api: api)
      ..session = const StaffSession(
        id: 'staff',
        name: 'Staff member',
        role: 'Dispatcher',
        accessToken: 'staff-access',
        refreshToken: 'staff-refresh',
      );
    addTearDown(workspace.dispose);
    await workspace.reload();
    await tester.pumpWidget(
      MaterialApp(
        home: ListenableBuilder(
          listenable: workspace,
          builder: (context, _) => StaffInboxScreen(workspace: workspace),
        ),
      ),
    );
    expect(find.text('Notifications'), findsOneWidget);
    expect(find.text('Shift reminder'), findsOneWidget);
    expect(workspace.notifications.single.isRead, isFalse);

    workspace.openNotification.value = id;
    await tester.pumpAndSettle();
    expect(find.text('Report to the dispatch desk at 08:30.'), findsOneWidget);
    expect(detailReads, 1);
    expect(workspace.notifications.single.isRead, isTrue);
  });

  test(
    'sign-in uses the staff account domain and mobile installation',
    () async {
      final api = StaffApi(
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
      addTearDown(api.close);
      final session = await api.login(
        email: 'staff@example.test',
        password: 'test-password',
        platform: 'android',
        deviceIdentifier: 'staff-device',
      );
      expect(session.accessToken, 'staff-access');
    },
  );

  testWidgets('Google sign-in can start without an email or password', (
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
    'Google sign-in sends the ID token in the Staff account domain',
    () async {
      final api = StaffApi(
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
      addTearDown(api.close);
      final session = await api.loginWithGoogle(
        idToken: 'test-google-id-token',
        existingPassword: 'test-existing-password',
        platform: 'android',
        deviceIdentifier: 'staff-device',
      );
      expect(session.accessToken, 'staff-access');
    },
  );
}
