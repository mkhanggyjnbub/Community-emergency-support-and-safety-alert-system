import 'dart:async';
import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/data/repositories/profile_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/providers/profile_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:geolocator/geolocator.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT046-08] ViewProfile_CachedSession_ShowsDataDuringRefresh": "[UT474-01] FetchProfile_CachedSession_ShowsDataDuringRefresh",
  "credibility realtime refresh updates the shared session profile": "[UT473-01] ProfileProvider_TheSharedSessionProfile_UpdatesTheSharedSessionProfile",
  "support point realtime refresh updates the shared session profile": "[UT473-03] ProfileProvider_TheSharedSessionProfile_UpdatesTheSharedSessionProfile",
  "supporter lifecycle realtime refresh updates the shared session profile": "[UT473-04] ProfileProvider_TheSharedSessionProfile_UpdatesTheSharedSessionProfile",
  "[UT046-09] ViewProfile_OfflineFailure_PreservesCachedData": "[UT474-02] FetchProfile_OfflineFailure_PreservesCachedData",
  "[UT047-13] UpdateProfile_ConcurrentRefresh_PreservesSavedData": "[UT475-01] UpdateProfile_ConcurrentRefresh_PreservesSavedData",
  "[UT046-10] ViewProfile_OldResponse_DoesNotOverwriteNewAccount": "[UT474-03] FetchProfile_OldResponse_DoesNotOverwriteNewAccount",
  "[UT046-11] ViewProfile_DisposedProvider_IgnoresLateResponse": "[UT474-04] FetchProfile_DisposedProvider_IgnoresLateResponse",
  "[UT047-14] UpdateProfile_SessionChanged_RejectsLateSave": "[UT475-02] UpdateProfile_SessionChanged_RejectsLateSave",
  "pending profile persistence is serialized with logout and login": "[UT473-02] ProfileProvider_PendingProfilePersistenceIsSerializedWithLogoutAndLogin_PendingProfilePersistenceIsSerializedWithLogoutAndLogin",
  "background permission can direct the user to app settings": "[UT476-02] UpdateSupportAvailability_BackgroundPermissionCanDirectTheUserToAppSettings_BackgroundPermissionCanDirectTheUserToAppSettings",
  "[UT156-01] UpdateRescueModeStatus_ValidGps_TogglesWithoutExtraPermission": "[UT476-01] UpdateSupportAvailability_ValidGps_TogglesWithoutExtraPermission"
};


const a = UserModel(id: 'A', fullName: 'Account A', email: 'a@example.test');
const b = UserModel(id: 'B', fullName: 'Account B', email: 'b@example.test');
String jwt(String id) =>
    'e30.${base64Url.encode(utf8.encode(jsonEncode({'sub': id, 'exp': DateTime.now().millisecondsSinceEpoch ~/ 1000 + 3600})))}.test';
void main() {
  // Mục đích: xác minh ViewProfile_CachedSession_ShowsDataDuringRefresh với điều kiện hồ sơ có cache và hai yêu cầu đồng thời.
  // Arrange: hồ sơ có cache và hai yêu cầu đồng thời. Act: tải hồ sơ. Assert: cache vẫn hiện và chỉ một yêu cầu remote chạy.
  test(
    reportCaseTitle('[UT046-08] ViewProfile_CachedSession_ShowsDataDuringRefresh', reportTitles),
    () async {
      final session = SessionProvider(Sessions());
      await session.establishSession(a, jwt('A'));
      final remote = Profiles();
      final provider = ProfileProvider(remote, session);
      final first = provider.fetchProfile();
      final second = provider.fetchProfile();
      expect(session.currentUser, a);
      expect(remote.reads, 1);
      remote.result.complete(a.copyWith(fullName: 'Fresh'));
      await Future.wait([first, second]);
      await provider.fetchProfile();
      expect(remote.reads, 1);
      await provider.fetchProfile(force: true);
      expect(remote.reads, 2);
      provider.dispose();
      session.dispose();
    },
  );
  test(
    reportCaseTitle('credibility realtime refresh updates the shared session profile', reportTitles),
    () async {
      final storage = Sessions();
      final session = SessionProvider(storage);
      await session.establishSession(
        a.copyWith(credibilityScore: 50),
        jwt('A'),
      );
      final remote = SequentialProfiles([a.copyWith(credibilityScore: 72)]);
      final realtime = ProfileRealtime();
      final provider = ProfileProvider(remote, session, realtime: realtime);

      realtime.emitCredibilityChanged();
      await pumpEventQueue();

      expect(remote.reads, 1);
      expect(session.currentUser?.credibilityScore, 72);
      expect(storage.user?.credibilityScore, 72);

      provider.dispose();
      session.dispose();
    },
  );

  test(
    reportCaseTitle('support point realtime refresh updates the shared session profile', reportTitles),
    () async {
      final storage = Sessions();
      final session = SessionProvider(storage);
      await session.establishSession(a.copyWith(supportPoints: 10), jwt('A'));
      final remote = SequentialProfiles([a.copyWith(supportPoints: 25)]);
      final realtime = ProfileRealtime();
      final provider = ProfileProvider(remote, session, realtime: realtime);

      realtime.emitSupportPointsChanged();
      await pumpEventQueue();

      expect(remote.reads, 1);
      expect(session.currentUser?.supportPoints, 25);
      expect(storage.user?.supportPoints, 25);

      provider.dispose();
      session.dispose();
    },
  );
  test(
    reportCaseTitle('supporter lifecycle realtime refresh updates the shared session profile', reportTitles),
    () async {
      final storage = Sessions();
      final session = SessionProvider(storage);
      await session.establishSession(a.copyWith(supportPoints: 0), jwt('A'));
      final remote = SequentialProfiles([a.copyWith(supportPoints: 50)]);
      final realtime = ProfileRealtime();
      final provider = ProfileProvider(remote, session, realtime: realtime);

      realtime.emitSupporterLifecycleChanged();
      await pumpEventQueue();

      expect(remote.reads, 1);
      expect(session.currentUser?.supportPoints, 50);
      expect(storage.user?.supportPoints, 50);

      provider.dispose();
      session.dispose();
    },
  );
  // Mục đích: xác minh ViewProfile_OfflineFailure_PreservesCachedData với điều kiện mạng lỗi và có hồ sơ cache.
  // Arrange: mạng lỗi và có hồ sơ cache. Act: tải hồ sơ. Assert: cache giữ nguyên và lỗi hiển thị.
  test(reportCaseTitle('[UT046-09] ViewProfile_OfflineFailure_PreservesCachedData', reportTitles), () async {
    final session = SessionProvider(Sessions());
    await session.establishSession(a, jwt('A'));
    final remote = Profiles();
    final provider = ProfileProvider(remote, session);
    final pending = provider.fetchProfile();
    remote.result.completeError(Exception('offline'));
    await pending;
    expect(session.currentUser, a);
    expect(provider.error, contains('offline'));
    expect(provider.isLoading, false);
    provider.dispose();
    session.dispose();
  });
  // Mục đích: xác minh UpdateProfile_ConcurrentRefresh_PreservesSavedData với điều kiện lượt đọc cũ và thao tác sửa cùng lúc.
  // Arrange: lượt đọc cũ và thao tác sửa cùng lúc. Act: lưu hồ sơ. Assert: dữ liệu mới cùng cấu hình SOS được giữ.
  test(
    reportCaseTitle('[UT047-13] UpdateProfile_ConcurrentRefresh_PreservesSavedData', reportTitles),
    () async {
      final storage = Sessions();
      final session = SessionProvider(storage);
      await session.establishSession(
        a.copyWith(contentTemplate: 'Help', notifySafetyCircle: true),
        jwt('A'),
      );
      final remote = Profiles()..saveResult = Completer<UserModel>();
      final provider = ProfileProvider(remote, session);
      final read = provider.fetchProfile();
      final save = provider.updateProfile(data: {'fullName': 'Saved'});
      remote.saveResult!.complete(a.copyWith(fullName: 'Saved'));
      await save;
      remote.result.complete(a.copyWith(fullName: 'Old'));
      await read;
      expect(session.currentUser?.fullName, 'Saved');
      expect(storage.user?.fullName, 'Saved');
      expect(storage.user?.contentTemplate, 'Help');
      expect(storage.user?.notifySafetyCircle, true);
      provider.dispose();
      session.dispose();
    },
  );
  // Mục đích: xác minh ViewProfile_OldResponse_DoesNotOverwriteNewAccount với điều kiện đổi tài khoản khi yêu cầu cũ chưa xong.
  // Arrange: đổi tài khoản khi yêu cầu cũ chưa xong. Act: nhận kết quả hồ sơ cũ. Assert: tài khoản mới không bị ghi đè.
  test(reportCaseTitle('[UT046-10] ViewProfile_OldResponse_DoesNotOverwriteNewAccount', reportTitles), () async {
    final storage = Sessions();
    final session = SessionProvider(storage);
    await session.establishSession(a, jwt('A'));
    final remote = Profiles();
    final profile = ProfileProvider(remote, session);
    final pending = profile.fetchProfile();
    await session.signOut();
    await session.establishSession(b, jwt('B'));
    remote.result.complete(a.copyWith(fullName: 'Late A'));
    await pending;
    expect(session.currentUser?.id, 'B');
    expect(storage.user?.id, 'B');
    expect(profile.isLoading, false);
    profile.dispose();
    session.dispose();
  });
  // Mục đích: xác minh ViewProfile_DisposedProvider_IgnoresLateResponse với điều kiện provider đã dispose.
  // Arrange: provider đã dispose. Act: nhận kết quả hồ sơ trễ. Assert: không thông báo hay sửa dữ liệu cũ.
  test(reportCaseTitle('[UT046-11] ViewProfile_DisposedProvider_IgnoresLateResponse', reportTitles), () async {
    final storage = Sessions();
    final session = SessionProvider(storage);
    await session.establishSession(a, jwt('A'));
    final remote = Profiles();
    final profile = ProfileProvider(remote, session);
    var calls = 0;
    profile.addListener(() => calls++);
    final pending = profile.fetchProfile();
    final before = calls;
    profile.dispose();
    remote.result.complete(a.copyWith(fullName: 'Late'));
    await pending;
    expect(calls, before);
    expect(session.currentUser?.fullName, 'Account A');
    session.dispose();
  });
  // Mục đích: xác minh UpdateProfile_SessionChanged_RejectsLateSave với điều kiện đổi tài khoản trước khi lưu xong.
  // Arrange: đổi tài khoản trước khi lưu xong. Act: nhận kết quả lưu trễ. Assert: báo lỗi và không sửa tài khoản mới.
  test(reportCaseTitle('[UT047-14] UpdateProfile_SessionChanged_RejectsLateSave', reportTitles), () async {
    final storage = Sessions();
    final session = SessionProvider(storage);
    await session.establishSession(a, jwt('A'));
    final remote = Profiles();
    final profile = ProfileProvider(remote, session);
    final pending = profile.updateProfile(data: {'fullName': 'Changed'});
    final assertion = expectLater(pending, throwsStateError);
    await session.signOut();
    await session.establishSession(b, jwt('B'));
    remote.result.complete(a.copyWith(fullName: 'Late'));
    await assertion;
    expect(session.currentUser?.id, 'B');
    expect(storage.user?.id, 'B');
    profile.dispose();
    session.dispose();
  });
  test(
    reportCaseTitle('pending profile persistence is serialized with logout and login', reportTitles),
    () async {
      final storage = Sessions();
      final session = SessionProvider(storage);
      await session.establishSession(a, jwt('A'));
      storage.block = Completer<void>();
      final old = session.updateUserLocally(
        a.copyWith(fullName: 'Changed A'),
        expectedSessionVersion: session.sessionVersion,
      );
      await storage.started.future;
      final logout = session.signOut();
      final login = session.establishSession(b, jwt('B'));
      storage.block!.complete();
      await Future.wait([old, logout, login]);
      expect(session.currentUser?.id, 'B');
      expect(storage.user?.id, 'B');
      session.dispose();
    },
  );
  test(reportCaseTitle('background permission can direct the user to app settings', reportTitles), () async {
    final session = SessionProvider(Sessions());
    await session.establishSession(a, jwt('A'));
    final location = SettingsRequiredLocationService();
    final provider = ProfileProvider(
      Profiles(),
      session,
      locationService: location,
    );

    await expectLater(
      provider.updateSupportAvailability(true),
      throwsA(isA<LocationPermissionSettingsRequired>()),
    );
    expect(await provider.openLocationPermissionSettings(), isTrue);
    expect(location.openedSettings, isTrue);

    provider.dispose();
    session.dispose();
  });

  test(
    reportCaseTitle(// Chức năng và mục đích: Supporter bật rồi tắt Rescue Mode bằng GPS hợp lệ.
    // Arrange: phiên Supporter và GPS giả lập. Act: bật rồi tắt. Assert: cập nhật sẵn sàng/vị trí và không hỏi quyền lại khi tắt.
    '[UT156-01] UpdateRescueModeStatus_ValidGps_TogglesWithoutExtraPermission', reportTitles),
    () async {
      final sessions = Sessions();
      final session = SessionProvider(sessions);
      final supporter = a.copyWith(
        userType: 'Supporter',
        supporterStatus: 'active',
      );
      await session.establishSession(supporter, jwt('A'));
      final profiles = AvailabilityProfiles(supporter);
      final location = AvailableLocationService();
      final provider = ProfileProvider(
        profiles,
        session,
        locationService: location,
      );

      await provider.updateSupportAvailability(true);

      expect(session.currentUser?.isAvailableForSupport, isTrue);
      expect(profiles.availabilityUpdates, [true]);
      expect(profiles.locationUpdates, 1);
      expect(profiles.latitude, 10.7769);
      expect(profiles.longitude, 106.7009);
      expect(location.permissionChecks, 1);

      await provider.updateSupportAvailability(false);

      expect(session.currentUser?.isAvailableForSupport, isFalse);
      expect(profiles.availabilityUpdates, [true, false]);
      expect(profiles.locationUpdates, 1);
      expect(location.permissionChecks, 1);

      provider.dispose();
      session.dispose();
    },
  );
}

class SettingsRequiredLocationService extends LocationService {
  bool openedSettings = false;

  @override
  Future<void> ensureSharingPermission() => Future.error(
    const LocationPermissionSettingsRequired('Background location required.'),
  );

  @override
  Future<bool> openAppSettings() async {
    openedSettings = true;
    return true;
  }
}

class AvailableLocationService extends LocationService {
  int permissionChecks = 0;

  static final position = Position(
    longitude: 106.7009,
    latitude: 10.7769,
    timestamp: DateTime.utc(2026, 11, 5),
    accuracy: 5,
    altitude: 0,
    altitudeAccuracy: 0,
    heading: 0,
    headingAccuracy: 0,
    speed: 0,
    speedAccuracy: 0,
  );

  @override
  Future<void> ensureSharingPermission() async {
    permissionChecks++;
  }

  @override
  Future<Position?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
    bool requestIfDenied = true,
  }) async => position;

  @override
  Stream<Position> watchSupportAvailabilityPosition() => const Stream.empty();
}

class AvailabilityProfiles implements ProfileRepository {
  AvailabilityProfiles(this.user);

  UserModel user;
  final List<bool> availabilityUpdates = [];
  int locationUpdates = 0;
  double? latitude;
  double? longitude;

  @override
  Future<UserModel> updateSupportAvailability(bool isAvailable) async {
    availabilityUpdates.add(isAvailable);
    user = user.copyWith(isAvailableForSupport: isAvailable);
    return user;
  }

  @override
  Future<void> updateSupportLocation({
    required double latitude,
    required double longitude,
    required DateTime capturedAt,
  }) async {
    locationUpdates++;
    this.latitude = latitude;
    this.longitude = longitude;
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class Profiles implements ProfileRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
  final result = Completer<UserModel>();
  Completer<UserModel>? saveResult;
  int reads = 0;
  @override
  Future<UserModel> getProfile() {
    reads++;
    return result.future;
  }

  @override
  Future<UserModel> updateProfile(
    Map<String, String> data, {
    String? avatarPath,
  }) => (saveResult ?? result).future;
}

class SequentialProfiles implements ProfileRepository {
  SequentialProfiles(this.results);

  final List<UserModel> results;
  int reads = 0;

  @override
  Future<UserModel> getProfile() async {
    final index = reads++;
    return results[index.clamp(0, results.length - 1)];
  }

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class ProfileRealtime extends SignalRService {
  RealtimeHandler? _credibilityChanged;
  RealtimeHandler? _supportPointsChanged;
  RealtimeHandler? _supporterLifecycleChanged;
  void Function()? _reconnected;

  @override
  RealtimeSubscription onCredibilityChanged(RealtimeHandler handler) {
    _credibilityChanged = handler;
    return () {
      if (identical(_credibilityChanged, handler)) _credibilityChanged = null;
    };
  }

  @override
  RealtimeSubscription onSupportPointsChanged(RealtimeHandler handler) {
    _supportPointsChanged = handler;
    return () {
      if (identical(_supportPointsChanged, handler)) {
        _supportPointsChanged = null;
      }
    };
  }

  @override
  RealtimeSubscription onSupporterLifecycleChanged(RealtimeHandler handler) {
    _supporterLifecycleChanged = handler;
    return () {
      if (identical(_supporterLifecycleChanged, handler)) {
        _supporterLifecycleChanged = null;
      }
    };
  }

  @override
  RealtimeSubscription onDomainReconnected(void Function() handler) {
    _reconnected = handler;
    return () {
      if (identical(_reconnected, handler)) _reconnected = null;
    };
  }

  void emitCredibilityChanged() => _credibilityChanged?.call(const []);
  void emitSupportPointsChanged() => _supportPointsChanged?.call(const []);
  void emitSupporterLifecycleChanged() =>
      _supporterLifecycleChanged?.call(const []);
}

class Sessions implements SessionRepository, MutableSessionRepository {
  UserModel? user;
  String? token;
  Completer<void>? block;
  final started = Completer<void>();
  @override
  Future<void> writeCurrentUser(UserModel value) async {
    if (block != null) {
      started.complete();
      await block!.future;
    }
    user = value;
  }

  @override
  Future<void> establishSession(UserModel value, String accessToken) async {
    user = value;
    token = accessToken;
  }

  @override
  Future<void> clearSession() async {
    user = null;
    token = null;
  }

  @override
  Future<String?> readAccessToken() async => token;
  @override
  Future<UserModel?> readCurrentUser() async => user;
  @override
  Future<UserModel?> updateSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  }) async => user;
}
