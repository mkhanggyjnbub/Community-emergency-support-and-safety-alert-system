import 'package:community_emergency_sos/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/presentation/screens/auth/forgot_password_screen.dart';
import 'package:community_emergency_sos/providers/auth_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets(
    'password recovery binds reset to the verified address and code',
    (tester) async {
      final repository = _RecoveryRepository();
      final session = SessionProvider(_UnusedSessionRepository());
      final auth = AuthProvider(
        repository: repository,
        sessionProvider: session,
      );
      addTearDown(session.dispose);
      addTearDown(auth.dispose);
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          value: auth,
          child: MaterialApp(
            home: Scaffold(
              body: Builder(
                builder: (context) => TextButton(
                  child: const Text('Start recovery'),
                  onPressed: () => Navigator.of(context).push<void>(
                    MaterialPageRoute(
                      builder: (_) => const ForgotPasswordScreen(),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      );
      await tester.tap(find.text('Start recovery'));
      await tester.pumpAndSettle();

      await tester.enterText(find.byType(TextField), '   owner@example.test ');
      await tester.tap(find.text('SEND OTP'));
      await tester.pumpAndSettle();
      expect(repository.emails, ['owner@example.test']);
      final resend = find.widgetWithText(TextButton, 'Resend OTP in 60s');
      expect(tester.widget<TextButton>(resend).onPressed, isNull);

      await tester.enterText(find.byType(TextField), '12345');
      await tester.tap(find.text('VERIFY OTP'));
      await tester.pumpAndSettle();
      expect(repository.otpChecks, isEmpty);

      await tester.enterText(find.byType(TextField), '012345');
      await tester.tap(find.text('VERIFY OTP'));
      await tester.pumpAndSettle();
      expect(repository.otpChecks, [('owner@example.test', '012345')]);

      final fields = find.byType(TextField);
      await tester.enterText(fields.first, 'Example@42');
      await tester.enterText(fields.last, 'example@42');
      await tester.ensureVisible(find.text('RESET PASSWORD'));
      await tester.tap(find.text('RESET PASSWORD'));
      await tester.pumpAndSettle();
      expect(repository.resets, isEmpty);

      await tester.enterText(fields.last, 'Example@42');
      await tester.ensureVisible(find.text('RESET PASSWORD'));
      await tester.tap(find.text('RESET PASSWORD'));
      await tester.pumpAndSettle();
      expect(repository.resets, [
        (
          'owner@example.test',
          'account-bound-reset',
          'Example@42',
          'Example@42',
        ),
      ]);
      expect(find.text('Start recovery'), findsOneWidget);
    },
  );
}

class _RecoveryRepository extends Fake implements AuthRepository {
  final emails = <String>[];
  final otpChecks = <(String, String)>[];
  final resets = <(String, String, String, String)>[];

  @override
  Future<void> requestPasswordReset(String email) async {
    emails.add(email);
  }

  @override
  Future<String> verifyForgotPasswordOtp(String email, String otp) async {
    otpChecks.add((email, otp));
    return 'account-bound-reset';
  }

  @override
  Future<void> resetPassword(
    String email,
    String resetToken,
    String newPassword,
    String confirmPassword,
  ) async {
    resets.add((email, resetToken, newPassword, confirmPassword));
  }
}

class _UnusedSessionRepository extends Fake implements SessionRepository {}
