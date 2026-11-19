import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/login_result.dart';
import 'package:community_emergency_sos/presentation/screens/auth/login_screen.dart';
import 'package:community_emergency_sos/providers/auth_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';

class _GoogleAuthRepository implements AuthRepository {
  int calls = 0;
  String? password;
  Future<LoginResult?> Function()? onGoogle;
  @override
  Future<LoginResult?> loginWithGoogle([String? existingPassword]) async {
    calls++;
    password = existingPassword;
    return onGoogle?.call();
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _UnusedSessionRepository implements SessionRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

void main() {
  late _GoogleAuthRepository repository;
  late SessionProvider session;
  late AuthProvider auth;
  setUp(() {
    repository = _GoogleAuthRepository();
    session = SessionProvider(_UnusedSessionRepository());
    auth = AuthProvider(repository: repository, sessionProvider: session);
  });
  tearDown(() {
    auth.dispose();
    session.dispose();
  });
  Future<void> mount(WidgetTester tester) async {
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: auth,
        child: MaterialApp(theme: AppTheme.light, home: const LoginScreen()),
      ),
    );
    await tester.pumpAndSettle();
  }

  testWidgets(
    'login offers an explicit guest entry without creating a session',
    (tester) async {
      var entered = false;
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          value: auth,
          child: MaterialApp(
            theme: AppTheme.light,
            home: LoginScreen(onContinueAsGuest: () => entered = true),
          ),
        ),
      );
      await tester.pumpAndSettle();
      await tester.ensureVisible(find.text('Continue as guest'));
      await tester.tap(find.text('Continue as guest'));
      expect(entered, isTrue);
      expect(repository.calls, 0);
      expect(session.hasAuthenticatedSession, isFalse);
    },
  );
  testWidgets(
    'Android Google button is tappable with blank credentials and has a full touch target',
    (tester) async {
      final pending = Completer<LoginResult?>();
      repository.onGoogle = () => pending.future;
      await mount(tester);
      final google = find.byKey(const ValueKey('google-login'));
      expect(tester.widget<OutlinedButton>(google).onPressed, isNotNull);
      expect(tester.getSize(google).height, greaterThanOrEqualTo(56));
      await tester.ensureVisible(google);
      await tester.tap(google);
      await tester.pump();
      expect(repository.calls, 1);
      expect(repository.password, '');
      expect(find.text('Email is required.'), findsNothing);
      expect(find.text('Password is required.'), findsNothing);
      expect(find.text('Connecting to Google…'), findsOneWidget);
      expect(tester.widget<OutlinedButton>(google).onPressed, isNull);
      expect(
        find.descendant(
          of: google,
          matching: find.byType(CircularProgressIndicator),
        ),
        findsOneWidget,
      );
      expect(
        find.descendant(
          of: find.byKey(const ValueKey('login-submit')),
          matching: find.byType(CircularProgressIndicator),
        ),
        findsNothing,
      );
      pending.complete(null);
      await tester.pumpAndSettle();
      expect(
        find.byKey(const ValueKey('google-login-feedback')),
        findsOneWidget,
      );
      expect(tester.widget<OutlinedButton>(google).onPressed, isNotNull);
      expect(tester.takeException(), isNull);
    },
    variant: TargetPlatformVariant.only(TargetPlatform.android),
  );

  testWidgets(
    'Google tap dismisses keyboard and passes optional linking password',
    (tester) async {
      await mount(tester);
      final password = find.byKey(const ValueKey('login-password'));
      await tester.enterText(password, 'existing-app-password');
      await tester.showKeyboard(password);
      final google = find.byKey(const ValueKey('google-login'));
      await tester.ensureVisible(google);
      await tester.tap(google);
      await tester.pumpAndSettle();
      expect(repository.calls, 1);
      expect(repository.password, 'existing-app-password');
      expect(tester.testTextInput.isVisible, false);
      expect(tester.takeException(), isNull);
    },
    variant: TargetPlatformVariant.only(TargetPlatform.android),
  );

  testWidgets(
    'native/provider failure remains visible and Google button can be retried',
    (tester) async {
      repository.onGoogle = () async => throw const AppFailure(
        FailureKind.unauthorized,
        'Google sign-in configuration does not match this app build.',
      );
      await mount(tester);
      final google = find.byKey(const ValueKey('google-login'));
      await tester.ensureVisible(google);
      await tester.tap(google);
      await tester.pumpAndSettle();
      expect(find.byKey(const ValueKey('login-error')), findsOneWidget);
      expect(find.byKey(const ValueKey('google-login-feedback')), findsNothing);
      expect(tester.widget<OutlinedButton>(google).onPressed, isNotNull);
      await tester.tap(google);
      await tester.pumpAndSettle();
      expect(repository.calls, 2);
      expect(tester.takeException(), isNull);
    },
    variant: TargetPlatformVariant.only(TargetPlatform.android),
  );
}
