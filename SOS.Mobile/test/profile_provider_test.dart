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

const a = UserModel(id: 'A', fullName: 'Account A', email: 'a@example.test');
const b = UserModel(id: 'B', fullName: 'Account B', email: 'b@example.test');
String jwt(String id) =>
    'e30.${base64Url.encode(utf8.encode(jsonEncode({'sub': id, 'exp': DateTime.now().millisecondsSinceEpoch ~/ 1000 + 3600})))}.test';
void main() {
  test(
    'cached RAM profile remains visible while one shared refresh runs',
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
    'credibility realtime refresh updates the shared session profile',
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
    'support point realtime refresh updates the shared session profile',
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
    'supporter lifecycle realtime refresh updates the shared session profile',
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
  test('offline failure preserves cached profile and permits retry', () async {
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
  test(
    'edit overtakes old refresh and preserves local SOS configuration',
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
  test('late profile response cannot overwrite new account', () async {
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
  test('dispose prevents late notification and mutation', () async {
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
  test('late save reports changed session instead of false success', () async {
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
    'pending profile persistence is serialized with logout and login',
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
  test('background permission can direct the user to app settings', () async {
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
    'UT156-C01 rescue mode enables with GPS and disables without requesting GPS',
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
