import 'dart:async';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/data/repositories/cached_safety_circle_repository.dart';
import 'package:community_emergency_sos/data/repositories/safety_circle_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/providers/safety_circle_provider.dart';
import 'package:community_emergency_sos/services/live_location_sharing_service.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT026-14] ViewCircleMembers_CachedSnapshot_ShowsBeforeApi": "[UT484-01] LoadRefreshFromRealtime_CachedSnapshot_ShowsBeforeApi",
  "[UT026-15] ViewCircleMembers_RealtimeRefresh_UsesFreshRead": "[UT484-02] LoadRefreshFromRealtime_RealtimeRefresh_UsesFreshRead",
  "[UT026-16] ViewCircleMembers_OfflineFailure_PreservesCache": "[UT484-03] LoadRefreshFromRealtime_OfflineFailure_PreservesCache",
  "[UT026-17] ViewCircleMembers_NoCache_ShowsLoadingWithoutSharing": "[UT484-04] LoadRefreshFromRealtime_NoCache_ShowsLoadingWithoutSharing",
  "[UT026-18] ViewCircleMembers_LogoutBeforeResponse_DiscardsOldData": "[UT484-05] LoadRefreshFromRealtime_LogoutBeforeResponse_DiscardsOldData",
  "[UT026-19] DeleteCircleMember_ConcurrentRefresh_PreservesRemoval": "[UT483-01] DeleteMember_ConcurrentRefresh_PreservesRemoval",
  "[UT026-20] ViewCircleMembers_RevokedAccess_ClearsPrivateMetadata": "[UT484-06] LoadRefreshFromRealtime_RevokedAccess_ClearsPrivateMetadata",
  "[UT028-08] JoinCircle_Conflict_PreservesVerifiedOverview": "[UT485-01] RequestToJoin_Conflict_PreservesVerifiedOverview",
  "[UT026-21] ViewCircleMembers_DisposedProvider_IgnoresLateResponse": "[UT484-07] LoadRefreshFromRealtime_DisposedProvider_IgnoresLateResponse"
};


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

  // Mục đích: xác minh ViewCircleMembers_CachedSnapshot_ShowsBeforeApi khi SQLite có snapshot và hai tab cùng tải.
  // Arrange: SQLite có snapshot và hai tab cùng tải. Act: xem Circle. Assert: cache hiện trước API, chỉ một refresh.
  test(
    reportCaseTitle('[UT026-14] ViewCircleMembers_CachedSnapshot_ShowsBeforeApi', reportTitles),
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

  // Mục đích: xác minh ViewCircleMembers_RealtimeRefresh_UsesFreshRead khi snapshot cũ đang tải.
  // Arrange: snapshot cũ đang tải. Act: nhận realtime refresh. Assert: dữ liệu mới được áp dụng.
  test(
    reportCaseTitle('[UT026-15] ViewCircleMembers_RealtimeRefresh_UsesFreshRead', reportTitles),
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

  // Mục đích: xác minh ViewCircleMembers_OfflineFailure_PreservesCache khi có cache và API lỗi.
  // Arrange: có cache và API lỗi. Act: xem Circle. Assert: cache không bị thay bằng rỗng.
  test(
    reportCaseTitle('[UT026-16] ViewCircleMembers_OfflineFailure_PreservesCache', reportTitles),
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

  // Mục đích: xác minh ViewCircleMembers_NoCache_ShowsLoadingWithoutSharing khi chưa có cache.
  // Arrange: chưa có cache. Act: xem Circle. Assert: hiện loading và không tự chia sẻ vị trí.
  test(
    reportCaseTitle('[UT026-17] ViewCircleMembers_NoCache_ShowsLoadingWithoutSharing', reportTitles),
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

  // Mục đích: xác minh ViewCircleMembers_LogoutBeforeResponse_DiscardsOldData khi logout trước khi API trả.
  // Arrange: logout trước khi API trả. Act: nhận phản hồi cũ. Assert: không cập nhật hoặc ghi cache.
  test(
    reportCaseTitle('[UT026-18] ViewCircleMembers_LogoutBeforeResponse_DiscardsOldData', reportTitles),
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

  // Mục đích: xác minh DeleteCircleMember_ConcurrentRefresh_PreservesRemoval khi lượt đọc cũ và xóa thành viên cùng lúc.
  // Arrange: lượt đọc cũ và xóa thành viên cùng lúc. Act: xóa thành viên. Assert: snapshot mới không bị dữ liệu cũ ghi đè.
  test(
    reportCaseTitle('[UT026-19] DeleteCircleMember_ConcurrentRefresh_PreservesRemoval', reportTitles),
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

  // Mục đích: xác minh ViewCircleMembers_RevokedAccess_ClearsPrivateMetadata khi đồng ý vị trí thay đổi rồi quyền truy cập bị thu hồi.
  // Arrange: đồng ý vị trí thay đổi rồi quyền truy cập bị thu hồi. Act: tải lại Circle. Assert: cache riêng tư bị xóa.
  test(
    reportCaseTitle('[UT026-20] ViewCircleMembers_RevokedAccess_ClearsPrivateMetadata', reportTitles),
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

  // Mục đích: xác minh JoinCircle_Conflict_PreservesVerifiedOverview khi yêu cầu gia nhập bị xung đột.
  // Arrange: yêu cầu gia nhập bị xung đột. Act: xin gia nhập. Assert: overview đã xác minh được giữ nguyên.
  test(reportCaseTitle('[UT028-08] JoinCircle_Conflict_PreservesVerifiedOverview', reportTitles), () async {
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

  // Mục đích: xác minh ViewCircleMembers_DisposedProvider_IgnoresLateResponse khi provider đã dispose.
  // Arrange: provider đã dispose. Act: nhận phản hồi trễ. Assert: không cập nhật cache hay phát thông báo.
  test(reportCaseTitle('[UT026-21] ViewCircleMembers_DisposedProvider_IgnoresLateResponse', reportTitles), () async {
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
