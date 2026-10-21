import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/safety_circle_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/map/map_screen.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/safety_circle_provider.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:community_emergency_sos/services/live_location_sharing_service.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('shows a useful error when map initialization fails', (
    tester,
  ) async {
    final provider = MapProvider(const _FailingMapRepository());
    final dependencies = _MapScreenDependencies();
    addTearDown(provider.dispose);
    addTearDown(dependencies.dispose);

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: provider),
          ChangeNotifierProvider.value(value: dependencies.safetyCircles),
          ChangeNotifierProvider.value(value: dependencies.notifications),
        ],
        child: const MaterialApp(home: MapScreen()),
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(find.text('Map API unavailable'), findsOneWidget);
    expect(find.text('Try again'), findsOneWidget);
    expect(find.byKey(const ValueKey('map-search-field')), findsOneWidget);
  });

  testWidgets('does not show a separate live-sharing card for active SOS', (
    tester,
  ) async {
    final mapProvider = MapProvider(const _FailingMapRepository());
    final sosProvider = SosProvider(_MapSosRepository(), _MapLocationService());
    final dependencies = _MapScreenDependencies();
    addTearDown(mapProvider.dispose);
    addTearDown(sosProvider.dispose);
    addTearDown(dependencies.dispose);

    await sosProvider.startTrigger();
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: mapProvider),
          ChangeNotifierProvider.value(value: sosProvider),
          ChangeNotifierProvider.value(value: dependencies.safetyCircles),
          ChangeNotifierProvider.value(value: dependencies.notifications),
        ],
        child: const MaterialApp(home: MapScreen()),
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(
      find.byKey(const ValueKey('active-sos-location-card')),
      findsNothing,
    );
  });
}

class _MapScreenDependencies {
  _MapScreenDependencies()
    : liveSharing = LiveLocationSharingService(
        const _FakeSafetyCircleRepository(),
        _MapLocationService(),
      ),
      notifications = NotificationProvider(
        const _FakeNotificationRepository(),
      ) {
    safetyCircles = SafetyCircleProvider(
      const _FakeSafetyCircleRepository(),
      liveSharing,
    );
  }

  final LiveLocationSharingService liveSharing;
  final NotificationProvider notifications;
  late final SafetyCircleProvider safetyCircles;

  void dispose() {
    safetyCircles.dispose();
    notifications.dispose();
    liveSharing.dispose();
  }
}

class _FakeNotificationRepository implements NotificationRepository {
  const _FakeNotificationRepository();

  @override
  Future<NotificationDetail> getDetail(String id) => throw UnimplementedError();

  @override
  Future<List<NotificationModel>> getNotifications() async => const [];
}

class _FakeSafetyCircleRepository implements SafetyCircleRepository {
  const _FakeSafetyCircleRepository();

  @override
  Future<OwnSafetyCircle> getOwnCircle() async => const OwnSafetyCircle(
    id: 'circle',
    name: 'Family',
    owner: CirclePerson(id: 'owner', name: 'Owner'),
    connectionCode: 'CODE',
    members: [],
  );

  @override
  Future<List<SafetyCircleMembership>> getMemberships() async => const [];

  @override
  Future<List<CircleLiveLocation>> getLiveLocations() async => const [];

  @override
  Future<LiveLocationStatus> getStatus() async =>
      const LiveLocationStatus(active: false);

  @override
  Future<void> addMemberByCode(String code) => throw UnimplementedError();
  @override
  Future<void> deleteMember(String memberId) => throw UnimplementedError();
  @override
  Future<SafetyCircleMemberPreview> previewCode(String code) =>
      throw UnimplementedError();
  @override
  Future<void> reviewRequest(String memberId, bool approve) =>
      throw UnimplementedError();
  @override
  Future<LiveLocationStatus> start(Position position, String duration) =>
      throw UnimplementedError();
  @override
  Future<void> stop() async {}
  @override
  Future<LiveLocationStatus> update(Position position) =>
      throw UnimplementedError();
  @override
  Future<bool> updateConsent(String circleId, bool consent) async => consent;
  @override
  Future<void> updateName(String memberId, String name) =>
      throw UnimplementedError();
}

class _FailingMapRepository implements MapRepository {
  const _FailingMapRepository();

  @override
  Future<MapConfiguration> getConfiguration() {
    throw const AppFailure(FailureKind.network, 'Map API unavailable');
  }

  @override
  Future<LocationDetail> getPlaceDetail(String refId) =>
      throw UnimplementedError();

  @override
  Future<List<LocationSuggestion>> searchPlaces(String query) =>
      throw UnimplementedError();

  @override
  Future<List<CheckpointModel>> getCheckpoints() async => const [];

  @override
  Future<List<CheckpointModel>> getOwnedCheckpoints() async => const [];

  @override
  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) =>
      throw UnimplementedError();

  @override
  Future<CheckpointChangeRequestModel> requestCheckpointUpdate(
    String checkpointId,
    UpdateCheckpointInput input,
  ) => throw UnimplementedError();

  @override
  Future<CheckpointChangeRequestModel> requestCheckpointDelete(
    String checkpointId,
  ) => throw UnimplementedError();
}

class _MapSosRepository implements SosRepository {
  final List<SosModel> requests = [];

  @override
  Future<UserModel?> getCurrentUser() async => const UserModel(
    id: 'map-user',
    fullName: 'Map User',
    email: 'map@example.com',
    phoneNumber: '0900000000',
    countdownSeconds: 0,
  );

  @override
  Future<void> enqueueOfflineRequest(SosModel request) async {
    requests.add(request);
  }

  @override
  Future<void> enqueueClose(String sosId, DateTime closedAt) async {}

  @override
  Future<List<SosModel>> getActiveRequests() async => requests;

  @override
  Future<List<ActiveSosMapItem>> getVisibleActiveRequests() async => const [];

  @override
  Future<String?> getLastSyncError(String sosId) async => null;

  @override
  Future<bool> hasPermanentFailure(String sosId) async => false;

  @override
  Future<bool> hasRetryablePendingRequests() async => false;

  @override
  Future<int> synchronizePendingRequests() async => requests.length;

  @override
  Future<bool> trySyncRequest(String sosId) async => true;

  @override
  Future<bool> trySyncClose(String sosId) async => true;
}

class _MapLocationService extends LocationService {
  static final position = Position(
    longitude: 106.7009,
    latitude: 10.7769,
    timestamp: DateTime.utc(2026, 10, 6),
    accuracy: 5,
    altitude: 0,
    altitudeAccuracy: 0,
    heading: 0,
    headingAccuracy: 0,
    speed: 0,
    speedAccuracy: 0,
  );

  @override
  Future<Position?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
    bool requestIfDenied = true,
  }) async => position;

  @override
  Future<Position?> getLastKnownPositionOrNull() async => position;

  @override
  Stream<Position> watchPosition() => const Stream.empty();
}
