import 'dart:async';

import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/data/repositories/location_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/device_location.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:community_emergency_sos/services/checkpoint_photo_service.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const configuration = MapConfiguration(
    provider: 'Mapbox',
    apiKey: 'pk.test',
    styleUrl: 'mapbox://styles/mapbox/streets-v12',
    isConfigured: true,
  );
  const suggestion = LocationSuggestion(
    refId: 'osm:N123',
    name: 'FPT Shop',
    address: 'Cầu Giấy, Hà Nội',
    display: 'FPT Shop, Cầu Giấy, Hà Nội',
  );
  const detail = LocationDetail(
    display: 'FPT Shop, Cầu Giấy, Hà Nội',
    name: 'FPT Shop',
    address: 'Cầu Giấy, Hà Nội',
    street: 'Trần Quốc Hoàn',
    ward: 'Dịch Vọng Hậu',
    district: 'Cầu Giấy',
    city: 'Hà Nội',
    latitude: 21.0285,
    longitude: 105.7827,
  );

  test('initializes, searches and selects a location', () async {
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [suggestion],
      detail: detail,
    );
    final provider = MapProvider(repository);

    await provider.initialize();
    await provider.search('FPT');
    await provider.selectLocation(provider.suggestions.single);

    expect(provider.viewStatus, MapViewStatus.ready);
    expect(provider.searchStatus, MapSearchStatus.success);
    expect(provider.selectedLocation?.name, 'FPT Shop');
    expect(provider.suggestions, isEmpty);
  });

  test('rejects a search shorter than two characters', () async {
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [suggestion],
      detail: detail,
    );
    final provider = MapProvider(repository);

    await provider.search('F');

    expect(provider.searchStatus, MapSearchStatus.error);
    expect(provider.searchError, contains('at least 2'));
    expect(repository.searchCount, 0);
  });

  test('keeps results from the newest search request', () async {
    final firstSearch = Completer<List<LocationSuggestion>>();
    final secondSearch = Completer<List<LocationSuggestion>>();
    const newestSuggestion = LocationSuggestion(
      refId: 'mapbox:newest',
      name: 'Đà Nẵng',
      address: 'Việt Nam',
      display: 'Đà Nẵng, Việt Nam',
    );
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      searchHandler: (query) =>
          query == 'first' ? firstSearch.future : secondSearch.future,
    );
    final provider = MapProvider(repository);

    final staleRequest = provider.search('first');
    final newestRequest = provider.search('second');
    secondSearch.complete(const [newestSuggestion]);
    await newestRequest;
    firstSearch.complete(const [suggestion]);
    await staleRequest;

    expect(provider.searchStatus, MapSearchStatus.success);
    expect(provider.suggestions, const [newestSuggestion]);
  });

  test('exposes repository failures as view state', () async {
    final provider = MapProvider(
      _FakeMapRepository(
        configurationFailure: const AppFailure(
          FailureKind.network,
          'API unavailable',
        ),
        suggestions: const [],
        detail: detail,
      ),
    );

    await provider.initialize();

    expect(provider.viewStatus, MapViewStatus.error);
    expect(provider.viewError, 'API unavailable');
  });

  test(
    'locates the user and measures the 200 metre checkpoint range',
    () async {
      final location = DeviceLocation(
        latitude: 10.7769,
        longitude: 106.7009,
        accuracy: 8,
        timestamp: DateTime.utc(2026, 10, 8),
      );
      final locationRepository = _FakeLocationRepository(location);
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
        ),
        locationRepository: locationRepository,
      );

      expect(await provider.locateCurrentPosition(), same(location));
      expect(provider.currentMapLocation, same(location));
      expect(locationRepository.authorizedCallCount, 1);
      expect(locationRepository.permissionRequestCallCount, 0);
      expect(provider.distanceFromCurrent(10.7769, 106.7009), 0);
      expect(provider.distanceFromCurrent(10.78, 106.7009), greaterThan(200));
    },
  );

  test(
    'refreshes approved checkpoints when SignalR reports a change',
    () async {
      final checkpoints = <CheckpointModel>[
        CheckpointModel(
          id: 'checkpoint-1',
          name: 'First checkpoint',
          latitude: 10.77,
          longitude: 106.70,
          riskLevel: 'low',
          status: 'approved',
          createdAt: DateTime.utc(2026, 10, 9),
        ),
      ];
      final repository = _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        checkpoints: checkpoints,
      );
      final realtime = _FakeSignalRService();
      final provider = MapProvider(repository, realtime: realtime);
      addTearDown(provider.dispose);

      await provider.initialize();
      await provider.startRealtime();
      checkpoints
        ..clear()
        ..add(
          CheckpointModel(
            id: 'checkpoint-2',
            name: 'Newly approved checkpoint',
            latitude: 10.78,
            longitude: 106.71,
            riskLevel: 'high',
            status: 'approved',
            createdAt: DateTime.utc(2026, 10, 9, 1),
          ),
        );

      realtime.emitCheckpointChanged();
      await Future<void>.delayed(Duration.zero);

      expect(provider.checkpoints.single.id, 'checkpoint-2');
      expect(realtime.connectCount, 1);
    },
  );

  test('reports checkpoint refresh failures and keeps loaded data', () async {
    final checkpoint = CheckpointModel(
      id: 'checkpoint-1',
      name: 'Loaded checkpoint',
      latitude: 10.77,
      longitude: 106.70,
      riskLevel: 'low',
      status: 'approved',
      createdAt: DateTime.utc(2026, 10, 9),
    );
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      checkpoints: [checkpoint],
    );
    final provider = MapProvider(repository);
    addTearDown(provider.dispose);

    await provider.initialize();
    repository.checkpointFailure = const AppFailure(
      FailureKind.network,
      'Checkpoint API unavailable',
    );
    await provider.refreshCheckpoints();

    expect(provider.checkpoints, [same(checkpoint)]);
    expect(provider.checkpointError, 'Checkpoint API unavailable');
  });

  test(
    'tracks location continuously while camera follow can be toggled',
    () async {
      final initial = DeviceLocation(
        latitude: 10.7769,
        longitude: 106.7009,
        accuracy: 5,
        timestamp: DateTime.utc(2026, 10, 9),
      );
      final moved = DeviceLocation(
        latitude: 10.7775,
        longitude: 106.7015,
        accuracy: 5,
        timestamp: DateTime.utc(2026, 10, 9, 0, 1),
      );
      final locationRepository = _FakeLocationRepository(initial);
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
        ),
        locationRepository: locationRepository,
      );
      addTearDown(provider.dispose);
      addTearDown(locationRepository.close);

      expect(await provider.startCurrentLocationTracking(), same(initial));
      expect(provider.isFollowingCurrentLocation, isTrue);

      locationRepository.emit(moved);
      await Future<void>.delayed(Duration.zero);
      expect(provider.currentMapLocation, same(moved));

      provider.setFollowingCurrentLocation(false);
      expect(provider.isFollowingCurrentLocation, isFalse);
    },
  );

  test('requests permission when map location tracking starts', () async {
    final location = DeviceLocation(
      latitude: 10.7769,
      longitude: 106.7009,
      accuracy: 5,
      timestamp: DateTime.utc(2026, 10, 9),
    );
    final locationRepository = _FakeLocationRepository(location);
    final provider = MapProvider(
      _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
      ),
      locationRepository: locationRepository,
    );
    addTearDown(provider.dispose);
    addTearDown(locationRepository.close);

    await provider.startCurrentLocationTracking(
      requestPermissionIfDenied: true,
    );

    expect(locationRepository.permissionRequestCallCount, 1);
    expect(locationRepository.authorizedCallCount, 0);
    expect(provider.currentMapLocation, same(location));
  });

  test('keeps a newly submitted checkpoint visible on the map', () async {
    final location = DeviceLocation(
      latitude: 10.7769,
      longitude: 106.7009,
      accuracy: 5,
      timestamp: DateTime.utc(2026, 10, 9),
    );
    final created = CheckpointModel(
      id: 'pending-checkpoint',
      name: 'New checkpoint',
      latitude: 10.777,
      longitude: 106.701,
      riskLevel: 'medium',
      status: 'pending',
      createdAt: DateTime.utc(2026, 10, 9),
    );
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      createdCheckpoint: created,
    );
    final provider = MapProvider(
      repository,
      locationRepository: _FakeLocationRepository(location),
      photoService: _FakeCheckpointPhotoService(),
    );
    addTearDown(provider.dispose);

    final result = await provider.createCheckpoint(
      name: created.name,
      description: '',
      riskLevel: created.riskLevel,
      latitude: created.latitude,
      longitude: created.longitude,
    );

    expect(result, isTrue);
    expect(provider.checkpoints, [same(created)]);
    expect(provider.selectedCheckpoint, same(created));
  });
}

class _FakeCheckpointPhotoService extends CheckpointPhotoService {
  @override
  Future<String?> capture() async => 'checkpoint.jpg';
}

class _FakeSignalRService extends SignalRService {
  RealtimeHandler? _checkpointHandler;
  int connectCount = 0;

  @override
  void onCheckpointChanged(RealtimeHandler handler) {
    _checkpointHandler = handler;
  }

  @override
  Future<void> connect() async {
    connectCount++;
  }

  @override
  Future<void> disconnect() async {}

  void emitCheckpointChanged() => _checkpointHandler?.call(const [{}]);
}

class _FakeLocationRepository implements LocationRepository {
  _FakeLocationRepository(this.location);

  final DeviceLocation location;
  final StreamController<DeviceLocation> _positions =
      StreamController<DeviceLocation>.broadcast();
  int authorizedCallCount = 0;
  int permissionRequestCallCount = 0;

  @override
  Future<DeviceLocation> getCurrentPosition() async => location;

  @override
  Future<DeviceLocation?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  }) async {
    permissionRequestCallCount++;
    return location;
  }

  @override
  Future<DeviceLocation?> getCurrentPositionIfAuthorized({
    Duration timeout = const Duration(seconds: 3),
  }) async {
    authorizedCallCount++;
    return location;
  }

  @override
  Future<DeviceLocation?> getLastKnownPositionOrNull() async => location;

  @override
  Stream<DeviceLocation> watchPosition() => _positions.stream;

  void emit(DeviceLocation location) => _positions.add(location);

  Future<void> close() => _positions.close();
}

class _FakeMapRepository implements MapRepository {
  _FakeMapRepository({
    this.configuration,
    this.configurationFailure,
    required this.suggestions,
    required this.detail,
    this.searchHandler,
    this.checkpoints = const [],
    this.createdCheckpoint,
  });

  final MapConfiguration? configuration;
  final AppFailure? configurationFailure;
  final List<LocationSuggestion> suggestions;
  final LocationDetail detail;
  final Future<List<LocationSuggestion>> Function(String query)? searchHandler;
  final List<CheckpointModel> checkpoints;
  final CheckpointModel? createdCheckpoint;
  AppFailure? checkpointFailure;
  int searchCount = 0;

  @override
  Future<MapConfiguration> getConfiguration() async {
    if (configurationFailure case final failure?) throw failure;
    return configuration!;
  }

  @override
  Future<LocationDetail> getPlaceDetail(String refId) async => detail;

  @override
  Future<List<LocationSuggestion>> searchPlaces(String query) async {
    searchCount++;
    return searchHandler?.call(query) ?? suggestions;
  }

  @override
  Future<List<CheckpointModel>> getCheckpoints() async {
    if (checkpointFailure case final failure?) throw failure;
    return List.of(checkpoints);
  }

  @override
  Future<List<CheckpointModel>> getOwnedCheckpoints() async => const [];

  @override
  Future<CheckpointModel> createCheckpoint(CreateCheckpointInput input) async =>
      createdCheckpoint ?? (throw UnimplementedError());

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
