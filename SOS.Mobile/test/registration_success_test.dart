import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:provider/provider.dart';
import 'package:community_emergency_sos/data/repositories/auth_repository.dart';
import 'package:community_emergency_sos/providers/auth_provider.dart';
import 'package:community_emergency_sos/presentation/screens/auth/verify_otp_screen.dart';

class _Auth extends Mock implements AuthProvider {}

class _AuthRepository extends Mock implements AuthRepository {}

void main() {
  testWidgets('successful OTP waits for OK before returning to login', (
    tester,
  ) async {
    final auth = _Auth();
    when(() => auth.repository).thenReturn(_AuthRepository());
    when(() => auth.isLoading).thenReturn(false);
    when(() => auth.restorePendingRegistration()).thenAnswer((_) async {});
    when(
      () => auth.verifyOtp('user@example.test', '123456'),
    ).thenAnswer((_) async => true);
    await tester.pumpWidget(
      ChangeNotifierProvider<AuthProvider>.value(
        value: auth,
        child: MaterialApp(
          home: const VerifyOtpScreen(email: 'user@example.test'),
          routes: {
            '/login': (_) => const Scaffold(body: Text('Login destination')),
          },
        ),
      ),
    );
    await tester.pump();
    await tester.enterText(find.byType(TextField), '123456');
    await tester.ensureVisible(find.byType(ElevatedButton));
    await tester.tap(find.byType(ElevatedButton));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Registration successful'), findsOneWidget);
    await tester.binding.handlePopRoute();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Registration successful'), findsOneWidget);
    expect(find.text('Login destination'), findsNothing);
    await tester.tapAt(const Offset(5, 5));
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Registration successful'), findsOneWidget);
    await tester.tap(find.text('OK'));
    await tester.pumpAndSettle();
    expect(find.text('Login destination'), findsOneWidget);
    expect(find.byType(VerifyOtpScreen), findsNothing);
    verify(() => auth.verifyOtp('user@example.test', '123456')).called(1);
  });

  testWidgets('invalid OTP stays on verification without a success popup', (
    tester,
  ) async {
    final auth = _Auth();
    when(() => auth.repository).thenReturn(_AuthRepository());
    when(() => auth.isLoading).thenReturn(false);
    when(() => auth.restorePendingRegistration()).thenAnswer((_) async {});
    when(() => auth.error).thenReturn('OTP expired or invalid email.');
    when(
      () => auth.verifyOtp('user@example.test', '123456'),
    ).thenAnswer((_) async => false);
    await tester.pumpWidget(
      ChangeNotifierProvider<AuthProvider>.value(
        value: auth,
        child: const MaterialApp(
          home: VerifyOtpScreen(email: 'user@example.test'),
        ),
      ),
    );
    await tester.pump();
    await tester.enterText(find.byType(TextField), '123456');
    await tester.ensureVisible(find.byType(ElevatedButton));
    await tester.tap(find.byType(ElevatedButton));
    await tester.pump();
    expect(find.byType(AlertDialog), findsNothing);
    expect(find.byType(VerifyOtpScreen), findsOneWidget);
    expect(find.text('OTP expired or invalid email.'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
  });
}
