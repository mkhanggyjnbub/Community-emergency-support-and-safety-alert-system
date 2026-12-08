import 'dart:async';

import 'package:community_emergency_sos/data/repositories/map_repository.dart';
import 'package:community_emergency_sos/data/repositories/danger_alert_state_repository.dart';
import 'package:community_emergency_sos/data/repositories/location_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/checkpoint_model.dart';
import 'package:community_emergency_sos/models/device_location.dart';
import 'package:community_emergency_sos/models/dangerous_route_model.dart';
import 'package:community_emergency_sos/models/danger_zone_model.dart';
import 'package:community_emergency_sos/models/danger_alert_acknowledgement.dart';
import 'package:community_emergency_sos/models/location_model.dart';
import 'package:community_emergency_sos/models/map_directions_model.dart';
import 'package:community_emergency_sos/models/safety_verification_model.dart';
import 'package:community_emergency_sos/providers/map_provider.dart';
import 'package:community_emergency_sos/services/checkpoint_photo_service.dart';
import 'package:community_emergency_sos/services/signalr_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT092-14] ViewMap_InitializeSearchSelect_UpdatesLocationState": "[UT456-01] InitializeSearchSelectLocation_InitializeSearchSelect_UpdatesLocationState",
  "[UT118-89] ViewMap_EntersPublicHazards_AlertsEachType": "[UT464-05] StartCurrentLocationTracking_EntersPublicHazards_AlertsEachType",
  "[UT118-88] ViewMap_ReentersDangerArea_AlertsAgainAfterExit": "[UT464-04] StartCurrentLocationTracking_ReentersDangerArea_AlertsAgainAfterExit",
  "[UT118-90] ViewMap_SimultaneousHazards_QueuesByRisk": "[UT464-06] StartCurrentLocationTracking_SimultaneousHazards_QueuesByRisk",
  "[UT118-87] ViewMap_ExistingAcknowledgement_RestoresSuppression": "[UT452-01] AcknowledgeNearbyDangerAlert_ExistingAcknowledgement_RestoresSuppression",
  "[UT118-86] ViewMap_AcknowledgedRiskIncreases_Realerts": "[UT464-03] StartCurrentLocationTracking_AcknowledgedRiskIncreases_Realerts",
  "[UT092-16] ViewDirections_CurrentLocation_StartsAndRefreshesRoute": "[UT465-01] StartDirectionsTo_CurrentLocation_StartsAndRefreshesRoute",
  "[UT092-17] ViewDirections_SafeRouteAvailable_ExposesRiskWarnings": "[UT465-02] StartDirectionsTo_SafeRouteAvailable_ExposesRiskWarnings",
  "[UT136-80] ViewDirections_DangerousRoute_ResolvesPath": "[UT461-01] ResolveDangerousRoutePath_DangerousRoute_ResolvesPath",
  "[UT136-81] ViewDirections_CustomOrigin_UsesSelectedLocation": "[UT463-01] SelectDirectionsOrigin_CustomOrigin_UsesSelectedLocation",
  "[UT092-80] SearchLocation_OneCharacter_SkipsRepository": "[UT462-01] Search_OneCharacter_SkipsRepository",
  "[UT092-81] SearchLocation_OverlappingQueries_KeepsNewest": "[UT462-02] Search_OverlappingQueries_KeepsNewest",
  "[UT118-80] ViewMap_RepositoryFailure_ExposesError": "[UT455-01] Initialize_RepositoryFailure_ExposesError",
  "[UT118-81] ViewLocation_AuthorizedPosition_MeasuresCheckpointDistance": "[UT457-01] LocateCurrentPosition_AuthorizedPosition_MeasuresCheckpointDistance",
  "[UT118-82] ViewLocation_LastKnownPosition_FocusesQuickly": "[UT457-02] LocateCurrentPosition_LastKnownPosition_FocusesQuickly",
  "[UT104-80] ViewCheckpoints_RealtimeChange_RefreshesApprovedLayer": "[UT458-01] RefreshCheckpoints_RealtimeChange_RefreshesApprovedLayer",
  "[UT104-81] ViewCheckpoints_StaleRestAfterDelete_KeepsItemHidden": "[UT458-02] RefreshCheckpoints_StaleRestAfterDelete_KeepsItemHidden",
  "[UT105-80] ViewDangerousRoutes_RealtimeChange_RefreshesLayer": "[UT460-01] RefreshDangerousRoutes_RealtimeChange_RefreshesLayer",
  "[UT106-80] ViewDangerZones_RealtimeChange_RefreshesLayer": "[UT459-01] RefreshDangerZones_RealtimeChange_RefreshesLayer",
  "[UT104-82] ViewCheckpoints_RefreshFailure_ContinuesDisplayingData": "[UT458-03] RefreshCheckpoints_RefreshFailure_ContinuesDisplayingData",
  "[UT118-83] ViewMap_ExpiredOwnedItems_HidesExpiredLayers": "[UT455-02] Initialize_ExpiredOwnedItems_HidesExpiredLayers",
  "[UT118-84] ViewLocation_ContinuousTracking_TogglesCameraFollow": "[UT464-01] StartCurrentLocationTracking_ContinuousTracking_TogglesCameraFollow",
  "[UT118-85] ViewLocation_StartsTracking_RequestsPermission": "[UT464-02] StartCurrentLocationTracking_StartsTracking_RequestsPermission",
  "[UT104-83] CreateCheckpoint_SubmissionSaved_SelectsNewMarker": "[UT453-01] CreateCheckpoint_SubmissionSaved_SelectsNewMarker",
  "[UT105-81] CreateDangerousRoute_ExplicitPoints_SkipsLocationRequest": "[UT454-01] CreateDangerousRoute_ExplicitPoints_SkipsLocationRequest",
  "[UT133-80] VerifyMapSafety_NearbyCheckpoint_SavesAnswerOnce": "[UT466-01] SubmitSafetyVerification_NearbyCheckpoint_SavesAnswerOnce",
  "[UT133-81] VerifyMapSafety_ExistingVerification_RestoresRestriction": "[UT455-03] Initialize_ExistingVerification_RestoresRestriction"
};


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

  testWidgets(
    reportCaseTitle('[UT100-81] TrackSOS_RealtimeMovement_UpdatesMarkerAndDestination', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị vị trí SOS thay đổi qua SignalR.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh cập nhật cả điểm đánh dấu và điểm đến.
      final sosRepository = _SosLocationRepositoryMock();
      var requests = [_mapSos(10)];
      when(
        () => sosRepository.getVisibleActiveRequests(),
      ).thenAnswer((_) async => requests);
      final realtime = _FakeSignalRService();
      final locationRepository = _FakeLocationRepository(
        DeviceLocation(
          latitude: 9,
          longitude: 106,
          accuracy: 5,
          timestamp: DateTime.now(),
        ),
      );
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
        ),
        sosRepository: sosRepository,
        locationRepository: locationRepository,
        realtime: realtime,
      );
      await provider.startRealtime();
      await provider.refreshActiveSos();
      provider.startDirectionsTo(
        const LocationDetail(
          sosRequestId: 'sos-1',
          display: 'SOS',
          name: 'SOS',
          address: '',
          street: '',
          ward: '',
          district: '',
          city: '',
          latitude: 10,
          longitude: 106,
        ),
      );
      await tester.pump();
      requests = [_mapSos(10.2)];
      realtime.emitSosUpdated();
      await tester.pump();
      expect(provider.activeSosRequests.single.latitude, 10.2);
      expect(provider.directionsDestination?.latitude, 10.2);
      provider.dispose();
      await locationRepository.close();
    },
  );

  testWidgets(
    reportCaseTitle('[UT100-80] ViewSOS_PendingReadAndReset_RefreshesAndIgnoresOldSession', reportTitles),
    (tester) async {
      // Arrange: Chuẩn bị SignalR cập nhật trong khi đang tải và người dùng đổi phiên.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh tải thêm một lần và bỏ dữ liệu phiên cũ.
      final repository = _SosLocationRepositoryMock();
      final pending = Completer<List<ActiveSosMapItem>>();
      var calls = 0;
      when(() => repository.getVisibleActiveRequests()).thenAnswer((_) {
        calls++;
        return calls == 1 ? pending.future : Future.value([_mapSos(10.2)]);
      });
      final realtime = _FakeSignalRService();
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
        ),
        sosRepository: repository,
        realtime: realtime,
      );
      await provider.startRealtime();
      final firstRead = provider.refreshActiveSos();
      realtime.emitSosUpdated();
      pending.complete([_mapSos(10)]);
      await firstRead;
      await tester.pump();
      expect(calls, 2);
      expect(provider.activeSosRequests.single.latitude, 10.2);
      final oldSessionRead = Completer<List<ActiveSosMapItem>>();
      when(
        () => repository.getVisibleActiveRequests(),
      ).thenAnswer((_) => oldSessionRead.future);
      final read = provider.refreshActiveSos();
      provider.clearActiveSos();
      oldSessionRead.complete([_mapSos(10)]);
      await read;
      expect(provider.activeSosRequests, isEmpty);
      provider.dispose();
    },
  );

  // Mục đích: mở bản đồ, tìm kiếm và chọn địa điểm theo đúng trạng thái hiển thị.
  test(
    reportCaseTitle('[UT092-14] ViewMap_InitializeSearchSelect_UpdatesLocationState', reportTitles),
    () async {
      // Arrange: Repository giả lập có cấu hình bản đồ, gợi ý và chi tiết địa điểm.
      final repository = _FakeMapRepository(
        configuration: configuration,
        suggestions: const [suggestion],
        detail: detail,
      );
      final provider = MapProvider(repository);

      // Act: Khởi tạo bản đồ, tìm và chọn một vị trí.
      await provider.initialize();
      await provider.search('FPT');
      await provider.selectLocation(provider.suggestions.single);

      // Assert: Bản đồ sẵn sàng, tìm kiếm thành công và vị trí được chọn.
      expect(provider.viewStatus, MapViewStatus.ready);
      expect(provider.searchStatus, MapSearchStatus.success);
      expect(provider.selectedLocation?.name, 'FPT Shop');
      expect(provider.suggestions, isEmpty);
    },
  );

  test(reportCaseTitle('[UT118-89] ViewMap_EntersPublicHazards_AlertsEachType', reportTitles), () async {
    // Arrange: Chuẩn bị đi qua ba loại nguy hiểm công khai.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh hiển thị cảnh báo đúng từng loại.
    final expiresAt = DateTime.now().toUtc().add(const Duration(hours: 1));
    final locationRepository = _FakeLocationRepository(
      DeviceLocation(
        latitude: 10,
        longitude: 106,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      checkpoints: [
        CheckpointModel(
          id: 'checkpoint-1',
          name: 'Flooded checkpoint',
          latitude: 10,
          longitude: 106,
          riskLevel: 'high',
          status: 'approved',
          visibility: 'public',
          createdAt: DateTime.now().toUtc(),
          expiresAt: expiresAt,
        ),
      ],
      dangerousRoutes: [
        DangerousRouteModel(
          id: 'route-1',
          name: 'Unsafe road',
          startLatitude: 10.002,
          startLongitude: 106,
          endLatitude: 10.002,
          endLongitude: 106.001,
          riskLevel: 'critical',
          status: 'approved',
          visibility: 'public',
          createdAt: DateTime.now().toUtc(),
          expiresAt: expiresAt,
        ),
      ],
      dangerZones: [
        DangerZoneModel(
          id: 'zone-1',
          name: 'Landslide area',
          boundary: const [
            DangerZonePoint(latitude: 10.0038, longitude: 105.9998),
            DangerZonePoint(latitude: 10.0038, longitude: 106.0002),
            DangerZonePoint(latitude: 10.0042, longitude: 106.0002),
            DangerZonePoint(latitude: 10.0042, longitude: 105.9998),
            DangerZonePoint(latitude: 10.0038, longitude: 105.9998),
          ],
          riskLevel: 'high',
          status: 'approved',
          updatedAt: DateTime.now().toUtc(),
          expiresAt: expiresAt,
        ),
      ],
    );
    final provider = MapProvider(
      repository,
      locationRepository: locationRepository,
    );
    addTearDown(provider.dispose);
    addTearDown(locationRepository.close);

    await provider.initialize();
    await provider.startCurrentLocationTracking();
    expect(provider.nearbyDangerAlert?.targetType, 'checkpoint');
    await provider.acknowledgeNearbyDangerAlert('checkpoint:checkpoint-1');

    locationRepository.emit(
      DeviceLocation(
        latitude: 10.002,
        longitude: 106.0005,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    await Future<void>.delayed(Duration.zero);
    expect(provider.nearbyDangerAlert?.targetType, 'dangerous_route');
    await provider.acknowledgeNearbyDangerAlert('dangerous_route:route-1');

    locationRepository.emit(
      DeviceLocation(
        latitude: 10.004,
        longitude: 106,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    await Future<void>.delayed(Duration.zero);
    expect(provider.nearbyDangerAlert?.targetType, 'danger_zone');
  });

  test(reportCaseTitle('[UT118-88] ViewMap_ReentersDangerArea_AlertsAgainAfterExit', reportTitles), () async {
    // Arrange: Chuẩn bị người dùng rời rồi quay lại vùng nguy hiểm.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh chỉ báo lại khi đã rời vùng và quay lại.
    final locationRepository = _FakeLocationRepository(
      DeviceLocation(
        latitude: 10,
        longitude: 106,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      checkpoints: [
        CheckpointModel(
          id: 'checkpoint-1',
          name: 'Flooded checkpoint',
          latitude: 10,
          longitude: 106,
          riskLevel: 'high',
          status: 'approved',
          visibility: 'public',
          createdAt: DateTime.now().toUtc(),
          expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
        ),
      ],
    );
    final provider = MapProvider(
      repository,
      locationRepository: locationRepository,
    );
    addTearDown(provider.dispose);
    addTearDown(locationRepository.close);

    await provider.initialize();
    await provider.startCurrentLocationTracking();
    expect(provider.nearbyDangerAlert, isNotNull);
    await provider.acknowledgeNearbyDangerAlert('checkpoint:checkpoint-1');

    locationRepository.emit(locationRepository.location);
    await Future<void>.delayed(Duration.zero);
    expect(provider.nearbyDangerAlert, isNull);

    locationRepository.emit(
      DeviceLocation(
        latitude: 10.002,
        longitude: 106,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    await Future<void>.delayed(Duration.zero);
    locationRepository.emit(
      DeviceLocation(
        latitude: 10.002,
        longitude: 106,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    await Future<void>.delayed(Duration.zero);
    locationRepository.emit(locationRepository.location);
    await Future<void>.delayed(Duration.zero);
    expect(provider.nearbyDangerAlert?.targetId, 'checkpoint-1');
  });

  test(reportCaseTitle('[UT118-90] ViewMap_SimultaneousHazards_QueuesByRisk', reportTitles), () async {
    // Arrange: Chuẩn bị nhiều nguy hiểm xuất hiện cùng lúc.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh xếp hàng theo mức độ và không bỏ cảnh báo còn lại.
    final expiresAt = DateTime.now().toUtc().add(const Duration(hours: 1));
    final locationRepository = _FakeLocationRepository(
      DeviceLocation(
        latitude: 10,
        longitude: 106,
        accuracy: 5,
        timestamp: DateTime.now().toUtc(),
      ),
    );
    final provider = MapProvider(
      _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        checkpoints: [
          CheckpointModel(
            id: 'checkpoint-1',
            name: 'Flooded checkpoint',
            latitude: 10,
            longitude: 106,
            riskLevel: 'high',
            status: 'approved',
            visibility: 'public',
            createdAt: DateTime.now().toUtc(),
            expiresAt: expiresAt,
          ),
        ],
        dangerZones: [
          DangerZoneModel(
            id: 'zone-1',
            name: 'Critical zone',
            boundary: const [
              DangerZonePoint(latitude: 9.999, longitude: 105.999),
              DangerZonePoint(latitude: 9.999, longitude: 106.001),
              DangerZonePoint(latitude: 10.001, longitude: 106.001),
              DangerZonePoint(latitude: 10.001, longitude: 105.999),
              DangerZonePoint(latitude: 9.999, longitude: 105.999),
            ],
            riskLevel: 'critical',
            status: 'approved',
            updatedAt: DateTime.now().toUtc(),
            expiresAt: expiresAt,
          ),
        ],
      ),
      locationRepository: locationRepository,
    );
    addTearDown(provider.dispose);
    addTearDown(locationRepository.close);

    await provider.initialize();
    await provider.startCurrentLocationTracking();
    expect(provider.nearbyDangerAlert?.key, 'danger_zone:zone-1');

    await provider.acknowledgeNearbyDangerAlert('danger_zone:zone-1');

    expect(provider.nearbyDangerAlert?.key, 'checkpoint:checkpoint-1');
  });

  test(
    reportCaseTitle('[UT118-87] ViewMap_ExistingAcknowledgement_RestoresSuppression', reportTitles),
    () async {
      // Arrange: Chuẩn bị người dùng đăng nhập lại sau khi xác nhận cảnh báo.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh khôi phục xác nhận và không cảnh báo lặp.
      final locationRepository = _FakeLocationRepository(
        DeviceLocation(
          latitude: 10,
          longitude: 106,
          accuracy: 5,
          timestamp: DateTime.now().toUtc(),
        ),
      );
      final alertStates = _FakeDangerAlertStateRepository();
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
          checkpoints: [
            CheckpointModel(
              id: 'checkpoint-1',
              name: 'Flooded checkpoint',
              latitude: 10,
              longitude: 106,
              riskLevel: 'high',
              status: 'approved',
              visibility: 'public',
              createdAt: DateTime.now().toUtc(),
              expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
            ),
          ],
        ),
        locationRepository: locationRepository,
        dangerAlertStateRepository: alertStates,
      );
      addTearDown(provider.dispose);
      addTearDown(locationRepository.close);

      await provider.resetForAccount(userId: 'user-1');
      await provider.initialize();
      await provider.startCurrentLocationTracking();
      expect(provider.nearbyDangerAlert, isNotNull);
      await provider.acknowledgeNearbyDangerAlert('checkpoint:checkpoint-1');

      await provider.resetForAccount(userId: 'user-1');
      await provider.initialize();
      locationRepository.emit(locationRepository.location);
      await Future<void>.delayed(Duration.zero);

      expect(provider.nearbyDangerAlert, isNull);
      expect(alertStates.savedFor('user-1'), hasLength(1));
    },
  );

  test(reportCaseTitle('[UT118-86] ViewMap_AcknowledgedRiskIncreases_Realerts', reportTitles), () async {
    // Arrange: Chuẩn bị nguy cơ đã xác nhận tăng lên mức nghiêm trọng.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh hiển thị cảnh báo mới.
    final location = DeviceLocation(
      latitude: 10,
      longitude: 106,
      accuracy: 5,
      timestamp: DateTime.now().toUtc(),
    );
    final alertStates = _FakeDangerAlertStateRepository();
    await alertStates.saveAcknowledgement(
      'user-1',
      DangerAlertAcknowledgement(
        targetType: 'checkpoint',
        targetId: 'checkpoint-1',
        riskLevel: 'medium',
        acknowledgedAt: DateTime.now().toUtc(),
      ),
    );
    final locationRepository = _FakeLocationRepository(location);
    final provider = MapProvider(
      _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        checkpoints: [
          CheckpointModel(
            id: 'checkpoint-1',
            name: 'Escalated checkpoint',
            latitude: 10,
            longitude: 106,
            riskLevel: 'critical',
            status: 'approved',
            visibility: 'public',
            createdAt: DateTime.now().toUtc(),
            expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
          ),
        ],
      ),
      locationRepository: locationRepository,
      dangerAlertStateRepository: alertStates,
    );
    addTearDown(provider.dispose);
    addTearDown(locationRepository.close);

    await provider.resetForAccount(userId: 'user-1');
    await provider.initialize();
    await provider.startCurrentLocationTracking();

    expect(provider.nearbyDangerAlert?.riskLevel, 'critical');
  });

  // Mục đích: tự tạo chỉ đường từ vị trí hiện tại và cập nhật khi di chuyển đáng kể.
  test(
    reportCaseTitle('[UT092-16] ViewDirections_CurrentLocation_StartsAndRefreshesRoute', reportTitles),
    () async {
      // Arrange: Vị trí hiện tại và repository chỉ đường giả lập.
      final current = DeviceLocation(
        latitude: 21.0,
        longitude: 105.7,
        accuracy: 5,
        timestamp: DateTime.utc(2026, 11, 1, 9),
      );
      final locationRepository = _FakeLocationRepository(current);
      final directions = _FakeDirectionsRepository(
        MapDirectionsPlan(
          coordinates: const [
            RouteCoordinate(latitude: 21.0, longitude: 105.7),
            RouteCoordinate(latitude: 21.0285, longitude: 105.7827),
          ],
          distanceMeters: 1500,
          durationSeconds: 600,
          estimatedArrivalAt: DateTime.utc(2026, 11, 1, 9, 30),
          steps: const [
            MapDirectionStep(
              instruction: 'Turn right',
              roadName: 'Example road',
              distanceMeters: 500,
              durationSeconds: 120,
            ),
          ],
        ),
      );
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
        ),
        locationRepository: locationRepository,
        directionsRepository: directions,
      );

      // Act: Bắt đầu chỉ đường tới địa điểm đã chọn.
      provider.startDirectionsTo(detail);
      await Future<void>.delayed(const Duration(milliseconds: 10));

      // Assert: Tuyến được tạo một lần, cập nhật khi di chuyển và bỏ qua dao động nhỏ.
      expect(provider.directionsStatus, MapDirectionsStatus.success);
      expect(provider.directionsPlan?.durationSeconds, 600);
      expect(directions.lastOrigin?.latitude, 21.0);
      expect(directions.lastDestination?.latitude, detail.latitude);
      expect(provider.directionsOriginLabel, 'Your location');
      expect(provider.directionsDestinationLabel, detail.name);
      expect(directions.callCount, 1);

      locationRepository.emit(
        DeviceLocation(
          latitude: 21.0003,
          longitude: 105.7,
          accuracy: 5,
          timestamp: DateTime.utc(2026, 11, 1, 9, 0, 5),
        ),
      );
      await Future<void>.delayed(const Duration(milliseconds: 10));

      expect(directions.callCount, 2);
      expect(directions.lastOrigin?.latitude, 21.0003);

      locationRepository.emit(
        DeviceLocation(
          latitude: 21.00031,
          longitude: 105.7,
          accuracy: 5,
          timestamp: DateTime.utc(2026, 11, 1, 9, 0, 6),
        ),
      );
      await Future<void>.delayed(const Duration(milliseconds: 10));

      expect(directions.callCount, 2);
    },
  );

  // Mục đích: ưu tiên tuyến an toàn và hiển thị cảnh báo rủi ro của tuyến.
  test(
    reportCaseTitle('[UT092-17] ViewDirections_SafeRouteAvailable_ExposesRiskWarnings', reportTitles),
    () async {
      // Arrange: Repository tuyến thường và tuyến an toàn với cảnh báo vùng nguy hiểm.
      final current = DeviceLocation(
        latitude: 21.0,
        longitude: 105.7,
        accuracy: 5,
        timestamp: DateTime.utc(2026, 11, 1, 9),
      );
      final locationRepository = _FakeLocationRepository(current);
      final fallback = _FakeDirectionsRepository(
        MapDirectionsPlan(
          coordinates: const [
            RouteCoordinate(latitude: 21.0, longitude: 105.7),
            RouteCoordinate(latitude: 21.0285, longitude: 105.7827),
          ],
          distanceMeters: 1500,
          durationSeconds: 600,
          estimatedArrivalAt: DateTime.utc(2026, 11, 1, 9, 30),
          steps: const [],
        ),
      );
      final safe = _FakeSafeDirectionsRepository(
        MapDirectionsPlan(
          coordinates: const [
            RouteCoordinate(latitude: 21.0, longitude: 105.7),
            RouteCoordinate(latitude: 21.0285, longitude: 105.7827),
          ],
          distanceMeters: 1700,
          durationSeconds: 660,
          estimatedArrivalAt: DateTime.utc(2026, 11, 1, 9, 31),
          steps: const [],
          riskAssessment: const MapRouteRiskAssessment(
            score: 42,
            level: 'high',
            warnings: [
              MapRouteRiskWarning(
                type: 'danger_zone',
                targetId: 'zone-1',
                name: 'Flooded area',
                severity: 'high',
                message: 'The route overlaps this danger zone.',
              ),
            ],
          ),
        ),
      );
      final provider = MapProvider(
        _FakeMapRepository(
          configuration: configuration,
          suggestions: const [],
          detail: detail,
        ),
        locationRepository: locationRepository,
        directionsRepository: fallback,
        safeDirectionsRepository: safe,
      );
      addTearDown(provider.dispose);

      // Act: Yêu cầu chỉ đường tới địa điểm đã chọn.
      provider.startDirectionsTo(detail);
      await Future<void>.delayed(const Duration(milliseconds: 10));

      // Assert: Chỉ tuyến an toàn được gọi và điểm rủi ro/cảnh báo được giữ.
      expect(safe.callCount, 1);
      expect(fallback.callCount, 0);
      expect(provider.directionsPlan?.riskAssessment?.score, 42);
      expect(
        provider.directionsPlan?.riskAssessment?.warnings.single.type,
        'danger_zone',
      );
    },
  );

  test(reportCaseTitle('[UT136-80] ViewDirections_DangerousRoute_ResolvesPath', reportTitles), () async {
    // Arrange: Chuẩn bị hai điểm đầu cuối của tuyến.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh trả đúng hình học từ kho chỉ đường.
    final directions = _FakeDirectionsRepository(
      MapDirectionsPlan(
        coordinates: const [
          RouteCoordinate(latitude: 10.03, longitude: 105.78),
          RouteCoordinate(latitude: 10.04, longitude: 105.79),
        ],
        distanceMeters: 1500,
        durationSeconds: 600,
        estimatedArrivalAt: DateTime.utc(2026, 11, 1, 9, 30),
        steps: const [],
      ),
    );
    final provider = MapProvider(
      _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
      ),
      directionsRepository: directions,
    );
    addTearDown(provider.dispose);

    final path = await provider.resolveDangerousRoutePath(
      startLatitude: 10.03,
      startLongitude: 105.78,
      endLatitude: 10.04,
      endLongitude: 105.79,
    );

    expect(path, hasLength(2));
    expect(path?.last.latitude, 10.04);
    expect(directions.callCount, 1);
    expect(directions.lastOrigin?.longitude, 105.78);
  });

  test(reportCaseTitle('[UT136-81] ViewDirections_CustomOrigin_UsesSelectedLocation', reportTitles), () async {
    // Arrange: Chuẩn bị chọn điểm xuất phát từ kết quả tìm kiếm.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh giữ đúng điểm đến và cập nhật điểm đi.
    const destination = LocationDetail(
      display: 'Destination, Ha Noi',
      name: 'Destination',
      address: 'Ha Noi',
      street: '',
      ward: '',
      district: '',
      city: 'Ha Noi',
      latitude: 20.9,
      longitude: 105.8,
    );
    final directions = _FakeDirectionsRepository(
      MapDirectionsPlan(
        coordinates: const [
          RouteCoordinate(latitude: 21.0285, longitude: 105.7827),
          RouteCoordinate(latitude: 20.9, longitude: 105.8),
        ],
        distanceMeters: 1000,
        durationSeconds: 300,
        estimatedArrivalAt: DateTime.utc(2026, 11, 1, 9, 30),
        steps: const [],
      ),
    );
    final provider = MapProvider(
      _FakeMapRepository(
        configuration: configuration,
        suggestions: const [suggestion],
        detail: detail,
      ),
      locationRepository: _FakeLocationRepository(
        DeviceLocation(
          latitude: 21,
          longitude: 105.7,
          accuracy: 5,
          timestamp: DateTime.utc(2026, 11, 1),
        ),
      ),
      directionsRepository: directions,
    );

    provider.startDirectionsTo(destination);
    await Future<void>.delayed(const Duration(milliseconds: 10));
    await provider.searchDirectionsOrigins('FPT');
    final selected = await provider.selectDirectionsOrigin(
      provider.directionsOriginSuggestions.single,
    );
    await Future<void>.delayed(const Duration(milliseconds: 10));

    expect(selected, isTrue);
    expect(provider.directionsOriginLabel, detail.name);
    expect(provider.directionsOrigin?.latitude, detail.latitude);
    expect(provider.directionsDestination?.latitude, destination.latitude);
    expect(provider.directionsDestinationLabel, destination.name);
  });

  test(reportCaseTitle('[UT092-80] SearchLocation_OneCharacter_SkipsRepository', reportTitles), () async {
    // Arrange: Chuẩn bị từ khóa chỉ có một ký tự.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh báo lỗi độ dài và không truy vấn.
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

  test(reportCaseTitle('[UT092-81] SearchLocation_OverlappingQueries_KeepsNewest', reportTitles), () async {
    // Arrange: Chuẩn bị hai yêu cầu tìm kiếm phản hồi ngược thứ tự.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh chỉ giữ kết quả của yêu cầu mới nhất.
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

  test(reportCaseTitle('[UT118-80] ViewMap_RepositoryFailure_ExposesError', reportTitles), () async {
    // Arrange: Chuẩn bị kho bản đồ trả lỗi.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh hiển thị đúng trạng thái và thông báo lỗi.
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
    reportCaseTitle('[UT118-81] ViewLocation_AuthorizedPosition_MeasuresCheckpointDistance', reportTitles),
    () async {
      // Arrange: Chuẩn bị đã có quyền vị trí và hai tọa độ khác nhau.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh tính đúng khoảng cách mà không hỏi lại quyền.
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

  test(reportCaseTitle('[UT118-82] ViewLocation_LastKnownPosition_FocusesQuickly', reportTitles), () async {
    // Arrange: Chuẩn bị đã có vị trí gần nhất.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh dùng vị trí lưu sẵn để lấy tiêu điểm.
    final location = DeviceLocation(
      latitude: 10.7769,
      longitude: 106.7009,
      accuracy: 12,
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
    addTearDown(provider.dispose);
    addTearDown(locationRepository.close);

    final result = await provider.locateCurrentPosition(
      requestPermissionIfDenied: true,
      preferLastKnownPosition: true,
    );

    expect(result, same(location));
    expect(locationRepository.lastKnownCallCount, 1);
    expect(locationRepository.permissionRequestCallCount, 0);
    expect(locationRepository.authorizedCallCount, 0);
  });

  test(
    reportCaseTitle('[UT104-80] ViewCheckpoints_RealtimeChange_RefreshesApprovedLayer', reportTitles),
    () async {
      // Arrange: Chuẩn bị SignalR báo thay đổi checkpoint.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh tải lại danh sách checkpoint đã duyệt.
      final checkpoints = <CheckpointModel>[
        CheckpointModel(
          id: 'checkpoint-1',
          name: 'First checkpoint',
          latitude: 10.77,
          longitude: 106.70,
          riskLevel: 'low',
          status: 'approved',
          createdAt: DateTime.utc(2026, 10, 9),
          expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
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
            expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
          ),
        );

      realtime.emitCheckpointChanged();
      await Future<void>.delayed(Duration.zero);

      expect(provider.checkpoints.single.id, 'checkpoint-2');
      expect(realtime.connectCount, 1);
    },
  );

  test(
    reportCaseTitle('[UT104-81] ViewCheckpoints_StaleRestAfterDelete_KeepsItemHidden', reportTitles),
    () async {
      // Arrange: Chuẩn bị checkpoint bị xóa qua SignalR nhưng REST còn dữ liệu cũ.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh không hiển thị lại checkpoint đã xóa.
      final checkpoint = CheckpointModel(
        id: 'checkpoint-1',
        name: 'Deleted checkpoint',
        latitude: 10.77,
        longitude: 106.70,
        riskLevel: 'high',
        status: 'approved',
        createdAt: DateTime.utc(2026, 10, 30),
      );
      final repository = _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        checkpoints: [checkpoint],
      );
      final realtime = _FakeSignalRService();
      final provider = MapProvider(repository, realtime: realtime);
      addTearDown(provider.dispose);

      await provider.initialize();
      provider.selectCheckpoint(checkpoint);

      realtime.emitCheckpointDeleted(checkpoint.id);
      await Future<void>.delayed(Duration.zero);

      expect(provider.checkpoints, isEmpty);
      expect(provider.selectedCheckpoint, isNull);
    },
  );

  test(
    reportCaseTitle('[UT105-80] ViewDangerousRoutes_RealtimeChange_RefreshesLayer', reportTitles),
    () async {
      // Arrange: Chuẩn bị SignalR báo thay đổi tuyến nguy hiểm.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh hiển thị tuyến mới nhận được.
      final routes = <DangerousRouteModel>[
        DangerousRouteModel(
          id: 'route-1',
          name: 'Old route',
          startLatitude: 10,
          startLongitude: 106,
          endLatitude: 10.1,
          endLongitude: 106.1,
          riskLevel: 'high',
          status: 'approved',
          createdAt: DateTime.utc(2026, 10, 27),
          expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
        ),
      ];
      final repository = _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        dangerousRoutes: routes,
      );
      final realtime = _FakeSignalRService();
      final provider = MapProvider(repository, realtime: realtime);
      addTearDown(provider.dispose);

      await provider.initialize();
      routes
        ..clear()
        ..add(
          DangerousRouteModel(
            id: 'route-2',
            name: 'New route',
            startLatitude: 11,
            startLongitude: 107,
            endLatitude: 11.1,
            endLongitude: 107.1,
            riskLevel: 'critical',
            status: 'approved',
            createdAt: DateTime.utc(2026, 10, 27, 1),
            expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
          ),
        );

      realtime.emitDangerousRouteChanged();
      await Future<void>.delayed(Duration.zero);

      expect(provider.dangerousRoutes.single.id, 'route-2');
    },
  );

  test(reportCaseTitle('[UT106-80] ViewDangerZones_RealtimeChange_RefreshesLayer', reportTitles), () async {
    // Arrange: Chuẩn bị SignalR báo thay đổi vùng nguy hiểm.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh hiển thị vùng đã cập nhật.
    final zones = <DangerZoneModel>[
      DangerZoneModel(
        id: 'zone-1',
        name: 'Old flood zone',
        boundary: const [
          DangerZonePoint(latitude: 10, longitude: 106),
          DangerZonePoint(latitude: 10, longitude: 106.1),
          DangerZonePoint(latitude: 10.1, longitude: 106),
          DangerZonePoint(latitude: 10, longitude: 106),
        ],
        riskLevel: 'high',
        status: 'approved',
        updatedAt: DateTime.utc(2026, 10, 27),
        expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
      ),
    ];
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      dangerZones: zones,
    );
    final realtime = _FakeSignalRService();
    final provider = MapProvider(repository, realtime: realtime);
    addTearDown(provider.dispose);

    await provider.initialize();
    zones
      ..clear()
      ..add(
        DangerZoneModel(
          id: 'zone-2',
          name: 'New flood zone',
          boundary: const [
            DangerZonePoint(latitude: 11, longitude: 107),
            DangerZonePoint(latitude: 11, longitude: 107.1),
            DangerZonePoint(latitude: 11.1, longitude: 107),
            DangerZonePoint(latitude: 11, longitude: 107),
          ],
          riskLevel: 'critical',
          status: 'approved',
          updatedAt: DateTime.utc(2026, 10, 27, 1),
          expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
        ),
      );

    realtime.emitDangerZoneChanged();
    await Future<void>.delayed(Duration.zero);

    expect(provider.dangerZones.single.id, 'zone-2');
  });

  test(
    reportCaseTitle('[UT104-82] ViewCheckpoints_RefreshFailure_ContinuesDisplayingData', reportTitles),
    () async {
      // Arrange: Chuẩn bị lỗi API sau khi bản đồ đã tải checkpoint.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh giữ danh sách đang có và báo lỗi tải lại.
      final checkpoint = CheckpointModel(
        id: 'checkpoint-1',
        name: 'Loaded checkpoint',
        latitude: 10.77,
        longitude: 106.70,
        riskLevel: 'low',
        status: 'approved',
        createdAt: DateTime.utc(2026, 10, 9),
        expiresAt: DateTime.now().toUtc().add(const Duration(hours: 1)),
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
    },
  );

  test(reportCaseTitle('[UT118-83] ViewMap_ExpiredOwnedItems_HidesExpiredLayers', reportTitles), () async {
    // Arrange: Chuẩn bị bản đồ có đối tượng hết hạn và checkpoint không hết hạn.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh ẩn đối tượng hết hạn và giữ checkpoint vô thời hạn.
    final expiredAt = DateTime.now().toUtc().subtract(
      const Duration(minutes: 1),
    );
    final expiredCheckpoint = CheckpointModel(
      id: 'expired-checkpoint',
      name: 'Expired checkpoint',
      latitude: 10.77,
      longitude: 106.70,
      riskLevel: 'high',
      status: 'approved',
      createdAt: expiredAt.subtract(const Duration(hours: 1)),
      expiresAt: expiredAt,
    );
    final publicCheckpointWithoutExpiry = CheckpointModel(
      id: 'public-checkpoint-without-expiry',
      name: 'Indefinite public checkpoint',
      latitude: 10.77,
      longitude: 106.70,
      riskLevel: 'high',
      status: 'approved',
      createdAt: expiredAt.subtract(const Duration(hours: 1)),
    );
    final expiredRoute = DangerousRouteModel(
      id: 'expired-route',
      name: 'Expired route',
      description: null,
      startLatitude: 10.77,
      startLongitude: 106.70,
      endLatitude: 10.78,
      endLongitude: 106.71,
      pathCoordinates: const [],
      riskLevel: 'high',
      status: 'approved',
      createdAt: expiredAt.subtract(const Duration(hours: 1)),
      expiresAt: expiredAt,
    );
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      ownedCheckpoints: [expiredCheckpoint, publicCheckpointWithoutExpiry],
      ownedDangerousRoutes: [expiredRoute],
    );
    final provider = MapProvider(repository);
    addTearDown(provider.dispose);

    await provider.initialize();

    expect(provider.checkpoints, [same(publicCheckpointWithoutExpiry)]);
    expect(provider.dangerousRoutes, isEmpty);
  });

  test(
    reportCaseTitle('[UT118-84] ViewLocation_ContinuousTracking_TogglesCameraFollow', reportTitles),
    () async {
      // Arrange: Chuẩn bị bật theo dõi vị trí liên tục.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh cập nhật tọa độ khi di chuyển và cho tắt bám camera.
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

  test(reportCaseTitle('[UT118-85] ViewLocation_StartsTracking_RequestsPermission', reportTitles), () async {
    // Arrange: Chuẩn bị bắt đầu theo dõi chưa có tọa độ.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh xin quyền rồi cập nhật đúng vị trí trả về.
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

  test(
    reportCaseTitle('[UT104-83] CreateCheckpoint_SubmissionSaved_SelectsNewMarker', reportTitles),
    () async {
      // Arrange: Chuẩn bị gửi checkpoint thành công.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh hiển thị và chọn checkpoint vừa tạo.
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
    },
  );

  test(
    reportCaseTitle('[UT105-81] CreateDangerousRoute_ExplicitPoints_SkipsLocationRequest', reportTitles),
    () async {
      // Arrange: Chuẩn bị người dùng đã chọn hai tọa độ.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh lưu tuyến và không xin quyền vị trí.
      final created = DangerousRouteModel(
        id: 'pending-route',
        name: 'Flooded road',
        startLatitude: 10,
        startLongitude: 106,
        endLatitude: 21,
        endLongitude: 105,
        riskLevel: 'high',
        status: 'pending',
        createdAt: DateTime.utc(2026, 10, 27),
      );
      final locationRepository = _FakeLocationRepository(
        DeviceLocation(
          latitude: 0,
          longitude: 0,
          accuracy: 5,
          timestamp: DateTime.utc(2026, 10, 27),
        ),
      );
      final repository = _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        createdDangerousRoute: created,
      );
      final provider = MapProvider(
        repository,
        locationRepository: locationRepository,
        photoService: _FakeCheckpointPhotoService(),
      );
      addTearDown(provider.dispose);
      addTearDown(locationRepository.close);

      final result = await provider.createDangerousRoute(
        name: created.name,
        description: '',
        riskLevel: created.riskLevel,
        startLatitude: created.startLatitude,
        startLongitude: created.startLongitude,
        endLatitude: created.endLatitude,
        endLongitude: created.endLongitude,
      );

      expect(result, isTrue);
      expect(locationRepository.authorizedCallCount, 0);
      expect(locationRepository.permissionRequestCallCount, 0);
      expect(provider.dangerousRoutes, [same(created)]);
      expect(provider.selectedDangerousRoute, same(created));
    },
  );

  test(reportCaseTitle('[UT133-80] VerifyMapSafety_NearbyCheckpoint_SavesAnswerOnce', reportTitles), () async {
    // Arrange: Chuẩn bị người dùng đứng gần checkpoint và chọn an toàn.
    // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
    // Assert: Xác minh gửi đúng đối tượng và không cho gửi trùng.
    final repository = _FakeMapRepository(
      configuration: configuration,
      suggestions: const [],
      detail: detail,
      safetyVerificationResult: const SafetyVerificationResult(
        id: 'verification-1',
        targetType: 'checkpoint',
        targetId: 'checkpoint-1',
        answer: 'safe',
        dangerousCount: 0,
        safeCount: 1,
        unknownCount: 0,
        assessment: 'inconclusive',
        targetArchived: false,
      ),
    );
    final provider = MapProvider(repository);
    final location = DeviceLocation(
      latitude: 10.7,
      longitude: 106.7,
      accuracy: 5,
      timestamp: DateTime.utc(2026, 10, 28),
    );

    final result = await provider.submitSafetyVerification(
      targetType: 'checkpoint',
      targetId: 'checkpoint-1',
      answer: SafetyVerificationAnswer.safe,
      location: location,
    );

    expect(result?.id, 'verification-1');
    expect(repository.lastVerificationTargetId, 'checkpoint-1');
    expect(repository.lastVerificationAnswer, SafetyVerificationAnswer.safe);
    expect(
      provider.canSubmitSafetyVerification('checkpoint', 'checkpoint-1'),
      isFalse,
    );
  });

  test(
    reportCaseTitle('[UT133-81] VerifyMapSafety_ExistingVerification_RestoresRestriction', reportTitles),
    () async {
      // Arrange: Chuẩn bị tài khoản đã xác minh một tuyến.
      // Act: Thực hiện lời gọi hoặc thao tác đang kiểm thử.
      // Assert: Xác minh khôi phục hạn chế đúng tuyến.
      final repository = _FakeMapRepository(
        configuration: configuration,
        suggestions: const [],
        detail: detail,
        submittedSafetyVerifications: const [
          SafetyVerificationTarget(
            targetType: 'dangerous_route',
            targetId: 'route-1',
          ),
        ],
      );
      final provider = MapProvider(repository);

      await provider.initialize();

      expect(
        provider.canSubmitSafetyVerification('dangerous_route', 'route-1'),
        isFalse,
      );
      expect(
        provider.canSubmitSafetyVerification('dangerous_route', 'route-2'),
        isTrue,
      );
    },
  );
}

class _FakeCheckpointPhotoService extends CheckpointPhotoService {
  @override
  Future<String?> capture() async => 'checkpoint.jpg';
}

class _FakeSignalRService extends SignalRService {
  RealtimeHandler? _sosHandler;
  @override
  void onSosStatus(RealtimeHandler handler) => _sosHandler = handler;
  @override
  void onRescueUpdate(RealtimeHandler handler) {}
  void emitSosUpdated() => _sosHandler?.call(const [
    {'sosRequestId': 'sos-1'},
  ]);

  RealtimeHandler? _checkpointHandler;
  RealtimeHandler? _dangerousRouteHandler;
  RealtimeHandler? _dangerZoneHandler;
  int connectCount = 0;

  @override
  void onCheckpointChanged(RealtimeHandler handler) {
    _checkpointHandler = handler;
  }

  @override
  void onDangerousRouteChanged(RealtimeHandler handler) {
    _dangerousRouteHandler = handler;
  }

  @override
  void onDangerZoneChanged(RealtimeHandler handler) {
    _dangerZoneHandler = handler;
  }

  @override
  Future<void> connect() async {
    connectCount++;
  }

  @override
  Future<void> disconnect() async {}

  void emitCheckpointChanged() => _checkpointHandler?.call(const [{}]);

  void emitCheckpointDeleted(String checkpointId) => _checkpointHandler?.call([
    {'checkpointId': checkpointId, 'changeType': 'deleted'},
  ]);

  void emitDangerousRouteChanged() => _dangerousRouteHandler?.call(const [{}]);

  void emitDangerZoneChanged() => _dangerZoneHandler?.call(const [{}]);
}

class _FakeLocationRepository implements LocationRepository {
  _FakeLocationRepository(this.location);

  final DeviceLocation location;
  final StreamController<DeviceLocation> _positions =
      StreamController<DeviceLocation>.broadcast();
  int authorizedCallCount = 0;
  int permissionRequestCallCount = 0;
  int lastKnownCallCount = 0;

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
  Future<DeviceLocation?> getLastKnownPositionOrNull() async {
    lastKnownCallCount++;
    return location;
  }

  @override
  Stream<DeviceLocation> watchPosition() => _positions.stream;

  void emit(DeviceLocation location) => _positions.add(location);

  Future<void> close() => _positions.close();
}

class _FakeDangerAlertStateRepository implements DangerAlertStateRepository {
  final Map<String, Map<String, DangerAlertAcknowledgement>> _states = {};

  List<DangerAlertAcknowledgement> savedFor(String ownerUserId) =>
      _states[ownerUserId]?.values.toList(growable: false) ?? const [];

  @override
  Future<List<DangerAlertAcknowledgement>> getAcknowledgements(
    String ownerUserId,
  ) async => savedFor(ownerUserId);

  @override
  Future<void> removeAcknowledgement(
    String ownerUserId,
    String targetKey,
  ) async {
    _states[ownerUserId]?.remove(targetKey);
  }

  @override
  Future<void> saveAcknowledgement(
    String ownerUserId,
    DangerAlertAcknowledgement acknowledgement,
  ) async {
    (_states[ownerUserId] ??= {})[acknowledgement.key] = acknowledgement;
  }
}

class _FakeMapRepository
    implements
        MapRepository,
        DangerousRouteRepository,
        DangerZoneRepository,
        SafetyVerificationRepository {
  _FakeMapRepository({
    this.configuration,
    this.configurationFailure,
    required this.suggestions,
    required this.detail,
    this.searchHandler,
    this.checkpoints = const [],
    this.ownedCheckpoints = const [],
    this.createdCheckpoint,
    this.createdDangerousRoute,
    this.dangerousRoutes = const [],
    this.ownedDangerousRoutes = const [],
    this.dangerZones = const [],
    this.safetyVerificationResult,
    this.submittedSafetyVerifications = const [],
  });

  final MapConfiguration? configuration;
  final AppFailure? configurationFailure;
  final List<LocationSuggestion> suggestions;
  final LocationDetail detail;
  final Future<List<LocationSuggestion>> Function(String query)? searchHandler;
  final List<CheckpointModel> checkpoints;
  final List<CheckpointModel> ownedCheckpoints;
  final CheckpointModel? createdCheckpoint;
  final DangerousRouteModel? createdDangerousRoute;
  final List<DangerousRouteModel> dangerousRoutes;
  final List<DangerousRouteModel> ownedDangerousRoutes;
  final List<DangerZoneModel> dangerZones;
  final SafetyVerificationResult? safetyVerificationResult;
  final List<SafetyVerificationTarget> submittedSafetyVerifications;
  String? lastVerificationTargetId;
  SafetyVerificationAnswer? lastVerificationAnswer;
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
  Future<List<CheckpointModel>> getOwnedCheckpoints() async =>
      List.of(ownedCheckpoints);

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

  @override
  Future<List<DangerousRouteModel>> getDangerousRoutes() async =>
      List.of(dangerousRoutes);

  @override
  Future<List<DangerZoneModel>> getDangerZones() async => List.of(dangerZones);

  @override
  Future<List<DangerousRouteModel>> getOwnedDangerousRoutes() async =>
      List.of(ownedDangerousRoutes);

  @override
  Future<DangerousRouteModel> createDangerousRoute(
    CreateDangerousRouteInput input,
  ) async => createdDangerousRoute ?? (throw UnimplementedError());

  @override
  Future<DangerousRouteChangeRequestModel> requestDangerousRouteUpdate(
    String routeId,
    CreateDangerousRouteInput input,
  ) => throw UnimplementedError();

  @override
  Future<DangerousRouteChangeRequestModel> requestDangerousRouteDelete(
    String routeId,
  ) => throw UnimplementedError();

  @override
  Future<SafetyVerificationResult> submitSafetyVerification({
    required String clientResponseId,
    required String targetType,
    required String targetId,
    required SafetyVerificationAnswer answer,
    required double latitude,
    required double longitude,
  }) async {
    lastVerificationTargetId = targetId;
    lastVerificationAnswer = answer;
    return safetyVerificationResult ?? (throw UnimplementedError());
  }

  @override
  Future<List<SafetyVerificationTarget>>
  getSubmittedSafetyVerifications() async => submittedSafetyVerifications;
}

class _FakeDirectionsRepository implements DirectionsRepository {
  _FakeDirectionsRepository(this.route);

  final MapDirectionsPlan route;
  RouteCoordinate? lastOrigin;
  RouteCoordinate? lastDestination;
  int callCount = 0;

  @override
  Future<MapDirectionsPlan> getDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  }) async {
    callCount++;
    lastOrigin = origin;
    lastDestination = destination;
    return route;
  }
}

class _FakeSafeDirectionsRepository implements SafeDirectionsRepository {
  _FakeSafeDirectionsRepository(this.route);

  final MapDirectionsPlan route;
  int callCount = 0;

  @override
  Future<MapDirectionsPlan> getSafeDirections({
    required RouteCoordinate origin,
    required RouteCoordinate destination,
  }) async {
    callCount++;
    return route;
  }
}

class _SosLocationRepositoryMock extends Mock implements SosRepository {}

ActiveSosMapItem _mapSos(double latitude) => ActiveSosMapItem(
  id: 'sos-1',
  requesterUserId: 'user-1',
  requesterName: 'User',
  latitude: latitude,
  longitude: 106,
  locationCapturedAt: DateTime.now(),
  dangerLevel: 'high',
  status: 'active',
  triggeredAt: DateTime.now(),
);
