import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/data/repositories/notification_repository.dart';
import 'package:community_emergency_sos/data/repositories/safety_circle_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/notification_provider.dart';
import 'package:community_emergency_sos/providers/safety_circle_provider.dart';
import 'package:community_emergency_sos/presentation/screens/map/map_screen.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/live_location_sharing_service.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:geolocator/geolocator.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('shows a useful error when map initialization fails', (
    tester,
  ) async {
    final provider = MapProvider(const _FailingMapRepository());
    final circleRepository = _SafetyCircleRepositoryFake();
    final liveSharing = LiveLocationSharingService(
      circleRepository,
      LocationService(),
    );
    final circleProvider = SafetyCircleProvider(circleRepository, liveSharing);
    final notificationProvider = NotificationProvider(
      _NotificationRepositoryFake(),
    );
    addTearDown(provider.dispose);
    addTearDown(circleProvider.dispose);
    addTearDown(liveSharing.dispose);
    addTearDown(notificationProvider.dispose);

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: provider),
          ChangeNotifierProvider.value(value: circleProvider),
          ChangeNotifierProvider.value(value: notificationProvider),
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

  testWidgets('shows the active SOS location when live sharing is enabled', (
    tester,
  ) async {
    final mapProvider = MapProvider(const _FailingMapRepository());
    final sosProvider = SosProvider(_MapSosRepository(), _MapLocationService());
    final circleRepository = _SafetyCircleRepositoryFake();
    final liveSharing = LiveLocationSharingService(
      circleRepository,
      LocationService(),
    );
    final circleProvider = SafetyCircleProvider(circleRepository, liveSharing);
    final notificationProvider = NotificationProvider(
      _NotificationRepositoryFake(),
    );
    addTearDown(mapProvider.dispose);
    addTearDown(sosProvider.dispose);
    addTearDown(circleProvider.dispose);
    addTearDown(liveSharing.dispose);
    addTearDown(notificationProvider.dispose);

    await sosProvider.startTrigger(shareLiveLocation: true);
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider.value(value: mapProvider),
          ChangeNotifierProvider.value(value: sosProvider),
          ChangeNotifierProvider.value(value: circleProvider),
          ChangeNotifierProvider.value(value: notificationProvider),
        ],
        child: const MaterialApp(home: MapScreen()),
      ),
    );
    await tester.pump();
    await tester.pump();

    expect(
      find.byKey(const ValueKey('active-sos-location-card')),
      findsOneWidget,
    );
    expect(find.text('Đang chia sẻ vị trí SOS'), findsOneWidget);
    expect(find.textContaining('10.776900'), findsOneWidget);
  });
}

class _SafetyCircleRepositoryFake implements SafetyCircleRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _NotificationRepositoryFake implements NotificationRepository {
  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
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
  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) =>
      throw UnimplementedError();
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
    shareLiveLocation: false,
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
  }) async => position;

  @override
  Future<Position?> getLastKnownPositionOrNull() async => position;

  @override
  Stream<Position> watchPosition() => const Stream.empty();
}
