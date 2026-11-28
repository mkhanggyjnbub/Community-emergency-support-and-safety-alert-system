import 'dart:async';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/data/repositories/cached_safety_circle_repository.dart';
import 'package:community_emergency_sos/data/repositories/safety_circle_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/providers/safety_circle_provider.dart';
import 'package:community_emergency_sos/services/live_location_sharing_service.dart';
import 'package:community_emergency_sos/services/location_service.dart';

const own = OwnSafetyCircle(
  id: 'circle',
  name: 'Saved circle',
  owner: CirclePerson(id: 'A', name: 'Owner'),
  connectionCode: 'code',
  members: [CirclePerson(id: 'member', name: 'Member', memberId: 'membership')],
);
const joined = SafetyCircleMembership(
  id: 'other',
  name: 'Other circle',
  ownerName: 'Other owner',
  status: 'accepted',
  consent: true,
  members: [],
);

void main() {
  late Circles repository;
  late LiveLocationSharingService sharing;
  late SafetyCircleProvider provider;
  setUp(() {
    repository = Circles();
    sharing = LiveLocationSharingService(repository, LocationService());
    provider = SafetyCircleProvider(repository, sharing);
  });
  tearDown(() {
    provider.dispose();
    sharing.dispose();
  });

  test(
    'SQLite snapshot appears before API and concurrent tabs reuse refresh',
    () async {
      repository.snapshot = SafetyCircleSnapshot(own, [joined], DateTime.now());
      final pending = provider.load();
      await Future<void>.delayed(Duration.zero);
      expect(provider.ownCircle?.name, 'Saved circle');
      expect(provider.memberships, [joined]);
      expect(provider.loading, true);
      expect(provider.verified, false);
      final second = provider.load();
      expect(repository.reads, 1);
      repository.overview.complete(own);
      repository.members.complete([joined]);
      await Future.wait([pending, second]);
      await provider.load();
      expect(repository.reads, 1);
      expect(provider.verified, true);
      expect(repository.writes, 1);
    },
  );

  test(
    'realtime refresh follows an in-flight snapshot with a fresh read',
    () async {
      final initial = provider.load();
      await Future<void>.delayed(Duration.zero);
      final firstOverview = repository.overview;
      final firstMembers = repository.members;
      repository.overview = Completer<OwnSafetyCircle>();
      repository.members = Completer<List<SafetyCircleMembership>>();

      final realtimeRefresh = provider.refreshFromRealtime();
      firstOverview.complete(own);
      firstMembers.complete(const []);
      await initial;
      await Future<void>.delayed(Duration.zero);

      expect(repository.reads, 2);
      repository.overview.complete(
        const OwnSafetyCircle(
          id: 'circle',
          name: 'Realtime circle',
          owner: CirclePerson(id: 'A', name: 'Owner'),
          connectionCode: 'code',
          members: [],
        ),
      );
      repository.members.complete([joined]);
      await realtimeRefresh;

      expect(provider.ownCircle?.name, 'Realtime circle');
      expect(provider.memberships, [joined]);
    },
  );

  test(
    'offline/API failure keeps valid cache without replacing it with empty',
    () async {
      repository.snapshot = SafetyCircleSnapshot(own, [joined], DateTime.now());
      final pending = provider.load();
      await Future<void>.delayed(Duration.zero);
      repository.overview.completeError(Exception('offline'));
      repository.members.completeError(Exception('offline'));
      await pending;
      expect(provider.ownCircle, own);
      expect(provider.memberships, [joined]);
      expect(repository.writes, 0);
      expect(provider.error, isNotNull);
      expect(provider.loading, false);
    },
  );

  test(
    'no cache still exposes loading state and does not start location',
    () async {
      final pending = provider.load();
      await Future<void>.delayed(Duration.zero);
      expect(provider.loading, true);
      expect(provider.ownCircle, null);
      expect(sharing.status.active, false);
      repository.overview.complete(own);
      repository.members.complete([]);
      await pending;
      expect(provider.error, null);
    },
  );

  test(
    'late response after logout cannot update state or persist snapshot',
    () async {
      final pending = provider.load();
      await Future<void>.delayed(Duration.zero);
      provider.clearSession();
      repository.overview.complete(own);
      repository.members.complete([joined]);
      await pending;
      expect(provider.ownCircle, null);
      expect(provider.memberships, isEmpty);
      expect(repository.writes, 0);
    },
  );

  test(
    'mutation snapshot wins over refresh that completes out of order',
    () async {
      final old = provider.load();
      await Future<void>.delayed(Duration.zero);
      final oldOverview = repository.overview;
      final oldMembers = repository.members;
      repository.overview = Completer<OwnSafetyCircle>();
      repository.members = Completer<List<SafetyCircleMembership>>();
      final mutation = provider.deleteMember('membership');
      await Future<void>.delayed(Duration.zero);
      repository.overview.complete(
        const OwnSafetyCircle(
          id: 'circle',
          name: 'Updated',
          owner: CirclePerson(id: 'A', name: 'Owner'),
          connectionCode: 'code',
          members: [],
        ),
      );
      repository.members.complete([]);
      await mutation;
      oldOverview.complete(own);
      oldMembers.complete([joined]);
      await old;
      expect(provider.ownCircle?.name, 'Updated');
      expect(provider.ownCircle?.members, isEmpty);
      expect(repository.snapshot?.own.name, 'Updated');
      expect(repository.invalidations, 1);
    },
  );

  test(
    'confirmed consent refreshes cache and revoked access drops private metadata',
    () async {
      provider.memberships = [joined];
      repository.overview.complete(own);
      repository.members.complete([joined.withConsent(false)]);
      await provider.changeConsent('other', false);
      expect(provider.memberships.single.consent, false);
      expect(repository.snapshot?.memberships.single.consent, false);
      repository.overview = Completer<OwnSafetyCircle>();
      repository.members = Completer<List<SafetyCircleMembership>>();
      final pending = provider.load(force: true);
      await Future<void>.delayed(Duration.zero);
      repository.overview.completeError(
        const AppFailure(FailureKind.unauthorized, 'revoked'),
      );
      repository.members.completeError(
        const AppFailure(FailureKind.unauthorized, 'revoked'),
      );
      await pending;
      expect(provider.memberships, isEmpty);
      expect(repository.snapshot, null);
      expect(provider.verified, false);
    },
  );

  test('failed join request preserves verified overview state', () async {
    repository.overview.complete(own);
    repository.members.complete([joined]);
    await provider.load();
    repository.joinFailure = const AppFailure(
      FailureKind.conflict,
      'You have already joined this Safety Circle.',
      statusCode: 409,
    );

    await expectLater(
      provider.requestToJoin('OWNER'),
      throwsA(isA<AppFailure>()),
    );

    expect(provider.verified, true);
    expect(provider.error, isNull);
    expect(provider.ownCircle, own);
    expect(provider.memberships, [joined]);
    expect(provider.busy, false);
    expect(repository.invalidations, 0);
  });

  test('dispose suppresses late reads and notifications', () async {
    var notifications = 0;
    provider.addListener(() => notifications++);
    final pending = provider.load();
    await Future<void>.delayed(Duration.zero);
    final before = notifications;
    provider.dispose();
    repository.overview.complete(own);
    repository.members.complete([]);
    await pending;
    expect(notifications, before);
    expect(repository.writes, 0);
    // tearDown owns a fresh provider; the disposed one is intentionally retained by pending.
    provider = SafetyCircleProvider(repository, sharing);
  });
}

class Circles implements SafetyCircleRepository, SafetyCircleDisplayCache {
  Completer<OwnSafetyCircle> overview = Completer();
  Completer<List<SafetyCircleMembership>> members = Completer();
  SafetyCircleSnapshot? snapshot;
  Object? joinFailure;
  int reads = 0, writes = 0, invalidations = 0;
  @override
  Future<OwnSafetyCircle> getOwnCircle() {
    reads++;
    return overview.future;
  }

  @override
  Future<List<SafetyCircleMembership>> getMemberships() => members.future;
  @override
  Future<SafetyCircleSnapshot?> readDisplayCache() async => snapshot;
  @override
  bool isFresh(DateTime? fetchedAt) => fetchedAt != null;
  @override
  Future<void> saveDisplayCache(
    SafetyCircleSnapshot value,
    bool Function() current,
  ) async {
    if (current()) {
      snapshot = value;
      writes++;
    }
  }

  @override
  Future<void> invalidateDisplayCache() async {
    snapshot = null;
    invalidations++;
  }

  @override
  Future<void> deleteMember(String memberId) async {}
  @override
  Future<void> requestToJoin(String code) async {
    final failure = joinFailure;
    if (failure != null) throw failure;
  }

  @override
  Future<bool> updateConsent(String id, bool value) async => value;
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}
