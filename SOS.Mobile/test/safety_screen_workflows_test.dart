import 'dart:convert';

import 'package:community_emergency_sos/app/routes.dart';
import 'package:community_emergency_sos/data/repositories/credibility_repository.dart';
import 'package:community_emergency_sos/data/repositories/evidence_repository.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/data/repositories/rescue_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/data/repositories/support_assignment_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/evidence_model.dart';
import 'package:community_emergency_sos/models/rescue_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/evidence/evidence_management_screen.dart';
import 'package:community_emergency_sos/presentation/screens/rescue/rescue_screen.dart';
import 'package:community_emergency_sos/providers/connectivity_provider.dart';
import 'package:community_emergency_sos/providers/credibility_provider.dart';
import 'package:community_emergency_sos/providers/evidence_provider.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:community_emergency_sos/providers/rescue_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/providers/support_assignment_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

const _owner = UserModel(
  id: 'test-owner',
  fullName: 'Fixture owner',
  email: 'owner@example.test',
);

void main() {
  testWidgets('Supporter can reopen details of an accepted rescue', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(900, 1050);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    const supporter = UserModel(
      id: 'supporter',
      fullName: 'Fixture Supporter',
      email: 'supporter@example.test',
      userType: 'Supporter',
      isAvailableForSupport: true,
    );
    final repository = _RescueFixture();
    final detail = await repository.getDetail('rescue');
    await tester.pumpWidget(
      DefaultAssetBundle(
        bundle: _HeaderAssetBundle(),
        child: _rescueApp(
          supporter,
          repository,
          requests: [
            RescueModel(
              sosRequestId: detail.sosRequestId,
              dangerLevel: detail.dangerLevel,
              sosStatus: detail.sosStatus,
              triggeredAt: detail.triggeredAt,
              distanceBand: 'Nearby',
              rescueRequestId: detail.rescueRequestId,
              supportStatus: detail.supportStatus,
            ),
          ],
        ),
      ),
    );
    await tester.pumpAndSettle();

    final button = find.byKey(const ValueKey('open-rescue-sos'));
    for (var attempt = 0; attempt < 2; attempt++) {
      await tester.ensureVisible(button);
      await tester.tap(button);
      await tester.pumpAndSettle();
      expect(find.text('SOS request detail'), findsOneWidget);
      await tester.pageBack();
      await tester.pumpAndSettle();
    }
  });

  testWidgets(
    'offline Evidence shows owner metadata but does not request the PIN',
    (tester) async {
      final repository = _EvidenceFixture();
      await tester.pumpWidget(_evidenceApp(repository, online: false));
      await tester.pumpAndSettle();

      expect(repository.cachedOwners, [_owner.id]);
      expect(repository.remoteOwners, isEmpty);
      expect(find.text('Cached incident'), findsOneWidget);
      expect(
        find.textContaining('Existing evidence remains locked'),
        findsOneWidget,
      );
      await tester.tap(find.text('Cached incident'));
      await tester.pumpAndSettle();
      expect(find.text('View details'), findsNothing);
      expect(repository.pinAttempts, isEmpty);
    },
  );

  testWidgets('Evidence keeps details locked after a rejected PIN', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(900, 1050);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    final repository = _EvidenceFixture();
    await tester.pumpWidget(_evidenceApp(repository, online: true));
    await tester.pumpAndSettle();
    expect(repository.remoteOwners, [_owner.id]);
    expect(repository.pinAttempts, isEmpty);

    await tester.tap(find.text('Cached incident'));
    await tester.pumpAndSettle();
    final verify = find.text('View details');
    expect(verify, findsOneWidget);
    for (final digit in ['1', '2', '3', '4', '5', '6']) {
      await tester.tap(find.text(digit).last);
      await tester.pump();
    }
    await tester.ensureVisible(verify);
    await tester.tap(verify);
    await tester.pumpAndSettle();
    expect(repository.pinAttempts, [(_owner.id, '123456')]);
    expect(find.text('Incorrect Evidence PIN'), findsOneWidget);
    expect(verify, findsOneWidget);
  });

  testWidgets('a Customer cannot enable Rescue Mode', (tester) async {
    await tester.pumpWidget(_rescueApp(_owner, _RescueFixture()));
    await tester.pumpAndSettle();
    expect(find.text('Ready to help'), findsOneWidget);
    expect(
      find.text(
        'An approved Supporter account is required to receive SOS requests.',
      ),
      findsOneWidget,
    );
    final toggle = tester.widget<Switch>(
      find.byKey(const ValueKey('ready-to-help-toggle')),
    );
    expect(toggle.value, isFalse);
    expect(toggle.onChanged, isNull);
  });

  testWidgets(
    'Supporter can open rescue history while Ready changes are offline',
    (tester) async {
      tester.view.physicalSize = const Size(900, 1050);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      final repository = _RescueFixture();
      const supporter = UserModel(
        id: 'supporter',
        fullName: 'Fixture Supporter',
        email: 'supporter@example.test',
        userType: 'Supporter',
      );
      await tester.pumpWidget(_rescueApp(supporter, repository));
      await tester.pumpAndSettle();
      expect(find.text('Ready status locked'), findsOneWidget);
      final toggle = tester.widget<Switch>(find.byType(Switch));
      expect(toggle.onChanged, isNull);

      await tester.tap(find.text('History').last);
      await tester.pumpAndSettle();
      expect(repository.pages, [1]);
      expect(find.text('Rescue history owner'), findsOneWidget);
      expect(find.text('Bridge blocked'), findsOneWidget);
      await tester.pumpWidget(const SizedBox.shrink());
    },
  );
}

Widget _evidenceApp(_EvidenceFixture repository, {required bool online}) {
  return MultiProvider(
    providers: [
      ChangeNotifierProvider(create: (_) => _session(_owner)),
      ChangeNotifierProvider(
        create: (_) => ConnectivityProvider()..isOnline = online,
      ),
      ChangeNotifierProvider(
        create: (context) =>
            EvidenceProvider(repository, context.read<ConnectivityProvider>()),
      ),
      ChangeNotifierProvider(
        create: (_) => NotificationProvider(_NotificationFixture()),
      ),
    ],
    child: const MaterialApp(home: EvidenceManagementScreen()),
  );
}

Widget _rescueApp(
  UserModel owner,
  _RescueFixture repository, {
  List<RescueModel> requests = const [],
}) {
  return MultiProvider(
    providers: [
      ChangeNotifierProvider(create: (_) => _session(owner)),
      ChangeNotifierProvider(
        create: (_) => ConnectivityProvider()..isOnline = false,
      ),
      ChangeNotifierProvider(
        create: (context) =>
            ProfileProvider(_ProfileFixture(), context.read<SessionProvider>()),
      ),
      ChangeNotifierProvider(
        create: (_) => CredibilityProvider(_CredibilityFixture()),
      ),
      ChangeNotifierProvider(
        create: (_) => RescueProvider(repository)..requests = requests,
      ),
      ChangeNotifierProvider(
        create: (context) => SupportAssignmentProvider(
          _AssignmentFixture(),
          context.read<SessionProvider>(),
        ),
      ),
      ChangeNotifierProvider(
        create: (_) => NotificationProvider(_NotificationFixture()),
      ),
    ],
    child: MaterialApp(home: const RescueScreen(), routes: AppRoutes.routes),
  );
}

SessionProvider _session(UserModel user) => SessionProvider(_SessionFixture())
  ..currentUser = user
  ..state = SessionState.authenticatedOffline;

class _EvidenceFixture extends Fake implements EvidenceRepository {
  final cachedOwners = <String>[];
  final remoteOwners = <String>[];
  final pinAttempts = <(String, String)>[];
  final items = [
    EvidenceModel(
      evidenceId: 'item',
      evidenceGroupId: 'group',
      versionNumber: 1,
      versionStatus: 'ACTIVE',
      sourceType: 'MANUAL',
      evidenceTitle: 'Cached incident',
      attachments: const [],
      createdAt: DateTime.utc(2026, 11, 26),
    ),
  ];

  @override
  Future<List<EvidenceModel>> getCached(String userId) async {
    cachedOwners.add(userId);
    return items;
  }

  @override
  Future<List<EvidenceModel>> getAll(String userId) async {
    remoteOwners.add(userId);
    return items;
  }

  @override
  Future<void> verifyPin(String userId, String pin) async {
    pinAttempts.add((userId, pin));
    throw const AppFailure(FailureKind.unauthorized, 'Incorrect Evidence PIN');
  }
}

class _RescueFixture extends Fake implements RescueRepository {
  final pages = <int>[];

  @override
  Future<RescueDetail> getDetail(String rescueRequestId) async {
    final time = DateTime.utc(2026, 11, 26, 2);
    return RescueDetail(
      rescueRequestId: rescueRequestId,
      sosRequestId: 'sos',
      requesterUserId: 'owner',
      requesterName: 'Rescue owner',
      message: 'Bridge blocked',
      latitude: 10.77,
      longitude: 106.69,
      locationCapturedAt: time,
      dangerLevel: 'high',
      sosStatus: 'active',
      supportStatus: 'accepted',
      triggeredAt: time,
      assignedAt: time,
    );
  }

  @override
  Future<RescueHistoryPage> getHistory({
    required int page,
    required int pageSize,
  }) async {
    pages.add(page);
    final time = DateTime.utc(2026, 11, 26, 2);
    return RescueHistoryPage(
      items: [
        RescueHistoryItem(
          rescueRequestId: 'rescue',
          sosRequestId: 'sos',
          requesterUserId: 'owner',
          requesterName: 'Rescue history owner',
          message: 'Bridge blocked',
          dangerLevel: 'high',
          sosStatus: 'resolved',
          rescueStatus: 'completed',
          latitude: 10.77,
          longitude: 106.69,
          triggeredAt: time,
          assignedAt: time.add(const Duration(minutes: 1)),
          completedAt: time.add(const Duration(minutes: 9)),
        ),
      ],
      page: page,
      pageSize: pageSize,
      totalCount: 1,
      totalPages: 1,
    );
  }
}

class _SessionFixture extends Fake implements SessionRepository {}

class _NotificationFixture extends Fake implements NotificationRepository {}

class _ProfileFixture extends Fake implements ProfileRepository {}

class _CredibilityFixture extends Fake implements CredibilityRepository {}

class _AssignmentFixture extends Fake implements SupportAssignmentRepository {}

class _HeaderAssetBundle extends CachingAssetBundle {
  @override
  Future<ByteData> load(String key) {
    if (key == 'assets/images/app_header_background.png') {
      return Future.value(
        ByteData.sublistView(
          base64Decode(
            'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aok0AAAAASUVORK5CYII=',
          ),
        ),
      );
    }
    return rootBundle.load(key);
  }
}
