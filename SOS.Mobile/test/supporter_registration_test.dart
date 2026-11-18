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

void main() {
  testWidgets(
    'registration changes and reconnect refresh state and dispose removes subscriptions',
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
  testWidgets('unverified account sees eKYC action and no submit button', (
    tester,
  ) async {
    final session = _Session(), repo = _Repo();
    final p = SupporterRegistrationProvider(repo, session);
    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: p,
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
  test(
    'duplicate submission is blocked and account changes discard old results',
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
