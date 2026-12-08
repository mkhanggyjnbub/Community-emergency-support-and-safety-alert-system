import 'package:community_emergency_sos/models/live_device_status.dart';
import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/safety_circle_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/models/notification_model.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/map/map_screen.dart';
import 'package:community_emergency_sos/presentation/components/main_bottom_navigation.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/safety_circle_provider.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:community_emergency_sos/services/live_location_sharing_service.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:provider/provider.dart';

void main() {
  // Mục đích: hiển thị lỗi và nút thử lại khi bản đồ không khởi tạo được.
  testWidgets('[UT092-15] ViewMap_InitializationFailure_ShowsRetryAction', (
    tester,
  ) async {
    // Arrange: Repository bản đồ giả lập thất bại và các provider màn hình.
    final provider = MapProvider(const _FailingMapRepository());
    final sosProvider = SosProvider(_MapSosRepository(), _MapLocationService());
    final dependencies = _MapScreenDependencies();
    addTearDown(provider.dispose);
    addTearDown(sosProvider.dispose);
    addTearDown(dependencies.dispose);

    // Act: Mở màn hình bản đồ.
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: provider),
          ChangeNotifierProvider.value(value: sosProvider),
          ChangeNotifierProvider.value(value: dependencies.safetyCircles),
          ChangeNotifierProvider.value(value: dependencies.notifications),
        ],
        child: const MaterialApp(home: MapScreen()),
      ),
    );
    await tester.pump();
    await tester.pump();

    // Assert: Hiển thị lỗi, nút thử lại và các nút chính không chồng lấn.
    expect(find.text('Map API unavailable'), findsOneWidget);
    expect(find.text('Try again'), findsOneWidget);
    expect(find.byKey(const ValueKey('map-search-field')), findsOneWidget);
    expect(find.text('Safety Circle Locations'), findsNothing);
    expect(
      tester
          .getRect(find.byKey(const ValueKey('map-create-item-button')))
          .bottom,
      lessThan(
        tester.getRect(find.byKey(const ValueKey('main-sos-position'))).top,
      ),
    );
    final locationButton = find.byKey(
      const ValueKey('map-current-location-button'),
    );
    final createButton = find.byKey(const ValueKey('map-create-item-button'));
    expect(locationButton, findsOneWidget);
    expect(
      tester.getRect(createButton).bottom,
      lessThan(tester.getRect(locationButton).top),
    );
    expect(
      tester.widget<FloatingActionButton>(createButton).backgroundColor,
      AppPalette.primary,
    );
    expect(
      find.descendant(of: createButton, matching: find.text('Create map item')),
      findsNothing,
    );
  });

  testWidgets('opens directions for an SOS destination passed by the route', (
    tester,
  ) async {
    final provider = MapProvider(const _FailingMapRepository());
    final sosProvider = SosProvider(_MapSosRepository(), _MapLocationService());
    final dependencies = _MapScreenDependencies();
    addTearDown(provider.dispose);
    addTearDown(sosProvider.dispose);
    addTearDown(dependencies.dispose);

    const destination = LocationDetail(
      display: 'SOS location for Nguyen An',
      name: 'SOS location',
      address: '10.77690, 106.70090',
      street: '',
      ward: '',
      district: '',
      city: '',
      latitude: 10.7769,
      longitude: 106.7009,
    );

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: provider),
          ChangeNotifierProvider.value(value: sosProvider),
          ChangeNotifierProvider.value(value: dependencies.safetyCircles),
          ChangeNotifierProvider.value(value: dependencies.notifications),
        ],
        child: const MaterialApp(
          home: MapScreen(initialDirectionsDestination: destination),
        ),
      ),
    );
    await tester.pump();

    expect(provider.directionsOpen, isTrue);
    expect(provider.directionsDestinationLabel, 'SOS location');
    expect(provider.directionsDestination?.latitude, 10.7769);
    expect(provider.directionsDestination?.longitude, 106.7009);
  });

  for (final index in [2, 3]) {
    testWidgets('tab $index SOS action activates, cancels, and stops SOS', (
      tester,
    ) async {
      final repository = _MapSosRepository();
      final provider = SosProvider(repository, _MapLocationService());
      addTearDown(provider.dispose);
      await tester.pumpWidget(
        ChangeNotifierProvider.value(
          value: provider,
          child: MaterialApp(
            home: Scaffold(
              bottomNavigationBar: MainBottomNavigation(selectedIndex: index),
            ),
          ),
        ),
      );

      final shortcutGesture = await tester.startGesture(
        tester.getCenter(find.text('SOS')),
      );
      await tester.pump();
      expect(find.byKey(const ValueKey('sos-shortcut-0')), findsOneWidget);
      await shortcutGesture.moveBy(const Offset(0, -100));
      await shortcutGesture.up();
      await tester.pump();
      expect(repository.requests, hasLength(1));
      expect(repository.requests.single.settingsSnapshot['shortcut'], 'Family');
      expect(provider.isSosActive, isTrue);

      await tester.tap(find.text('STOP'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('I activated SOS by accident'));
      await tester.tap(find.text('Cancel SOS'));
      await tester.pumpAndSettle();
      expect(provider.isSosActive, isFalse);

      final cancelGesture = await tester.startGesture(
        tester.getCenter(find.text('SOS')),
      );
      await tester.pump();
      await cancelGesture.moveBy(const Offset(0, 80));
      await tester.pump();
      expect(find.text('X'), findsOneWidget);
      await cancelGesture.up();
      await tester.pump();
      expect(repository.requests, hasLength(1));
      expect(provider.isSosActive, isFalse);
      expect(find.text('SOS'), findsOneWidget);

      final defaultSosGesture = await tester.startGesture(
        tester.getCenter(find.text('SOS')),
      );
      await tester.pump(const Duration(milliseconds: 200));
      await defaultSosGesture.up();
      await tester.pump();
      expect(repository.requests, hasLength(2));
      expect(repository.requests.last.settingsSnapshot['shortcut'], isNull);
      expect(provider.isSosActive, isTrue);

      await tester.tap(find.text('STOP'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('I activated SOS by accident'));
      await tester.tap(find.text('Cancel SOS'));
      await tester.pumpAndSettle();
      expect(provider.isSosActive, isFalse);

      provider.triggerState = SosTriggerState.countingDown;
      provider.countdown = 3;
      provider.notifyListeners();
      await tester.pump();
      expect(find.text('3'), findsOneWidget);
      await tester.tap(find.text('3'));
      await tester.pump();
      expect(provider.canCancel, isFalse);
    });
  }

  testWidgets('rapid shortcut direction changes do not overflow or activate', (
    tester,
  ) async {
    tester.view.devicePixelRatio = 1;
    tester.view.physicalSize = const Size(390, 844);
    addTearDown(tester.view.resetDevicePixelRatio);
    addTearDown(tester.view.resetPhysicalSize);
    final repository = _MapSosRepository();
    final provider = SosProvider(repository, _MapLocationService());
    addTearDown(provider.dispose);

    await tester.pumpWidget(
      ChangeNotifierProvider.value(
        value: provider,
        child: const MaterialApp(
          home: Scaffold(
            bottomNavigationBar: MainBottomNavigation(selectedIndex: 2),
          ),
        ),
      ),
    );

    final center = tester.getCenter(find.text('SOS'));
    final gesture = await tester.startGesture(center);
    await tester.pump(const Duration(milliseconds: 200));
    const directions = <Offset>[
      Offset(0, -110),
      Offset(-110, -65),
      Offset(110, -65),
      Offset(-125, -28),
      Offset(125, -28),
      Offset(0, 80),
    ];
    for (var cycle = 0; cycle < 12; cycle++) {
      for (final direction in directions) {
        await gesture.moveTo(center + direction);
        await tester.pump(const Duration(milliseconds: 8));
      }
    }
    expect(tester.takeException(), isNull);

    await gesture.up();
    await tester.pumpAndSettle();
    expect(repository.requests, isEmpty);
    expect(find.byKey(const ValueKey('sos-shortcut-0')), findsNothing);
    expect(tester.takeException(), isNull);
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
  @override
  Future<void> deleteNotification(String id) => throw UnimplementedError();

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
  Future<SafetyCircleJoinPreview> getJoinPreview(String code) =>
      throw UnimplementedError();
  @override
  Future<void> requestToJoin(String code) => throw UnimplementedError();
  @override
  Future<void> deleteMember(String memberId) => throw UnimplementedError();
  @override
  Future<SafetyCircleMemberPreview> previewCode(String code) =>
      throw UnimplementedError();
  @override
  Future<void> reviewRequest(String memberId, bool approve) =>
      throw UnimplementedError();
  @override
  Future<LiveLocationStatus> start(
    Position position,
    String duration, {
    LiveDeviceStatus? device,
  }) => throw UnimplementedError();
  @override
  Future<void> stop() async {}
  @override
  Future<LiveLocationStatus> update(
    Position position, {
    LiveDeviceStatus? device,
  }) => throw UnimplementedError();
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
  Future<void> markCompletedByServer(String sosId) async {}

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
  Future<void> enqueueClose(
    String sosId,
    DateTime closedAt, {
    String reasonCode = 'safe',
    String? reasonDetail,
  }) async {}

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
