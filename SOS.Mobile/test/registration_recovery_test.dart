import 'dart:convert';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:mocktail/mocktail.dart';
import 'package:provider/provider.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:community_emergency_sos/data/local/pending_registration_store.dart';
import 'package:community_emergency_sos/data/remote/api_client.dart';
import 'package:community_emergency_sos/data/remote/auth_api.dart';
import 'package:community_emergency_sos/data/repositories/remote_auth_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/pending_registration.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/providers/auth_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/presentation/screens/auth/pending_registration_card.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "registration survives a new repository and stores only recovery metadata": "[UT407-02] RegistrationChallengeRecovery_RegistrationSurvivesANewRepositoryAndStoresOnlyRecoveryMetadata_RegistrationSurvivesANewRepositoryAndStoresOnlyRecoveryMetadata",
  "resend after restart renews expiry and failed OTP keeps recovery data": "[UT407-03] RegistrationChallengeRecovery_RecoveryData_KeepsRecoveryData",
  "wrong email cannot use another challenge and cancel clears it": "[UT407-04] RegistrationChallengeRecovery_WrongEmailCannotUseAnotherChallengeAndCancelClearsIt_WrongEmailCannotUseAnotherChallengeAndCancelClearsIt",
  "invalid or old metadata is removed without granting a session": "[UT407-01] RegistrationChallengeRecovery_InvalidOrOldMetadataIsRemovedWithoutGrantingASession_InvalidOrOldMetadataIsRemovedWithoutGrantingASession"
};


class _Sessions extends Mock implements SessionRepository {}

RemoteAuthRepository repository(
  List<Map<String, dynamic>> requests, {
  bool rejectVerification = false,
}) => RemoteAuthRepository(
  AuthApi(
    ApiClient(
      client: MockClient((request) async {
        final data = Map<String, dynamic>.from(jsonDecode(request.body) as Map);
        requests.add(data);
        if (rejectVerification && request.url.path.endsWith('/verify-email')) {
          return http.Response(
            jsonEncode({'success': false, 'message': 'Invalid OTP'}),
            400,
          );
        }
        return http.Response(
          jsonEncode({
            'success': true,
            'data': {
              'challengeId':
                  request.url.path.endsWith('/resend-registration-otp')
                  ? 'renewed-challenge'
                  : 'challenge-id',
            },
          }),
          200,
        );
      }),
    ),
  ),
);
void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUp(() => FlutterSecureStorage.setMockInitialValues({}));
  test(
    reportCaseTitle('registration survives a new repository and stores only recovery metadata', reportTitles),
    () async {
      final requests = <Map<String, dynamic>>[];
      final first = repository(requests);
      await first.register(
        'Name',
        '0900000000',
        'USER@example.test',
        'PrivatePassword1!',
      );
      final stored = await const FlutterSecureStorage().read(
        key: SecurePendingRegistrationStore.key,
      );
      final json = jsonDecode(stored!) as Map;
      expect(json.keys.toSet(), {'email', 'challengeId', 'expiresAt'});
      expect(stored, isNot(contains('PrivatePassword')));
      final second = repository(requests);
      expect(
        (await second.readPendingRegistration())!.email,
        'user@example.test',
      );
      await second.verifyOtp('user@example.test', '123456');
      expect(requests.last['challengeId'], 'challenge-id');
      expect(await const SecurePendingRegistrationStore().read(), isNull);
    },
  );
  test(
    reportCaseTitle('resend after restart renews expiry and failed OTP keeps recovery data', reportTitles),
    () async {
      final requests = <Map<String, dynamic>>[];
      final expired = PendingRegistration(
        email: 'user@example.test',
        challengeId: 'expired-code',
        expiresAt: DateTime.now().toUtc().subtract(const Duration(minutes: 2)),
      );
      await const SecurePendingRegistrationStore().write(expired);
      final restored = repository(requests, rejectVerification: true);
      expect((await restored.readPendingRegistration())!.codeExpired, isTrue);
      await restored.resendRegistrationOtp('user@example.test');
      expect(requests.last['challengeId'], 'expired-code');
      expect(
        (await const SecurePendingRegistrationStore().read())!.challengeId,
        'renewed-challenge',
      );
      expect((await restored.readPendingRegistration())!.codeExpired, isFalse);
      await expectLater(
        restored.verifyOtp('user@example.test', '000000'),
        throwsA(isA<AppFailure>()),
      );
      expect(await const SecurePendingRegistrationStore().read(), isNotNull);
    },
  );
  test(
    reportCaseTitle('wrong email cannot use another challenge and cancel clears it', reportTitles),
    () async {
      final requests = <Map<String, dynamic>>[];
      final repo = repository(requests);
      await repo.register(
        'Name',
        '0900000000',
        'first@example.test',
        'Password1!',
      );
      final count = requests.length;
      await expectLater(
        repo.verifyOtp('other@example.test', '123456'),
        throwsA(isA<AppFailure>()),
      );
      expect(requests.length, count);
      await repo.register(
        'Name',
        '0900000000',
        'second@example.test',
        'Password1!',
      );
      expect(
        (await repo.readPendingRegistration())!.email,
        'second@example.test',
      );
      await repo.discardPendingRegistration();
      expect(await repository(requests).readPendingRegistration(), isNull);
    },
  );
  test(
    reportCaseTitle('invalid or old metadata is removed without granting a session', reportTitles),
    () async {
      await const FlutterSecureStorage().write(
        key: SecurePendingRegistrationStore.key,
        value: 'broken-json',
      );
      expect(await repository([]).readPendingRegistration(), isNull);
      await const SecurePendingRegistrationStore().write(
        PendingRegistration(
          email: 'old@example.test',
          challengeId: 'old',
          expiresAt: DateTime.now().toUtc().subtract(const Duration(days: 2)),
        ),
      );
      expect(await repository([]).readPendingRegistration(), isNull);
      expect(await const SecurePendingRegistrationStore().read(), isNull);
    },
  );
  testWidgets(
    reportCaseTitle('Login recovery opens expired OTP with resend and supports cancellation', reportTitles),
    (tester) async {
      await const SecurePendingRegistrationStore().write(
        PendingRegistration(
          email: 'resume@example.test',
          challengeId: 'resume',
          expiresAt: DateTime.now().toUtc().subtract(
            const Duration(minutes: 1),
          ),
        ),
      );
      final session = SessionProvider(_Sessions());
      final auth = AuthProvider(
        repository: repository([]),
        sessionProvider: session,
      );
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          value: auth,
          child: const MaterialApp(
            home: Scaffold(
              body: SingleChildScrollView(child: PendingRegistrationCard()),
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('Continue email verification'), findsOneWidget);
      await tester.tap(find.text('Continue email verification'));
      await tester.pumpAndSettle();
      expect(
        find.text('Your code has expired. Request a new OTP to continue.'),
        findsOneWidget,
      );
      final verify = find.byType(ElevatedButton);
      expect(tester.widget<ElevatedButton>(verify).onPressed, isNull);
      await tester.ensureVisible(find.text('Cancel verification'));
      await tester.tap(find.text('Cancel verification'));
      await tester.pumpAndSettle();
      expect(find.text('Continue email verification'), findsNothing);
      expect(await const SecurePendingRegistrationStore().read(), isNull);
      await tester.pumpWidget(const SizedBox.shrink());
      auth.dispose();
      session.dispose();
    },
  );
}
