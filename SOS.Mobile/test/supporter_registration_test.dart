import 'dart:async';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:provider/provider.dart';
import 'package:community_emergency_sos/models/supporter_registration.dart';
import 'package:community_emergency_sos/providers/supporter_registration_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/data/repositories/supporter_registration_repository.dart';
import 'package:community_emergency_sos/presentation/screens/profile/supporter_registration_screen.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/models/credibility_model.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "duplicate submission is blocked and account changes discard old results": "[UT424-01] SupporterRegistrationEligibilityAndSubmission_DuplicateSubmissionIsBlockedAndAccountChangesDiscardOldResults_DuplicateSubmissionIsBlockedAndAccountChangesDiscardOldResults"
};


class _Realtime extends SignalRService {
  RealtimeHandler? changed;
  void Function()? reconnected;
  @override
  RealtimeSubscription onSupporterRegistrationChanged(RealtimeHandler handler) {
    changed = handler;
    return () => changed = null;
  }

  @override
  RealtimeSubscription onDomainReconnected(void Function() handler) {
    reconnected = handler;
    return () => reconnected = null;
  }
}

class _SessionRepository extends Mock implements SessionRepository {}

class _Session extends SessionProvider {
  _Session() : super(_SessionRepository()) {
    state = SessionState.authenticated;
  }
  int version = 0;
  @override
  int get sessionVersion => version;
  void change() {
    version++;
    notifyListeners();
  }
}

class _Repo implements SupporterRegistrationRepository {
  int reads = 0;
  bool verified = false;
  int submissions = 0;
  Completer<void>? uploading;
  @override
  Future<SupporterRegistrationState> state() async {
    reads++;
    return SupporterRegistrationState(
      verified: verified,
      canApply: verified && submissions == 0,
      role: 'Customer',
      status: submissions > 0 ? 'pending' : null,
    );
  }

  @override
  Future<void> create(String reason) async {
    submissions++;
    await uploading?.future;
  }
}

class _CredibilityRepo implements CredibilityRepository {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) async => const CredibilityAccessStatusModel(
    score: 80,
    level: 'Good',
    requiredScoreForFullAccess: 90,
    features: [
      CredibilityFeatureAccessModel(
        featureCode: 'SUPPORTER_REGISTER',
        accessMode: 'Allow',
        isAllowed: true,
        requiredScore: 0,
        message: 'This feature is available.',
      ),
    ],
  );

  @override
  Future<CredibilityCheckInModel> checkIn() => throw UnimplementedError();
  @override
  Future<CredibilityRestoreRequestModel> createRestoreRequest({
    required String credibilityHistoryId,
    required String requestContent,
  }) => throw UnimplementedError();
  @override
  Future<CredibilityCheckInModel> getCheckInStatus() =>
      throw UnimplementedError();
  @override
  Future<CredibilityModel> getCurrentCredibility({String? targetUserId}) =>
      throw UnimplementedError();
  @override
  Future<CredibilityHistoryPageModel> getCredibilityHistory({
    String? targetUserId,
    int pageNumber = 1,
    int pageSize = 10,
    String? searchReason,
  }) => throw UnimplementedError();
}

class _RestrictedCredibilityRepo extends _CredibilityRepo {
  @override
  Future<CredibilityAccessStatusModel> getAccessStatus({
    String? targetUserId,
  }) async => const CredibilityAccessStatusModel(
    score: 49,
    level: 'Restricted',
    requiredScoreForFullAccess: 90,
    features: [
      CredibilityFeatureAccessModel(
        featureCode: 'SUPPORTER_REGISTER',
        accessMode: 'Deny',
        isAllowed: false,
        requiredScore: 50,
        message:
            'Registering as a Supporter requires a credibility score of at least 50.',
      ),
    ],
  );
}

class _BlockedReinstatementRepo extends _Repo {
  @override
  Future<SupporterRegistrationState> state() async {
    reads++;
    return SupporterRegistrationState(
      verified: false,
      canApply: false,
      role: 'Customer',
      applicationType: 'reinstatement',
      cooldownUntil: DateTime.now().toUtc().add(const Duration(days: 30)),
      eligibilityMessage: 'Supporter reinstatement is still in cooldown.',
    );
  }
}

void main() {
  testWidgets(
    reportCaseTitle('registration changes and reconnect refresh state and dispose removes subscriptions', reportTitles),
    (tester) async {
      final session = _Session(), repo = _Repo(), realtime = _Realtime();
      final provider = SupporterRegistrationProvider(
        repo,
        session,
        realtime: realtime,
      );
      await provider.load();
      realtime.changed?.call(null);
      realtime.changed?.call(null);
      await tester.pump(const Duration(milliseconds: 300));
      expect(repo.reads, 2);
      realtime.reconnected?.call();
      await tester.pump(const Duration(milliseconds: 300));
      expect(repo.reads, 3);
      provider.dispose();
      expect(realtime.changed, isNull);
      expect(realtime.reconnected, isNull);
    },
  );
  testWidgets(reportCaseTitle('unverified account sees eKYC action and no submit button', reportTitles), (
    tester,
  ) async {
    final session = _Session(), repo = _Repo();
    final p = SupporterRegistrationProvider(repo, session);
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: p),
          ChangeNotifierProvider(
            create: (_) => CredibilityProvider(_CredibilityRepo()),
          ),
        ],
        child: const MaterialApp(home: SupporterRegistrationScreen()),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Verify identity'), findsOneWidget);
    expect(find.text('Submit application'), findsNothing);
    await p.load(reason: 'test');
    expect(repo.submissions, 0);
    await tester.pumpWidget(const SizedBox.shrink());
    p.dispose();
    session.dispose();
  });
  testWidgets(
    reportCaseTitle('restricted account cannot open eKYC from Supporter registration', reportTitles),
    (tester) async {
      final session = _Session(), repo = _Repo();
      final registration = SupporterRegistrationProvider(repo, session);
      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider.value(value: registration),
            ChangeNotifierProvider(
              create: (_) => CredibilityProvider(_RestrictedCredibilityRepo()),
            ),
          ],
          child: const MaterialApp(home: SupporterRegistrationScreen()),
        ),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.text('Verify identity'));
      await tester.pumpAndSettle();

      expect(find.text('Feature unavailable'), findsOneWidget);
      expect(
        find.textContaining('requires at least 50 credibility points'),
        findsOneWidget,
      );

      await tester.pumpWidget(const SizedBox.shrink());
      registration.dispose();
      session.dispose();
    },
  );
  testWidgets(
    reportCaseTitle('demoted account in cooldown is blocked before identity verification', reportTitles),
    (tester) async {
      final session = _Session(), repo = _BlockedReinstatementRepo();
      final registration = SupporterRegistrationProvider(repo, session);
      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider.value(value: registration),
            ChangeNotifierProvider(
              create: (_) => CredibilityProvider(_CredibilityRepo()),
            ),
          ],
          child: const MaterialApp(home: SupporterRegistrationScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Supporter reinstatement is locked'), findsOneWidget);
      expect(find.text('Verify identity'), findsNothing);
      expect(
        find.textContaining('You can request reinstatement after'),
        findsOneWidget,
      );

      await tester.pumpWidget(const SizedBox.shrink());
      registration.dispose();
      session.dispose();
    },
  );
  test(
    reportCaseTitle('duplicate submission is blocked and account changes discard old results', reportTitles),
    () async {
      final session = _Session(), repo = _Repo()..verified = true;
      final p = SupporterRegistrationProvider(repo, session);
      await p.load();
      repo.uploading = Completer<void>();
      final request = p.load(reason: 'Help');
      await Future<void>.delayed(Duration.zero);
      await p.load(reason: 'Help');
      expect(repo.submissions, 1);
      session.change();
      repo.uploading!.complete();
      await request;
      expect(p.state, isNull);
      p.dispose();
      session.dispose();
    },
  );
}
