import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';
import 'package:community_emergency_sos/presentation/screens/rescue/dispatcher_requests_panel.dart';
import 'dart:async';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:community_emergency_sos/models/sos_user_profile.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:community_emergency_sos/providers/support_assignment_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/data/repositories/support_assignment_repository.dart';
import 'package:community_emergency_sos/models/support_assignment.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "pending responses are guarded against duplicates and old account results": "[UT502-02] ListAndRespondToSupportRequests_PendingResponsesAreGuardedAgainstDuplicatesAndOldAccountResults_PendingResponsesAreGuardedAgainstDuplicatesAndOldAccountResults",
  "offline blocks writes and account switch discards in-flight list": "[UT502-01] ListAndRespondToSupportRequests_WritesAndAccountSwitchDiscardsInFlightList_BlocksWritesAndAccountSwitchDiscardsInFlightList"
};


class _Profile extends Mock implements ProfileProvider {}

class _SessionRepo extends Mock implements SessionRepository {}

class _Session extends SessionProvider {
  _Session() : super(_SessionRepo()) {
    state = SessionState.authenticated;
    currentUser = const UserModel(
      id: 'owner',
      fullName: 'Supporter',
      email: 'test@example.test',
      userType: 'Supporter',
    );
  }
  int version = 0;
  @override
  int get sessionVersion => version;
  void change() {
    version++;
    notifyListeners();
  }
}

class _Repo implements SupportAssignmentRepository {
  int responses = 0;
  Completer<List<SupportAssignment>>? pendingResult;
  Completer<void>? responseResult;
  @override
  Future<List<SupportAssignment>> pending() async => pendingResult == null
      ? [
          SupportAssignment(
            id: 'assignment',
            sosId: 'sos',
            requesterName: 'Requester',
            status: 'pending',
            assignedAt: DateTime.utc(2026),
          ),
        ]
      : await pendingResult!.future;
  @override
  Future<void> respond(String id, bool accept) async {
    responses++;
    await responseResult?.future;
  }
}

void main() {
  testWidgets(reportCaseTitle('requester name opens the matching SOS mini profile', reportTitles), (
    tester,
  ) async {
    final session = _Session(), repo = _Repo();
    final assignments = SupportAssignmentProvider(repo, session);
    final profile = _Profile();
    when(() => profile.getSosUser('sos', null)).thenAnswer(
      (_) async => const SosUserProfile(
        fullName: 'Victim from database',
        role: 'User',
        status: 'Active',
        isVerified: true,
      ),
    );
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider<SupportAssignmentProvider>.value(
            value: assignments,
          ),
          ChangeNotifierProvider<ProfileProvider>.value(value: profile),
        ],
        child: const MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(child: DispatcherRequestsPanel()),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    await tester.tap(find.text('Requester'));
    await tester.pumpAndSettle();
    expect(find.byType(Dialog), findsOneWidget);
    expect(find.text('Victim from database'), findsOneWidget);
    verify(() => profile.getSosUser('sos', null)).called(1);
    expect(repo.responses, 0);
    await tester.pumpWidget(const SizedBox.shrink());
    assignments.dispose();
    session.dispose();
  });

  testWidgets(
    reportCaseTitle('Dispatcher request offers Accept and Decline with confirmation', reportTitles),
    (tester) async {
      final session = _Session(), repo = _Repo();
      final p = SupportAssignmentProvider(repo, session);
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          value: p,
          child: const MaterialApp(
            home: Scaffold(
              body: SingleChildScrollView(child: DispatcherRequestsPanel()),
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('Requester'), findsOneWidget);
      expect(find.text('Accept'), findsOneWidget);
      await tester.tap(find.text('Decline'));
      await tester.pumpAndSettle();
      expect(find.text('Decline support request?'), findsOneWidget);
      expect(repo.responses, 0);
      await tester.tap(find.text('Decline').last);
      await tester.pumpAndSettle();
      expect(repo.responses, 1);
      expect(find.text('Support request declined.'), findsOneWidget);
      await tester.pumpWidget(const SizedBox.shrink());
      p.dispose();
      session.dispose();
    },
  );
  test(
    reportCaseTitle('pending responses are guarded against duplicates and old account results', reportTitles),
    () async {
      final session = _Session(), repo = _Repo();
      final p = SupportAssignmentProvider(repo, session);
      await p.load();
      expect(p.requests.length, 1);
      repo.responseResult = Completer<void>();
      final first = p.respond('assignment', true);
      expect(await p.respond('assignment', true), isFalse);
      expect(repo.responses, 1);
      session.change();
      repo.responseResult!.complete();
      expect(await first, isFalse);
      expect(p.requests, isEmpty);
      p.dispose();
      session.dispose();
    },
  );
  test(
    reportCaseTitle('offline blocks writes and account switch discards in-flight list', reportTitles),
    () async {
      final session = _Session(), repo = _Repo();
      final p = SupportAssignmentProvider(repo, session);
      session.state = SessionState.authenticatedOffline;
      expect(await p.respond('assignment', true), isFalse);
      expect(repo.responses, 0);
      session.state = SessionState.authenticated;
      repo.pendingResult = Completer<List<SupportAssignment>>();
      final load = p.load();
      session.change();
      repo.pendingResult!.complete([
        SupportAssignment(
          id: 'old',
          sosId: 'sos',
          requesterName: 'old',
          status: 'pending',
          assignedAt: DateTime.utc(2026),
        ),
      ]);
      await load;
      expect(p.requests, isEmpty);
      expect(p.loading, isFalse);
      p.dispose();
      session.dispose();
    },
  );
}
