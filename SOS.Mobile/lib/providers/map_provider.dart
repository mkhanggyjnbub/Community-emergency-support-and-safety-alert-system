import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/foundation.dart';

import '../data/repositories/location_repository.dart';
import '../data/repositories/danger_alert_state_repository.dart';
import '../data/repositories/map_repository.dart';
import '../data/repositories/safety_circle_repository.dart';
import '../data/repositories/sos_repository.dart';
import '../models/app_failure.dart';
import '../models/checkpoint_model.dart';
import '../models/dangerous_route_model.dart';
import '../models/danger_zone_model.dart';
import '../models/danger_alert_acknowledgement.dart';
import '../models/device_location.dart';
import '../models/location_model.dart';
import '../models/map_directions_model.dart';
import '../models/nearby_danger_alert.dart';
import '../models/safety_circle_model.dart';
import '../models/sos_model.dart';
import '../models/safety_verification_model.dart';
import '../services/checkpoint_photo_service.dart';
import '../services/signalr_service.dart';
import '../services/location_service.dart';
import '../utils/uuid_v7.dart';

enum MapViewStatus { idle, loading, ready, error }

enum MapSearchStatus { idle, loading, success, error }

enum MapDirectionsStatus { idle, loading, success, error }

class MapViewport {
  const MapViewport({
    required this.latitude,
    required this.longitude,
    required this.zoom,
    required this.bearing,
    required this.pitch,
    required this.paddingTop,
    required this.paddingLeft,
    required this.paddingBottom,
    required this.paddingRight,
  });

  final double latitude;
  final double longitude;
  final double zoom;
  final double bearing;
  final double pitch;
  final double paddingTop;
  final double paddingLeft;
  final double paddingBottom;
  final double paddingRight;
}

class MapProvider extends ChangeNotifier {
  static const double _directionsRerouteDistanceMeters = 20;
  static const Duration _directionsRerouteInterval = Duration(seconds: 5);
  static const double dangerAlertRadiusMeters = 50;
  static const double dangerAlertExitRadiusMeters = 80;
  static const int _dangerAlertExitSampleCount = 2;

  MapProvider(
    MapRepository repository, {
    LocationRepository? locationRepository,
    CheckpointPhotoService? photoService,
    SafetyCircleRepository? safetyCircles,
    SosRepository? sosRepository,
    SignalRService? realtime,
    DangerousRouteRepository? dangerousRouteRepository,
    DangerZoneRepository? dangerZoneRepository,
    SafetyVerificationRepository? safetyVerificationRepository,
    DirectionsRepository? directionsRepository,
    SafeDirectionsRepository? safeDirectionsRepository,
    DangerAlertStateRepository? dangerAlertStateRepository,
  }) : _repository = repository,
       _locationRepository = locationRepository ?? DeviceLocationRepository(),
       _photoService = photoService ?? CheckpointPhotoService(),
       _safetyCircles = safetyCircles,
       _sosRepository = sosRepository,
       _realtime = realtime,
       _dangerousRouteRepository =
           dangerousRouteRepository ??
           (repository is DangerousRouteRepository
               ? repository as DangerousRouteRepository
               : null),
       _dangerZoneRepository =
           dangerZoneRepository ??
           (repository is DangerZoneRepository
               ? repository as DangerZoneRepository
               : null),
       _safetyVerificationRepository =
           safetyVerificationRepository ??
           (repository is SafetyVerificationRepository
               ? repository as SafetyVerificationRepository
               : null),
       _directionsRepository =
           directionsRepository ??
           (repository is DirectionsRepository
               ? repository as DirectionsRepository
               : null),
       _safeDirectionsRepository =
           safeDirectionsRepository ??
           (repository is SafeDirectionsRepository
               ? repository as SafeDirectionsRepository
               : null),
       _dangerAlertStateRepository = dangerAlertStateRepository;

  final MapRepository _repository;
  final LocationRepository _locationRepository;
  final CheckpointPhotoService _photoService;
  final SafetyCircleRepository? _safetyCircles;
  final SosRepository? _sosRepository;
  final SignalRService? _realtime;
  final DangerousRouteRepository? _dangerousRouteRepository;
  final DangerZoneRepository? _dangerZoneRepository;
  final SafetyVerificationRepository? _safetyVerificationRepository;
  final DirectionsRepository? _directionsRepository;
  final SafeDirectionsRepository? _safeDirectionsRepository;
  final DangerAlertStateRepository? _dangerAlertStateRepository;
  MapViewport? lastViewport;

  Timer? _sosRefresh;
  Timer? _mapItemExpiryRefresh;
  bool _sosRefreshInFlight = false;
  List<ActiveSosMapItem> activeSosRequests = const [];
  String? activeSosError;

  Future<SosMapDetails> getSosMapDetails(String sosRequestId) {
    final Object? repository = _sosRepository;
    if (repository is! SosMapDetailRepository) {
      throw StateError('SOS map details are unavailable.');
    }
    return repository.getMapDetails(sosRequestId);
  }

  void rememberViewport(MapViewport viewport) => lastViewport = viewport;

  void clearViewport() => lastViewport = null;

  Timer? _circleRefresh;
  bool _circleRefreshInFlight = false;
  int _circleRefreshRevision = 0;
  bool _circleHandlersAdded = false;
  bool _checkpointHandlerAdded = false;
  bool _dangerousRouteHandlerAdded = false;
  bool _dangerZoneHandlerAdded = false;
  bool _realtimeLifecycleHandlersAdded = false;
  bool _realtimeConnected = false;
  Future<void>? _realtimeStart;
  bool _checkpointRefreshInFlight = false;
  bool _checkpointRefreshQueued = false;
  final Set<String> _realtimeDeletedCheckpointIds = <String>{};
  bool circleLocationsEnabled = false;
  String? circleLocationsError;
  List<CircleLiveLocation> circleLocations = const [];
  final LocationService _circleGeocoder = LocationService();
  Future<String?> resolveCircleAddress(String key) async {
    final location = circleLocations
        .where((item) => item.key == key)
        .firstOrNull;
    if (location == null || !circleLocationsEnabled) return null;
    final address = await _circleGeocoder.reverseGeocode(
      location.latitude,
      location.longitude,
    );
    if (_disposed ||
        !circleLocationsEnabled ||
        !circleLocations.any((item) => item.key == key)) {
      return null;
    }
    return address;
  }

  bool circleRealtimeConnected = false;
  final Set<String> _visibleCircleIds = {};

  bool isCircleVisible(String circleId) => _visibleCircleIds.contains(circleId);

  Future<void> setCircleVisible(String circleId, bool visible) async {
    final changed = visible
        ? _visibleCircleIds.add(circleId)
        : _visibleCircleIds.remove(circleId);
    if (!changed || _disposed) return;
    if (!visible) {
      circleLocations = circleLocations
          .where((item) => item.circleId != circleId)
          .toList();
    }
    if (_visibleCircleIds.isEmpty) {
      await setCircleLocationsEnabled(false);
      return;
    }
    await setCircleLocationsEnabled(true);
  }

  Future<void> setCircleLocationsEnabled(bool enabled) async {
    if (circleLocationsEnabled != enabled) _circleRefreshRevision++;
    circleLocationsEnabled = enabled;
    circleLocationsError = null;
    if (!enabled) {
      _visibleCircleIds.clear();
      _circleRefresh?.cancel();
      circleLocations = const [];
      _notify();
      return;
    }
    _notify();
    await refreshCircleLocations();
    if (!circleLocationsEnabled || _disposed) return;
    final realtime = _realtime;
    if (realtime != null) {
      if (!_circleHandlersAdded) {
        realtime.onLocationStarted(_upsertCircleLocation);
        realtime.onLiveLocation(_upsertCircleLocation);
        realtime.onLocationStopped(_removeCircleLocation);
        realtime.onLocationAccessRevoked(_removeCircleAccess);
        _circleHandlersAdded = true;
      }
      try {
        await startRealtime();
      } catch (_) {
        circleLocationsError =
            'Live updates are unavailable; refreshing locations periodically.';
        _notify();
      }
      if (!circleLocationsEnabled || _disposed) return;
    }
    _circleRefresh?.cancel();
    _circleRefresh = Timer.periodic(const Duration(seconds: 30), (_) {
      unawaited(refreshCircleLocations());
    });
  }

  Future<void> refreshCircleLocations() async {
    if (!circleLocationsEnabled ||
        _safetyCircles == null ||
        _circleRefreshInFlight) {
      return;
    }
    _circleRefreshInFlight = true;
    final revision = _circleRefreshRevision;
    try {
      final locations = await _safetyCircles.getLiveLocations();
      if (!circleLocationsEnabled ||
          _disposed ||
          revision != _circleRefreshRevision) {
        return;
      }
      circleLocations = locations
          .where(
            (item) =>
                (_visibleCircleIds.isEmpty ||
                    _visibleCircleIds.contains(item.circleId)) &&
                (item.expiresAt == null ||
                    item.expiresAt!.isAfter(DateTime.now())),
          )
          .toList();
      circleLocationsError = null;
      _notify();
    } catch (_) {
      if (!circleLocationsEnabled ||
          _disposed ||
          revision != _circleRefreshRevision) {
        return;
      }
      circleLocationsError = 'Unable to update shared locations.';
      _notify();
    } finally {
      _circleRefreshInFlight = false;
    }
  }

  void _upsertCircleLocation(List<Object?>? arguments) {
    if (!circleLocationsEnabled || arguments == null || arguments.isEmpty) {
      return;
    }
    try {
      final location = CircleLiveLocation.fromJson(
        Map<String, dynamic>.from(arguments.first as Map),
      );
      if (_visibleCircleIds.isNotEmpty &&
          !_visibleCircleIds.contains(location.circleId)) {
        return;
      }
      final previous = circleLocations
          .where((item) => item.key == location.key)
          .firstOrNull;
      if (previous != null &&
          location.capturedAt.isBefore(previous.capturedAt)) {
        return;
      }
      _circleRefreshRevision++;
      circleLocations = [
        ...circleLocations.where((item) => item.key != location.key),
        location,
      ];
      _notify();
    } catch (_) {
      unawaited(refreshCircleLocations());
    }
  }

  void _removeCircleLocation(List<Object?>? arguments) {
    if (!circleLocationsEnabled || arguments == null || arguments.isEmpty) {
      return;
    }
    final value = Map<String, dynamic>.from(arguments.first as Map);
    final key = '${value['circleId']}:${value['userId']}';
    _circleRefreshRevision++;
    circleLocations = circleLocations.where((item) => item.key != key).toList();
    _notify();
  }

  void _removeCircleAccess(List<Object?>? arguments) {
    if (!circleLocationsEnabled || arguments == null || arguments.isEmpty) {
      return;
    }
    final value = Map<String, dynamic>.from(arguments.first as Map);
    final circleId = value['circleId']?.toString();
    _circleRefreshRevision++;
    if (circleId != null && _visibleCircleIds.remove(circleId)) {
      if (_visibleCircleIds.isEmpty) {
        unawaited(setCircleLocationsEnabled(false));
        return;
      }
    }
    circleLocations = circleLocations
        .where((item) => item.circleId != circleId)
        .toList();
    _notify();
  }

  MapViewStatus _viewStatus = MapViewStatus.idle;
  MapSearchStatus _searchStatus = MapSearchStatus.idle;
  MapConfiguration? _configuration;
  List<LocationSuggestion> _suggestions = const [];
  LocationDetail? _selectedLocation;
  List<CheckpointModel> _checkpoints = const [];
  CheckpointModel? _selectedCheckpoint;
  List<DangerousRouteModel> _dangerousRoutes = const [];
  DangerousRouteModel? _selectedDangerousRoute;
  List<DangerZoneModel> _dangerZones = const [];
  DangerZoneModel? _selectedDangerZone;
  bool _isCreatingCheckpoint = false;
  bool _isCreatingDangerousRoute = false;
  bool _isChangingDangerousRoute = false;
  bool _isChangingCheckpoint = false;
  bool _isSubmittingSafetyVerification = false;
  Set<String> _submittedSafetyVerificationTargets = const {};
  bool _submittedSafetyVerificationsLoaded = false;
  bool _isLocating = false;
  bool _isFollowingCurrentLocation = false;
  StreamSubscription<DeviceLocation>? _mapLocationSubscription;
  DeviceLocation? _currentMapLocation;
  String? _locationError;
  String? _viewError;
  String? _searchError;
  String? _checkpointRefreshError;
  String? _checkpointRealtimeError;
  int _searchRequestId = 0;
  int _detailRequestId = 0;
  MapDirectionsStatus _directionsStatus = MapDirectionsStatus.idle;
  MapDirectionsPlan? _directionsPlan;
  RouteCoordinate? _directionsOrigin;
  RouteCoordinate? _directionsDestination;
  String _directionsOriginLabel = 'Your location';
  String _directionsDestinationLabel = 'Destination';
  String? _directionsError;
  bool _directionsOpen = false;
  int _directionsRevision = 0;
  bool _directionsFollowCurrentLocation = false;
  RouteCoordinate? _lastDirectionsRouteOrigin;
  DateTime? _lastDirectionsRerouteAt;
  Timer? _directionsRerouteTimer;
  MapSearchStatus _directionsOriginSearchStatus = MapSearchStatus.idle;
  List<LocationSuggestion> _directionsOriginSuggestions = const [];
  String? _directionsOriginSearchError;
  int _directionsOriginSearchRequestId = 0;
  NearbyDangerAlert? _nearbyDangerAlert;
  final Map<String, DangerAlertAcknowledgement> _dangerAlertAcknowledgements =
      {};
  final Map<String, int> _dangerAlertOutsideSamples = {};
  String? _dangerAlertOwnerUserId;
  bool _dangerAlertStateLoaded = true;
  int _dangerAlertStateRevision = 0;
  String? _dangerAlertStateError;
  bool _disposed = false;

  MapViewStatus get viewStatus => _viewStatus;
  MapSearchStatus get searchStatus => _searchStatus;
  MapConfiguration? get configuration => _configuration;
  List<LocationSuggestion> get suggestions => _suggestions;
  LocationDetail? get selectedLocation => _selectedLocation;
  List<CheckpointModel> get checkpoints => _checkpoints;
  CheckpointModel? get selectedCheckpoint => _selectedCheckpoint;
  List<DangerousRouteModel> get dangerousRoutes => _dangerousRoutes;
  DangerousRouteModel? get selectedDangerousRoute => _selectedDangerousRoute;
  List<DangerZoneModel> get dangerZones => _dangerZones;
  DangerZoneModel? get selectedDangerZone => _selectedDangerZone;
  bool get isCreatingCheckpoint => _isCreatingCheckpoint;
  bool get isCreatingDangerousRoute => _isCreatingDangerousRoute;
  bool get isChangingDangerousRoute => _isChangingDangerousRoute;
  bool get isChangingCheckpoint => _isChangingCheckpoint;
  bool get isSubmittingSafetyVerification => _isSubmittingSafetyVerification;
  bool canSubmitSafetyVerification(String targetType, String targetId) =>
      _submittedSafetyVerificationsLoaded &&
      !_submittedSafetyVerificationTargets.contains('$targetType:$targetId');
  bool get isLocating => _isLocating;
  bool get isFollowingCurrentLocation => _isFollowingCurrentLocation;
  DeviceLocation? get currentMapLocation => _currentMapLocation;
  String? get locationError => _locationError;
  String? get viewError => _viewError;
  String? get searchError => _searchError;
  String? get checkpointError =>
      _checkpointRefreshError ?? _checkpointRealtimeError;
  bool get isSearching => _searchStatus == MapSearchStatus.loading;
  MapDirectionsStatus get directionsStatus => _directionsStatus;
  MapDirectionsPlan? get directionsPlan => _directionsPlan;
  RouteCoordinate? get directionsOrigin => _directionsOrigin;
  RouteCoordinate? get directionsDestination => _directionsDestination;
  String get directionsOriginLabel => _directionsOriginLabel;
  String get directionsDestinationLabel => _directionsDestinationLabel;
  String? get directionsError => _directionsError;
  bool get directionsOpen => _directionsOpen;
  MapSearchStatus get directionsOriginSearchStatus =>
      _directionsOriginSearchStatus;
  List<LocationSuggestion> get directionsOriginSuggestions =>
      _directionsOriginSuggestions;
  String? get directionsOriginSearchError => _directionsOriginSearchError;
  NearbyDangerAlert? get nearbyDangerAlert => _nearbyDangerAlert;
  String? get dangerAlertStateError => _dangerAlertStateError;

  Future<void> acknowledgeNearbyDangerAlert(String key) async {
    if (_nearbyDangerAlert?.key != key || _disposed) return;
    final alert = _nearbyDangerAlert!;
    final acknowledgement = DangerAlertAcknowledgement(
      targetType: alert.targetType,
      targetId: alert.targetId,
      riskLevel: alert.riskLevel,
      acknowledgedAt: DateTime.now().toUtc(),
    );
    _dangerAlertAcknowledgements[key] = acknowledgement;
    _dangerAlertOutsideSamples.remove(key);
    _nearbyDangerAlert = null;
    if (_currentMapLocation case final location?) {
      _evaluateNearbyDanger(location);
    }
    _notify();

    final repository = _dangerAlertStateRepository;
    final ownerUserId = _dangerAlertOwnerUserId;
    if (repository == null || ownerUserId == null) return;
    try {
      await repository.saveAcknowledgement(ownerUserId, acknowledgement);
      if (_dangerAlertOwnerUserId == ownerUserId) {
        _dangerAlertStateError = null;
      }
    } catch (_) {
      if (_dangerAlertOwnerUserId == ownerUserId && !_disposed) {
        _dangerAlertStateError =
            'Unable to save this acknowledgement on the device.';
        _notify();
      }
    }
  }

  Future<DeviceLocation?> locateCurrentPosition({
    bool requestPermissionIfDenied = false,
    bool preferLastKnownPosition = false,
  }) async {
    if (_isLocating) return _currentMapLocation;
    _isLocating = true;
    _locationError = null;
    _notify();
    try {
      DeviceLocation? location;
      if (preferLastKnownPosition) {
        location =
            _currentMapLocation ??
            await _locationRepository.getLastKnownPositionOrNull();
      }
      location ??= requestPermissionIfDenied
          ? await _locationRepository.getCurrentPositionOrNull(
              timeout: preferLastKnownPosition
                  ? const Duration(seconds: 5)
                  : const Duration(seconds: 10),
            )
          : await _locationRepository.getCurrentPositionIfAuthorized(
              timeout: preferLastKnownPosition
                  ? const Duration(seconds: 5)
                  : const Duration(seconds: 10),
            );
      if (_disposed) return null;
      if (location == null) {
        _locationError =
            'Turn on location and grant location permission to find your position.';
        return null;
      }
      _currentMapLocation = location;
      _evaluateNearbyDanger(location);
      return location;
    } catch (_) {
      if (!_disposed) {
        _locationError = 'Unable to determine your current location.';
      }
      return null;
    } finally {
      if (!_disposed) {
        _isLocating = false;
        _notify();
      }
    }
  }

  Future<DeviceLocation?> startCurrentLocationTracking({
    bool follow = true,
    bool requestPermissionIfDenied = false,
    bool preferLastKnownPosition = false,
  }) async {
    setFollowingCurrentLocation(follow);
    final location = await locateCurrentPosition(
      requestPermissionIfDenied: requestPermissionIfDenied,
      preferLastKnownPosition: preferLastKnownPosition,
    );
    if (_disposed || location == null) return location;
    if (_mapLocationSubscription == null) {
      try {
        _mapLocationSubscription = _locationRepository.watchPosition().listen(
          (next) {
            if (_disposed) return;
            _currentMapLocation = next;
            _locationError = null;
            _evaluateNearbyDanger(next);
            _updateDirectionsFromTrackedLocation(next);
            _notify();
          },
          onError: (_) {
            if (_disposed) return;
            _locationError = 'Unable to update your current location.';
            _notify();
          },
        );
      } catch (_) {
        _locationError = 'Unable to follow your current location.';
        _notify();
      }
    }
    return location;
  }

  void setFollowingCurrentLocation(bool follow) {
    if (_isFollowingCurrentLocation == follow || _disposed) return;
    _isFollowingCurrentLocation = follow;
    _notify();
  }

  Future<void> stopCurrentLocationTracking() async {
    _isFollowingCurrentLocation = false;
    final subscription = _mapLocationSubscription;
    _mapLocationSubscription = null;
    await subscription?.cancel();
  }

  double? distanceFromCurrent(double latitude, double longitude) {
    final current = _currentMapLocation;
    if (current == null) return null;
    return _distanceMeters(
      current.latitude,
      current.longitude,
      latitude,
      longitude,
    );
  }

  Future<void> initialize() async {
    if (_viewStatus == MapViewStatus.loading ||
        _viewStatus == MapViewStatus.ready) {
      return;
    }

    _viewStatus = MapViewStatus.loading;
    _viewError = null;
    _notify();
    try {
      final results = await Future.wait<Object>([
        _repository.getConfiguration(),
        _repository.getCheckpoints(),
        _repository.getOwnedCheckpoints(),
      ]);
      final configuration = results[0] as MapConfiguration;
      if (_disposed) return;
      if (!configuration.isConfigured ||
          configuration.apiKey.isEmpty ||
          configuration.styleUrl.isEmpty) {
        throw const AppFailure(
          FailureKind.validation,
          'Mapbox is not configured on the API server.',
        );
      }
      _configuration = configuration;
      _checkpoints = _mergeCheckpoints(
        results[1] as List<CheckpointModel>,
        results[2] as List<CheckpointModel>,
      );
      final dangerousRouteRepository = _dangerousRouteRepository;
      if (dangerousRouteRepository != null) {
        final routeResults = await Future.wait([
          dangerousRouteRepository.getDangerousRoutes(),
          dangerousRouteRepository.getOwnedDangerousRoutes(),
        ]);
        if (_disposed) return;
        _dangerousRoutes = _mergeDangerousRoutes(
          routeResults[0],
          routeResults[1],
        );
      }
      final dangerZoneRepository = _dangerZoneRepository;
      if (dangerZoneRepository != null) {
        final now = DateTime.now().toUtc();
        _dangerZones = (await dangerZoneRepository.getDangerZones())
            .where(
              (zone) => _isMapItemActive(zone.expiresAt, now),
            )
            .toList(growable: false);
        if (_disposed) return;
      }
      await _loadSubmittedSafetyVerifications();
      if (_currentMapLocation case final location?) {
        _evaluateNearbyDanger(location);
      }
      _viewStatus = MapViewStatus.ready;
      unawaited(_startRealtimeSafely());
      unawaited(refreshActiveSos());
      _sosRefresh?.cancel();
      _sosRefresh = Timer.periodic(
        const Duration(seconds: 15),
        (_) => unawaited(refreshActiveSos()),
      );
      _mapItemExpiryRefresh?.cancel();
      _mapItemExpiryRefresh = Timer.periodic(
        const Duration(seconds: 5),
        (_) => _removeExpiredMapItems(),
      );
    } on AppFailure catch (failure) {
      if (_disposed) return;
      _viewError = failure.message;
      _viewStatus = MapViewStatus.error;
    } catch (_) {
      if (_disposed) return;
      _viewError = 'Unable to initialize the map.';
      _viewStatus = MapViewStatus.error;
    }
    _notify();
  }

  Future<void> startRealtime() {
    final realtime = _realtime;
    if (realtime == null || _disposed) {
      return Future<void>.value();
    }
    if (!_realtimeLifecycleHandlersAdded) {
      realtime.onReconnecting(_handleRealtimeDisconnected);
      realtime.onClosed(_handleRealtimeDisconnected);
      realtime.onReconnected(_handleRealtimeReconnected);
      _realtimeLifecycleHandlersAdded = true;
    }
    if (_realtimeConnected) return Future<void>.value();
    if (!_sosRealtimeHandlersAdded) {
      realtime.onSosStatus((_) => unawaited(refreshActiveSos()));
      realtime.onRescueUpdate((_) => unawaited(refreshActiveSos()));
      _sosRealtimeHandlersAdded = true;
    }
    if (!_checkpointHandlerAdded) {
      realtime.onCheckpointChanged(_handleCheckpointChanged);
      _checkpointHandlerAdded = true;
    }
    if (!_dangerousRouteHandlerAdded) {
      realtime.onDangerousRouteChanged(
        (_) => unawaited(refreshDangerousRoutes()),
      );
      _dangerousRouteHandlerAdded = true;
    }
    if (!_dangerZoneHandlerAdded) {
      realtime.onDangerZoneChanged((_) => unawaited(refreshDangerZones()));
      _dangerZoneHandlerAdded = true;
    }
    return _realtimeStart ??= (() async {
      await realtime.connect();
      if (_disposed) {
        await realtime.disconnect();
        return;
      }
      _realtimeConnected = true;
      circleRealtimeConnected = true;
      _notify();
      await refreshCheckpoints();
      await refreshDangerousRoutes();
      await refreshDangerZones();
    })().whenComplete(() => _realtimeStart = null);
  }

  void _handleRealtimeDisconnected() {
    if (_disposed) return;
    _realtimeConnected = false;
    if (!circleRealtimeConnected) return;
    circleRealtimeConnected = false;
    _notify();
  }

  void _handleRealtimeReconnected() {
    if (_disposed) return;
    _realtimeConnected = true;
    circleRealtimeConnected = true;
    _notify();
    unawaited(refreshActiveSos());
    unawaited(refreshCircleLocations());
    unawaited(refreshCheckpoints());
    unawaited(refreshDangerousRoutes());
    unawaited(refreshDangerZones());
  }

  Future<void> _startRealtimeSafely() async {
    try {
      await startRealtime();
      if (_disposed) return;
      _checkpointRealtimeError = null;
      _notify();
    } catch (_) {
      if (_disposed) return;
      _checkpointRealtimeError =
          'Live map updates are unavailable. Reload the map to retry.';
      _notify();
    }
  }

  Future<void> stopRealtime() async {
    _realtimeConnected = false;
    circleRealtimeConnected = false;
    await _realtime?.disconnect();
  }

  Future<void> resetForAccount({String? userId}) async {
    final dangerAlertRevision = ++_dangerAlertStateRevision;
    _dangerAlertOwnerUserId = userId;
    _dangerAlertAcknowledgements.clear();
    _dangerAlertOutsideSamples.clear();
    _dangerAlertStateError = null;
    _dangerAlertStateLoaded =
        userId == null || _dangerAlertStateRepository == null;
    _circleRefreshRevision++;
    _visibleCircleIds.clear();
    _circleRefresh?.cancel();
    circleLocationsEnabled = false;
    circleLocations = const [];
    circleRealtimeConnected = false;
    circleLocationsError = null;
    _viewStatus = MapViewStatus.idle;
    _checkpoints = const [];
    _dangerousRoutes = const [];
    _dangerZones = const [];
    _selectedCheckpoint = null;
    _selectedDangerousRoute = null;
    _selectedDangerZone = null;
    _realtimeDeletedCheckpointIds.clear();
    _submittedSafetyVerificationTargets = const {};
    _submittedSafetyVerificationsLoaded = false;
    _nearbyDangerAlert = null;
    _notify();
    await stopRealtime();
    final repository = _dangerAlertStateRepository;
    if (userId == null || repository == null) return;
    try {
      final acknowledgements = await repository.getAcknowledgements(userId);
      if (_disposed ||
          dangerAlertRevision != _dangerAlertStateRevision ||
          _dangerAlertOwnerUserId != userId) {
        return;
      }
      for (final acknowledgement in acknowledgements) {
        _dangerAlertAcknowledgements[acknowledgement.key] = acknowledgement;
      }
      _dangerAlertStateLoaded = true;
      if (_currentMapLocation case final location?) {
        _evaluateNearbyDanger(location);
      }
      _notify();
    } catch (_) {
      if (_disposed ||
          dangerAlertRevision != _dangerAlertStateRevision ||
          _dangerAlertOwnerUserId != userId) {
        return;
      }
      _dangerAlertStateLoaded = true;
      _dangerAlertStateError =
          'Unable to restore saved danger alert acknowledgements.';
      if (_currentMapLocation case final location?) {
        _evaluateNearbyDanger(location);
      }
      _notify();
    }
  }

  Future<void> refreshCheckpoints() async {
    if (_checkpointRefreshInFlight) {
      _checkpointRefreshQueued = true;
      return;
    }
    _checkpointRefreshInFlight = true;
    try {
      final results = await Future.wait([
        _repository.getCheckpoints(),
        _repository.getOwnedCheckpoints(),
      ]);
      final mergedCheckpoints = _mergeCheckpoints(results[0], results[1]);
      final checkpoints = mergedCheckpoints
          .where(
            (checkpoint) =>
                !_realtimeDeletedCheckpointIds.contains(checkpoint.id),
          )
          .toList(growable: false);
      if (_disposed) return;
      _realtimeDeletedCheckpointIds.removeWhere(
        (deletedId) =>
            !mergedCheckpoints.any((checkpoint) => checkpoint.id == deletedId),
      );
      _checkpoints = checkpoints;
      if (_currentMapLocation case final location?) {
        _evaluateNearbyDanger(location);
      }
      _checkpointRefreshError = null;
      final selectedId = _selectedCheckpoint?.id;
      if (selectedId != null) {
        _selectedCheckpoint = checkpoints
            .where((item) => item.id == selectedId)
            .firstOrNull;
      }
      _notify();
    } on AppFailure catch (failure) {
      if (_disposed) return;
      _checkpointRefreshError = failure.message;
      _notify();
    } catch (_) {
      if (_disposed) return;
      _checkpointRefreshError =
          'Unable to refresh checkpoints. Showing the last loaded data.';
      _notify();
    } finally {
      _checkpointRefreshInFlight = false;
      if (_checkpointRefreshQueued && !_disposed) {
        _checkpointRefreshQueued = false;
        unawaited(refreshCheckpoints());
      }
    }
  }

  void _handleCheckpointChanged(List<Object?>? arguments) {
    final change = arguments?.firstOrNull;
    if (change is Map) {
      final changeType = change['changeType']?.toString().toLowerCase();
      final checkpointId = change['checkpointId']?.toString();
      if (checkpointId != null && checkpointId.isNotEmpty) {
        if (changeType == 'deleted') {
          _realtimeDeletedCheckpointIds.add(checkpointId);
          final previousLength = _checkpoints.length;
          _checkpoints = _checkpoints
              .where((checkpoint) => checkpoint.id != checkpointId)
              .toList(growable: false);
          final selectionWasDeleted = _selectedCheckpoint?.id == checkpointId;
          if (selectionWasDeleted) _selectedCheckpoint = null;
          if (previousLength != _checkpoints.length || selectionWasDeleted) {
            _notify();
          }
        } else {
          _realtimeDeletedCheckpointIds.remove(checkpointId);
        }
      }
    }
    unawaited(refreshCheckpoints());
  }

  Future<void> refreshDangerousRoutes() async {
    final repository = _dangerousRouteRepository;
    if (repository == null || _disposed) return;
    try {
      final results = await Future.wait([
        repository.getDangerousRoutes(),
        repository.getOwnedDangerousRoutes(),
      ]);
      if (_disposed) return;
      _dangerousRoutes = _mergeDangerousRoutes(results[0], results[1]);
      if (_currentMapLocation case final location?) {
        _evaluateNearbyDanger(location);
      }
      final selectedId = _selectedDangerousRoute?.id;
      if (selectedId != null) {
        _selectedDangerousRoute = _dangerousRoutes
            .where((item) => item.id == selectedId)
            .firstOrNull;
      }
      _notify();
    } catch (_) {
      // Keep the last confirmed route list while REST synchronization is unavailable.
    }
  }

  Future<void> refreshDangerZones() async {
    final repository = _dangerZoneRepository;
    if (repository == null || _disposed) return;
    try {
      final now = DateTime.now().toUtc();
      final zones = (await repository.getDangerZones())
          .where(
            (zone) => _isMapItemActive(zone.expiresAt, now),
          )
          .toList(growable: false);
      if (_disposed) return;
      _dangerZones = zones;
      if (_currentMapLocation case final location?) {
        _evaluateNearbyDanger(location);
      }
      final selectedId = _selectedDangerZone?.id;
      if (selectedId != null) {
        _selectedDangerZone = zones
            .where((item) => item.id == selectedId)
            .firstOrNull;
      }
      _notify();
    } catch (_) {
      // Keep the last confirmed danger zone list while REST synchronization is unavailable.
    }
  }

  bool _sosRealtimeHandlersAdded = false;
  bool _sosRefreshQueued = false;
  int _sosSessionRevision = 0;
  String? _directionsSosRequestId;

  Future<void> refreshActiveSos() async {
    final repository = _sosRepository;
    if (repository == null || _disposed) return;
    if (_sosRefreshInFlight) {
      _sosRefreshQueued = true;
      return;
    }
    final revision = _sosSessionRevision;
    _sosRefreshInFlight = true;
    try {
      final requests = await repository.getVisibleActiveRequests();
      if (_disposed || revision != _sosSessionRevision) return;
      activeSosRequests = requests;
      final target = requests
          .where((item) => item.id == _directionsSosRequestId)
          .firstOrNull;
      final destination = _directionsDestination;
      if (_directionsOpen &&
          target != null &&
          destination != null &&
          (target.latitude != destination.latitude ||
              target.longitude != destination.longitude)) {
        _directionsDestination = RouteCoordinate(
          latitude: target.latitude,
          longitude: target.longitude,
        );
        if (_directionsOrigin != null) unawaited(calculateDirections());
      }
      activeSosError = null;
      _notify();
    } catch (_) {
      if (_disposed) return;
      if (revision != _sosSessionRevision) return;
      activeSosError = 'Unable to update the SOS location. Please try again.';
      _notify();
    } finally {
      _sosRefreshInFlight = false;
      if (_sosRefreshQueued && !_disposed) {
        _sosRefreshQueued = false;
        unawaited(refreshActiveSos());
      }
    }
  }

  void clearActiveSos() {
    _sosSessionRevision++;
    _sosRefreshQueued = false;
    activeSosRequests = const [];
    activeSosError = null;
    _notify();
  }

  Future<void> search(String query) async {
    final normalizedQuery = query.trim();
    if (normalizedQuery.length < 2) {
      _searchStatus = MapSearchStatus.error;
      _searchError = 'Enter at least 2 characters to search.';
      _suggestions = const [];
      _notify();
      return;
    }

    final requestId = ++_searchRequestId;
    _detailRequestId++;
    _selectedLocation = null;
    _selectedCheckpoint = null;
    _selectedDangerousRoute = null;
    _selectedDangerZone = null;
    _suggestions = const [];
    _searchStatus = MapSearchStatus.loading;
    _searchError = null;
    _notify();

    try {
      final results = await _repository.searchPlaces(normalizedQuery);
      if (requestId != _searchRequestId || _disposed) return;
      _suggestions = results;
      _searchStatus = MapSearchStatus.success;
    } on AppFailure catch (failure) {
      if (requestId != _searchRequestId || _disposed) return;
      _suggestions = const [];
      _searchError = failure.message;
      _searchStatus = MapSearchStatus.error;
    } catch (_) {
      if (requestId != _searchRequestId || _disposed) return;
      _suggestions = const [];
      _searchError = 'Unable to search locations. Please try again.';
      _searchStatus = MapSearchStatus.error;
    }
    _notify();
  }

  Future<void> selectLocation(LocationSuggestion suggestion) async {
    if (_searchStatus == MapSearchStatus.loading) return;

    final requestId = ++_detailRequestId;
    _searchStatus = MapSearchStatus.loading;
    _searchError = null;
    _notify();

    try {
      final detail = await _repository.getPlaceDetail(suggestion.refId);
      if (requestId != _detailRequestId || _disposed) return;
      if (!detail.hasValidCoordinates) {
        throw const AppFailure(
          FailureKind.server,
          'This location does not contain valid coordinates.',
        );
      }
      _selectedLocation = detail;
      _selectedCheckpoint = null;
      _selectedDangerousRoute = null;
      _selectedDangerZone = null;
      _isFollowingCurrentLocation = false;
      _suggestions = const [];
      _searchStatus = MapSearchStatus.success;
      if (_directionsOpen) startDirectionsTo(detail);
    } on AppFailure catch (failure) {
      if (requestId != _detailRequestId || _disposed) return;
      _searchError = failure.message;
      _searchStatus = MapSearchStatus.error;
    } catch (_) {
      if (requestId != _detailRequestId || _disposed) return;
      _searchError = 'Unable to load this location.';
      _searchStatus = MapSearchStatus.error;
    }
    _notify();
  }

  void clearSelection() {
    if (_directionsOpen) cancelDirections();
    _searchRequestId++;
    _detailRequestId++;
    _suggestions = const [];
    _selectedLocation = null;
    _selectedCheckpoint = null;
    _selectedDangerousRoute = null;
    _selectedDangerZone = null;
    _searchError = null;
    _searchStatus = MapSearchStatus.idle;
    _notify();
  }

  void startDirectionsTo(LocationDetail location) {
    if (!location.hasValidCoordinates || _disposed) return;
    _directionsRevision++;
    _directionsFollowCurrentLocation = false;
    _directionsRerouteTimer?.cancel();
    _directionsRerouteTimer = null;
    _lastDirectionsRouteOrigin = null;
    _lastDirectionsRerouteAt = null;
    _directionsSosRequestId = location.sosRequestId;
    _directionsOpen = true;
    _directionsDestination = RouteCoordinate(
      latitude: location.latitude,
      longitude: location.longitude,
    );
    _directionsDestinationLabel = location.name.trim().isNotEmpty
        ? location.name.trim()
        : location.display.trim().isNotEmpty
        ? location.display.trim()
        : 'Destination';
    _directionsPlan = null;
    _directionsError = null;
    _directionsStatus = MapDirectionsStatus.idle;
    _notify();
    unawaited(useCurrentLocationForDirections());
  }

  void setDirectionsOrigin(
    double latitude,
    double longitude, {
    String label = 'Selected on map',
  }) {
    if (_disposed || !latitude.isFinite || !longitude.isFinite) return;
    _directionsFollowCurrentLocation = false;
    _directionsRerouteTimer?.cancel();
    _directionsRerouteTimer = null;
    _lastDirectionsRouteOrigin = null;
    _lastDirectionsRerouteAt = null;
    _directionsRevision++;
    _directionsOrigin = RouteCoordinate(
      latitude: latitude,
      longitude: longitude,
    );
    _directionsOriginLabel = label;
    _directionsPlan = null;
    _directionsError = null;
    _directionsStatus = MapDirectionsStatus.idle;
    _notify();
    if (_directionsDestination != null) unawaited(calculateDirections());
  }

  Future<void> useCurrentLocationForDirections() async {
    final revision = ++_directionsRevision;
    _directionsStatus = MapDirectionsStatus.loading;
    _directionsError = null;
    _notify();
    final location = await startCurrentLocationTracking(
      follow: false,
      requestPermissionIfDenied: true,
    );
    if (_disposed || !_directionsOpen || revision != _directionsRevision) {
      return;
    }
    if (location == null) {
      _directionsStatus = MapDirectionsStatus.error;
      _directionsError = _locationError ?? 'Unable to determine your location.';
      _notify();
      return;
    }
    _directionsOrigin = RouteCoordinate(
      latitude: location.latitude,
      longitude: location.longitude,
    );
    _directionsOriginLabel = 'Your location';
    _directionsFollowCurrentLocation = true;
    _lastDirectionsRouteOrigin = _directionsOrigin;
    _lastDirectionsRerouteAt = null;
    await calculateDirections();
  }

  void _updateDirectionsFromTrackedLocation(DeviceLocation location) {
    if (!_directionsOpen ||
        !_directionsFollowCurrentLocation ||
        _directionsDestination == null) {
      return;
    }

    final nextOrigin = RouteCoordinate(
      latitude: location.latitude,
      longitude: location.longitude,
    );
    _directionsOrigin = nextOrigin;
    _directionsOriginLabel = 'Your location';
    final previousRouteOrigin = _lastDirectionsRouteOrigin;
    if (previousRouteOrigin != null &&
        _distanceMeters(
              previousRouteOrigin.latitude,
              previousRouteOrigin.longitude,
              nextOrigin.latitude,
              nextOrigin.longitude,
            ) <
            _directionsRerouteDistanceMeters) {
      return;
    }

    final lastRerouteAt = _lastDirectionsRerouteAt;
    final now = DateTime.now();
    if (lastRerouteAt == null ||
        now.difference(lastRerouteAt) >= _directionsRerouteInterval) {
      _rerouteFromLatestLocation(now);
      return;
    }

    _directionsRerouteTimer?.cancel();
    _directionsRerouteTimer = Timer(
      _directionsRerouteInterval - now.difference(lastRerouteAt),
      () => _rerouteFromLatestLocation(DateTime.now()),
    );
  }

  void _rerouteFromLatestLocation(DateTime now) {
    _directionsRerouteTimer = null;
    if (_disposed ||
        !_directionsOpen ||
        !_directionsFollowCurrentLocation ||
        _directionsDestination == null) {
      return;
    }
    final current = _currentMapLocation;
    if (current == null) return;
    final nextOrigin = RouteCoordinate(
      latitude: current.latitude,
      longitude: current.longitude,
    );
    final previousRouteOrigin = _lastDirectionsRouteOrigin;
    if (previousRouteOrigin != null &&
        _distanceMeters(
              previousRouteOrigin.latitude,
              previousRouteOrigin.longitude,
              nextOrigin.latitude,
              nextOrigin.longitude,
            ) <
            _directionsRerouteDistanceMeters) {
      return;
    }
    _directionsOrigin = nextOrigin;
    _directionsOriginLabel = 'Your location';
    _lastDirectionsRouteOrigin = nextOrigin;
    _lastDirectionsRerouteAt = now;
    unawaited(calculateDirections());
  }

  Future<void> searchDirectionsOrigins(String query) async {
    final normalizedQuery = query.trim();
    if (normalizedQuery.length < 2) {
      _directionsOriginSearchRequestId++;
      _directionsOriginSuggestions = const [];
      _directionsOriginSearchStatus = normalizedQuery.isEmpty
          ? MapSearchStatus.idle
          : MapSearchStatus.error;
      _directionsOriginSearchError = normalizedQuery.isEmpty
          ? null
          : 'Enter at least 2 characters to search.';
      _notify();
      return;
    }

    final requestId = ++_directionsOriginSearchRequestId;
    _directionsOriginSuggestions = const [];
    _directionsOriginSearchStatus = MapSearchStatus.loading;
    _directionsOriginSearchError = null;
    _notify();
    try {
      final results = await _repository.searchPlaces(normalizedQuery);
      if (_disposed || requestId != _directionsOriginSearchRequestId) return;
      _directionsOriginSuggestions = results;
      _directionsOriginSearchStatus = MapSearchStatus.success;
    } on AppFailure catch (failure) {
      if (_disposed || requestId != _directionsOriginSearchRequestId) return;
      _directionsOriginSearchStatus = MapSearchStatus.error;
      _directionsOriginSearchError = failure.message;
    } catch (_) {
      if (_disposed || requestId != _directionsOriginSearchRequestId) return;
      _directionsOriginSearchStatus = MapSearchStatus.error;
      _directionsOriginSearchError =
          'Unable to search starting locations. Please try again.';
    }
    _notify();
  }

  Future<bool> selectDirectionsOrigin(LocationSuggestion suggestion) async {
    final requestId = ++_directionsOriginSearchRequestId;
    _directionsOriginSearchStatus = MapSearchStatus.loading;
    _directionsOriginSearchError = null;
    _notify();
    try {
      final detail = await _repository.getPlaceDetail(suggestion.refId);
      if (_disposed || requestId != _directionsOriginSearchRequestId) {
        return false;
      }
      if (!detail.hasValidCoordinates) {
        throw const AppFailure(
          FailureKind.server,
          'This location does not contain valid coordinates.',
        );
      }
      _directionsOriginSuggestions = const [];
      _directionsOriginSearchStatus = MapSearchStatus.success;
      setDirectionsOrigin(
        detail.latitude,
        detail.longitude,
        label: detail.name.trim().isNotEmpty
            ? detail.name.trim()
            : detail.display.trim(),
      );
      return true;
    } on AppFailure catch (failure) {
      if (_disposed || requestId != _directionsOriginSearchRequestId) {
        return false;
      }
      _directionsOriginSearchStatus = MapSearchStatus.error;
      _directionsOriginSearchError = failure.message;
    } catch (_) {
      if (_disposed || requestId != _directionsOriginSearchRequestId) {
        return false;
      }
      _directionsOriginSearchStatus = MapSearchStatus.error;
      _directionsOriginSearchError = 'Unable to load this starting location.';
    }
    _notify();
    return false;
  }

  void clearDirectionsOriginSearch() {
    _directionsOriginSearchRequestId++;
    _directionsOriginSuggestions = const [];
    _directionsOriginSearchStatus = MapSearchStatus.idle;
    _directionsOriginSearchError = null;
    _notify();
  }

  Future<void> calculateDirections() async {
    final origin = _directionsOrigin;
    final destination = _directionsDestination;
    if (origin == null || destination == null) {
      _directionsStatus = MapDirectionsStatus.error;
      _directionsError = 'Select an origin and destination first.';
      _notify();
      return;
    }

    final revision = ++_directionsRevision;
    _directionsStatus = MapDirectionsStatus.loading;
    _directionsPlan = null;
    _directionsError = null;
    _notify();
    try {
      final repository = _directionsRepository;
      if (repository == null) {
        throw const AppFailure(
          FailureKind.server,
          'Map directions is not configured.',
        );
      }
      final safeRepository = _safeDirectionsRepository;
      final result = safeRepository == null
          ? await repository.getDirections(
              origin: origin,
              destination: destination,
            )
          : await safeRepository.getSafeDirections(
              origin: origin,
              destination: destination,
            );
      if (_disposed || !_directionsOpen || revision != _directionsRevision) {
        return;
      }
      _directionsPlan = result;
      _directionsStatus = MapDirectionsStatus.success;
    } on AppFailure catch (failure) {
      if (_disposed || revision != _directionsRevision) return;
      _directionsStatus = MapDirectionsStatus.error;
      _directionsError = failure.message;
    } catch (_) {
      if (_disposed || revision != _directionsRevision) return;
      _directionsStatus = MapDirectionsStatus.error;
      _directionsError = 'Unable to calculate a route.';
    }
    _notify();
  }

  void cancelDirections() {
    _directionsRevision++;
    _directionsOpen = false;
    _directionsFollowCurrentLocation = false;
    _directionsRerouteTimer?.cancel();
    _directionsRerouteTimer = null;
    _lastDirectionsRouteOrigin = null;
    _lastDirectionsRerouteAt = null;
    _directionsOrigin = null;
    _directionsDestination = null;
    _directionsSosRequestId = null;
    _directionsOriginLabel = 'Your location';
    _directionsDestinationLabel = 'Destination';
    _directionsPlan = null;
    _directionsError = null;
    _directionsStatus = MapDirectionsStatus.idle;
    _directionsOriginSearchRequestId++;
    _directionsOriginSuggestions = const [];
    _directionsOriginSearchStatus = MapSearchStatus.idle;
    _directionsOriginSearchError = null;
    _notify();
  }

  void selectCheckpoint(CheckpointModel checkpoint) {
    _selectedLocation = null;
    _selectedCheckpoint = checkpoint;
    _selectedDangerousRoute = null;
    _selectedDangerZone = null;
    _isFollowingCurrentLocation = false;
    _notify();
  }

  void closeCheckpointDetails() {
    _selectedCheckpoint = null;
    _notify();
  }

  void selectDangerousRoute(DangerousRouteModel route) {
    _selectedLocation = null;
    _selectedCheckpoint = null;
    _selectedDangerousRoute = route;
    _selectedDangerZone = null;
    _isFollowingCurrentLocation = false;
    _notify();
  }

  void closeDangerousRouteDetails() {
    _selectedDangerousRoute = null;
    _notify();
  }

  void selectDangerZone(DangerZoneModel zone) {
    _selectedLocation = null;
    _selectedCheckpoint = null;
    _selectedDangerousRoute = null;
    _selectedDangerZone = zone;
    _isFollowingCurrentLocation = false;
    _notify();
  }

  void closeDangerZoneDetails() {
    _selectedDangerZone = null;
    _notify();
  }

  Future<bool> createDangerousRoute({
    required String name,
    required String description,
    required String riskLevel,
    required double startLatitude,
    required double startLongitude,
    required double endLatitude,
    required double endLongitude,
    String visibility = 'public',
    DateTime? expiresAt,
    List<DangerousRoutePoint> pathCoordinates = const [],
  }) async {
    final repository = _dangerousRouteRepository;
    if (repository == null || _isCreatingDangerousRoute) return false;
    _isCreatingDangerousRoute = true;
    _viewError = null;
    _notify();
    try {
      final imagePath = await _photoService.capture();
      if (imagePath == null) {
        throw const AppFailure(
          FailureKind.validation,
          'A current photo of the dangerous route area is required.',
        );
      }
      final route = await repository.createDangerousRoute(
        CreateDangerousRouteInput(
          name: name.trim(),
          description: description.trim().isEmpty ? null : description.trim(),
          startLatitude: startLatitude,
          startLongitude: startLongitude,
          endLatitude: endLatitude,
          endLongitude: endLongitude,
          riskLevel: riskLevel,
          expiresAt: expiresAt,
          visibility: visibility,
          imagePath: imagePath,
          pathCoordinates: pathCoordinates,
        ),
      );
      if (_disposed) return false;
      _dangerousRoutes = [
        route,
        ..._dangerousRoutes.where((item) => item.id != route.id),
      ];
      _selectedDangerousRoute = route;
      return true;
    } on AppFailure catch (failure) {
      if (!_disposed) _viewError = failure.message;
      return false;
    } catch (_) {
      if (!_disposed) {
        _viewError = 'Unable to create the dangerous route. Please try again.';
      }
      return false;
    } finally {
      if (!_disposed) {
        _isCreatingDangerousRoute = false;
        _notify();
      }
    }
  }

  Future<List<DangerousRoutePoint>?> resolveDangerousRoutePath({
    required double startLatitude,
    required double startLongitude,
    required double endLatitude,
    required double endLongitude,
  }) async {
    try {
      final repository = _directionsRepository;
      if (repository == null) return null;
      final route = await repository.getDirections(
        origin: RouteCoordinate(
          latitude: startLatitude,
          longitude: startLongitude,
        ),
        destination: RouteCoordinate(
          latitude: endLatitude,
          longitude: endLongitude,
        ),
      );
      return route.coordinates
          .map(
            (point) => DangerousRoutePoint(
              latitude: point.latitude,
              longitude: point.longitude,
            ),
          )
          .toList(growable: false);
    } catch (_) {
      _viewError =
          'Unable to follow roads between these points. Choose two points connected by a road.';
      _notify();
      return null;
    }
  }

  Future<bool> requestDangerousRouteUpdate({
    required DangerousRouteModel route,
    required String name,
    required String description,
    required String riskLevel,
    required double startLatitude,
    required double startLongitude,
    required double endLatitude,
    required double endLongitude,
    required String visibility,
    DateTime? expiresAt,
  }) async {
    final repository = _dangerousRouteRepository;
    if (repository == null || _isChangingDangerousRoute) return false;
    _isChangingDangerousRoute = true;
    _viewError = null;
    _notify();
    try {
      final request = await repository.requestDangerousRouteUpdate(
        route.id,
        CreateDangerousRouteInput(
          name: name.trim(),
          description: description.trim().isEmpty ? null : description.trim(),
          startLatitude: startLatitude,
          startLongitude: startLongitude,
          endLatitude: endLatitude,
          endLongitude: endLongitude,
          riskLevel: riskLevel,
          pathCoordinates: route.displayPath,
          visibility: visibility,
          expiresAt: expiresAt,
        ),
      );
      if (_disposed) return false;
      _replaceDangerousRoute(request.route);
      return true;
    } on AppFailure catch (failure) {
      if (!_disposed) _viewError = failure.message;
      return false;
    } catch (_) {
      if (!_disposed) {
        _viewError = 'Unable to submit the dangerous route update.';
      }
      return false;
    } finally {
      if (!_disposed) {
        _isChangingDangerousRoute = false;
        _notify();
      }
    }
  }

  Future<bool> requestDangerousRouteDelete(DangerousRouteModel route) async {
    final repository = _dangerousRouteRepository;
    if (repository == null || _isChangingDangerousRoute) return false;
    _isChangingDangerousRoute = true;
    _viewError = null;
    _notify();
    try {
      final request = await repository.requestDangerousRouteDelete(route.id);
      if (_disposed) return false;
      _replaceDangerousRoute(request.route);
      return true;
    } on AppFailure catch (failure) {
      if (!_disposed) _viewError = failure.message;
      return false;
    } catch (_) {
      if (!_disposed) {
        _viewError = 'Unable to submit the dangerous route deletion.';
      }
      return false;
    } finally {
      if (!_disposed) {
        _isChangingDangerousRoute = false;
        _notify();
      }
    }
  }

  Future<SafetyVerificationResult?> submitSafetyVerification({
    required String targetType,
    required String targetId,
    required SafetyVerificationAnswer answer,
    required DeviceLocation location,
  }) async {
    final repository = _safetyVerificationRepository;
    if (repository == null || _isSubmittingSafetyVerification) return null;
    _isSubmittingSafetyVerification = true;
    _viewError = null;
    _notify();
    try {
      final result = await repository.submitSafetyVerification(
        clientResponseId: UuidV7.generate(),
        targetType: targetType,
        targetId: targetId,
        answer: answer,
        latitude: location.latitude,
        longitude: location.longitude,
      );
      if (_disposed) return null;
      _submittedSafetyVerificationTargets = {
        ..._submittedSafetyVerificationTargets,
        '$targetType:$targetId',
      };
      if (result.targetArchived || result.targetExtended) {
        if (targetType == 'checkpoint') {
          await refreshCheckpoints();
        } else if (targetType == 'dangerous_route') {
          await refreshDangerousRoutes();
        } else {
          await refreshDangerZones();
        }
      }
      return result;
    } on AppFailure catch (failure) {
      if (!_disposed) _viewError = failure.message;
      return null;
    } catch (_) {
      if (!_disposed) _viewError = 'Unable to submit the safety verification.';
      return null;
    } finally {
      if (!_disposed) {
        _isSubmittingSafetyVerification = false;
        _notify();
      }
    }
  }

  Future<void> _loadSubmittedSafetyVerifications() async {
    final repository = _safetyVerificationRepository;
    _submittedSafetyVerificationsLoaded = false;
    _submittedSafetyVerificationTargets = const {};
    if (repository == null) return;
    try {
      final targets = await repository.getSubmittedSafetyVerifications();
      if (_disposed) return;
      _submittedSafetyVerificationTargets = targets
          .map((target) => target.key)
          .toSet();
      _submittedSafetyVerificationsLoaded = true;
    } catch (_) {
      // Do not prompt when the server cannot confirm whether this account
      // has already responded.
    }
  }

  void _replaceDangerousRoute(DangerousRouteModel route) {
    _dangerousRoutes = [
      route,
      ..._dangerousRoutes.where((item) => item.id != route.id),
    ];
    _selectedDangerousRoute = route;
  }

  Future<bool> createCheckpoint({
    required String name,
    required String description,
    required String riskLevel,
    String visibility = 'public',
    DateTime? expiresAt,
    double? latitude,
    double? longitude,
  }) async {
    if (_isCreatingCheckpoint) return false;
    _isCreatingCheckpoint = true;
    _viewError = null;
    _notify();
    try {
      final current = await _locationRepository.getCurrentPositionIfAuthorized(
        timeout: const Duration(seconds: 10),
      );
      if (current == null) {
        throw const AppFailure(
          FailureKind.validation,
          'Turn on location and grant location permission to create a checkpoint.',
        );
      }
      _currentMapLocation = current;
      _locationError = null;
      final targetLatitude = latitude ?? current.latitude;
      final targetLongitude = longitude ?? current.longitude;
      if (_distanceMeters(
            current.latitude,
            current.longitude,
            targetLatitude,
            targetLongitude,
          ) >
          200) {
        throw const AppFailure(
          FailureKind.validation,
          'Move within 200 metres of the selected checkpoint before taking its photo.',
        );
      }
      final imagePath = await _photoService.capture();
      if (imagePath == null) {
        throw const AppFailure(
          FailureKind.validation,
          'A current photo of the checkpoint area is required.',
        );
      }
      final checkpoint = await _repository.createCheckpoint(
        CreateCheckpointInput(
          clientRequestId: UuidV7.generate(),
          name: name.trim(),
          description: description.trim().isEmpty ? null : description.trim(),
          latitude: targetLatitude,
          longitude: targetLongitude,
          currentLatitude: current.latitude,
          currentLongitude: current.longitude,
          riskLevel: riskLevel,
          imagePath: imagePath,
          visibility: visibility,
          expiresAt: expiresAt,
        ),
      );
      if (_disposed) return false;
      _checkpoints = [
        checkpoint,
        ..._checkpoints.where((item) => item.id != checkpoint.id),
      ];
      _selectedCheckpoint = checkpoint;
      return true;
    } on AppFailure catch (failure) {
      if (_disposed) return false;
      _viewError = failure.message;
      return false;
    } catch (_) {
      if (_disposed) return false;
      _viewError = 'Unable to create the checkpoint. Please try again.';
      return false;
    } finally {
      if (!_disposed) {
        _isCreatingCheckpoint = false;
        _notify();
      }
    }
  }

  Future<bool> requestCheckpointUpdate({
    required CheckpointModel checkpoint,
    required String name,
    required String description,
    required String visibility,
    DateTime? expiresAt,
  }) async {
    if (_isChangingCheckpoint) return false;
    _isChangingCheckpoint = true;
    _viewError = null;
    _notify();
    try {
      final request = await _repository.requestCheckpointUpdate(
        checkpoint.id,
        UpdateCheckpointInput(
          name: name.trim(),
          description: description.trim().isEmpty ? null : description.trim(),
          visibility: visibility,
          expiresAt: expiresAt,
        ),
      );
      if (_disposed) return false;
      _replaceCheckpoint(request.checkpoint);
      return true;
    } on AppFailure catch (failure) {
      if (!_disposed) _viewError = failure.message;
      return false;
    } catch (_) {
      if (!_disposed) _viewError = 'Unable to submit the checkpoint update.';
      return false;
    } finally {
      if (!_disposed) {
        _isChangingCheckpoint = false;
        _notify();
      }
    }
  }

  Future<bool> requestCheckpointDelete(CheckpointModel checkpoint) async {
    if (_isChangingCheckpoint) return false;
    _isChangingCheckpoint = true;
    _viewError = null;
    _notify();
    try {
      final request = await _repository.requestCheckpointDelete(checkpoint.id);
      if (_disposed) return false;
      _replaceCheckpoint(request.checkpoint);
      return true;
    } on AppFailure catch (failure) {
      if (!_disposed) _viewError = failure.message;
      return false;
    } catch (_) {
      if (!_disposed) _viewError = 'Unable to submit the checkpoint deletion.';
      return false;
    } finally {
      if (!_disposed) {
        _isChangingCheckpoint = false;
        _notify();
      }
    }
  }

  void _replaceCheckpoint(CheckpointModel checkpoint) {
    _checkpoints = [
      checkpoint,
      ..._checkpoints.where((item) => item.id != checkpoint.id),
    ];
    _selectedCheckpoint = checkpoint;
  }

  static List<CheckpointModel> _mergeCheckpoints(
    List<CheckpointModel> publicCheckpoints,
    List<CheckpointModel> ownedCheckpoints,
  ) {
    final now = DateTime.now().toUtc();
    final merged = <String, CheckpointModel>{
      for (final checkpoint in publicCheckpoints)
        if (_isMapItemActive(checkpoint.expiresAt, now))
          checkpoint.id: checkpoint,
      for (final checkpoint in ownedCheckpoints)
        if ((checkpoint.status == 'approved' ||
                checkpoint.status == 'pending') &&
            _isMapItemActive(checkpoint.expiresAt, now))
          checkpoint.id: checkpoint,
    };
    return merged.values.toList(growable: false);
  }

  static List<DangerousRouteModel> _mergeDangerousRoutes(
    List<DangerousRouteModel> publicRoutes,
    List<DangerousRouteModel> ownedRoutes,
  ) {
    final now = DateTime.now().toUtc();
    final merged = <String, DangerousRouteModel>{
      for (final route in publicRoutes)
        if (_isMapItemActive(route.expiresAt, now))
          route.id: route,
      for (final route in ownedRoutes)
        if ((route.status == 'approved' || route.status == 'pending') &&
            _isMapItemActive(route.expiresAt, now))
          route.id: route,
    };
    return merged.values.toList(growable: false);
  }

  static bool _isMapItemActive(DateTime? expiresAt, DateTime now) =>
      expiresAt?.isAfter(now) ?? true;

  static double _distanceMeters(
    double firstLatitude,
    double firstLongitude,
    double secondLatitude,
    double secondLongitude,
  ) {
    const earthRadiusMeters = 6371000.0;
    double radians(double value) => value * math.pi / 180;
    final latitudeDelta = radians(secondLatitude - firstLatitude);
    final longitudeDelta = radians(secondLongitude - firstLongitude);
    final firstLatitudeRadians = radians(firstLatitude);
    final secondLatitudeRadians = radians(secondLatitude);
    final a =
        (math.pow(math.sin(latitudeDelta / 2), 2) +
                math.cos(firstLatitudeRadians) *
                    math.cos(secondLatitudeRadians) *
                    math.pow(math.sin(longitudeDelta / 2), 2))
            .toDouble();
    return earthRadiusMeters * 2 * math.atan2(math.sqrt(a), math.sqrt(1 - a));
  }

  void _evaluateNearbyDanger(DeviceLocation location) {
    if (!_dangerAlertStateLoaded) return;
    final now = DateTime.now().toUtc();
    final candidates = <NearbyDangerAlert>[];

    for (final checkpoint in _checkpoints) {
      if (checkpoint.status != 'approved' ||
          checkpoint.visibility != 'public' ||
          !checkpoint.hasValidCoordinates ||
          !_isMapItemActive(checkpoint.expiresAt, now)) {
        continue;
      }
      final distance = _distanceMeters(
        location.latitude,
        location.longitude,
        checkpoint.latitude,
        checkpoint.longitude,
      );
      candidates.add(
        NearbyDangerAlert(
          targetType: 'checkpoint',
          targetId: checkpoint.id,
          name: checkpoint.name,
          description: checkpoint.description,
          riskLevel: checkpoint.riskLevel,
          distanceMeters: distance,
        ),
      );
    }

    for (final route in _dangerousRoutes) {
      if (route.status != 'approved' ||
          route.visibility != 'public' ||
          !route.hasValidCoordinates ||
          !_isMapItemActive(route.expiresAt, now)) {
        continue;
      }
      final distance = route.distanceTo(location.latitude, location.longitude);
      candidates.add(
        NearbyDangerAlert(
          targetType: 'dangerous_route',
          targetId: route.id,
          name: route.name,
          description: route.description,
          riskLevel: route.riskLevel,
          distanceMeters: distance,
        ),
      );
    }

    for (final zone in _dangerZones) {
      if (zone.status != 'approved' ||
          !zone.hasValidBoundary ||
          !_isMapItemActive(zone.expiresAt, now)) {
        continue;
      }
      final distance = zone.distanceTo(location.latitude, location.longitude);
      candidates.add(
        NearbyDangerAlert(
          targetType: 'danger_zone',
          targetId: zone.id,
          name: zone.name,
          description: zone.description,
          riskLevel: zone.riskLevel,
          distanceMeters: distance,
        ),
      );
    }

    final candidatesByKey = {for (final item in candidates) item.key: item};
    final exitDistance =
        dangerAlertExitRadiusMeters +
        (location.accuracy.isFinite && location.accuracy > 0
            ? location.accuracy
            : 0);
    for (final key in _dangerAlertAcknowledgements.keys.toList()) {
      final candidate = candidatesByKey[key];
      if (candidate == null) continue;
      if (candidate.distanceMeters < exitDistance) {
        _dangerAlertOutsideSamples.remove(key);
        continue;
      }
      final samples = (_dangerAlertOutsideSamples[key] ?? 0) + 1;
      if (samples < _dangerAlertExitSampleCount) {
        _dangerAlertOutsideSamples[key] = samples;
        continue;
      }
      _dangerAlertOutsideSamples.remove(key);
      _dangerAlertAcknowledgements.remove(key);
      _removePersistedDangerAlertAcknowledgement(key);
    }

    final alerts =
        candidates
            .where((candidate) {
              if (candidate.distanceMeters > dangerAlertRadiusMeters) {
                return false;
              }
              final acknowledgement =
                  _dangerAlertAcknowledgements[candidate.key];
              return acknowledgement == null ||
                  _riskPriority(candidate.riskLevel) >
                      _riskPriority(acknowledgement.riskLevel);
            })
            .toList(growable: false)
          ..sort((first, second) {
            final riskComparison = _riskPriority(
              second.riskLevel,
            ).compareTo(_riskPriority(first.riskLevel));
            if (riskComparison != 0) {
              return riskComparison;
            }
            return first.distanceMeters.compareTo(second.distanceMeters);
          });
    _nearbyDangerAlert = alerts.firstOrNull;
  }

  int _riskPriority(String riskLevel) => switch (riskLevel.toLowerCase()) {
    'critical' => 4,
    'high' => 3,
    'medium' => 2,
    'low' => 1,
    _ => 0,
  };

  void _removePersistedDangerAlertAcknowledgement(String key) {
    final repository = _dangerAlertStateRepository;
    final ownerUserId = _dangerAlertOwnerUserId;
    if (repository == null || ownerUserId == null) return;
    unawaited(
      repository.removeAcknowledgement(ownerUserId, key).catchError((_) {
        if (_dangerAlertOwnerUserId == ownerUserId && !_disposed) {
          _dangerAlertStateError =
              'Unable to update saved danger alert acknowledgements.';
          _notify();
        }
      }),
    );
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _removeExpiredMapItems() {
    if (_disposed) return;
    final now = DateTime.now().toUtc();
    final checkpoints = _checkpoints
        .where(
          (item) => _isMapItemActive(item.expiresAt, now),
        )
        .toList(growable: false);
    final routes = _dangerousRoutes
        .where(
          (item) => _isMapItemActive(item.expiresAt, now),
        )
        .toList(growable: false);
    final zones = _dangerZones
        .where(
          (item) => _isMapItemActive(item.expiresAt, now),
        )
        .toList(growable: false);
    if (checkpoints.length == _checkpoints.length &&
        routes.length == _dangerousRoutes.length &&
        zones.length == _dangerZones.length) {
      return;
    }
    _checkpoints = checkpoints;
    _dangerousRoutes = routes;
    _dangerZones = zones;
    if (_selectedCheckpoint?.expiresAt case final expiresAt?
        when !expiresAt.isAfter(now)) {
      _selectedCheckpoint = null;
    }
    if (_selectedDangerousRoute?.expiresAt case final expiresAt?
        when !expiresAt.isAfter(now)) {
      _selectedDangerousRoute = null;
    }
    if (_selectedDangerZone?.expiresAt case final expiresAt?
        when !expiresAt.isAfter(now)) {
      _selectedDangerZone = null;
    }
    _notify();
  }

  @override
  void dispose() {
    _disposed = true;
    _circleRefresh?.cancel();
    _sosRefresh?.cancel();
    _mapItemExpiryRefresh?.cancel();
    _directionsRerouteTimer?.cancel();
    unawaited(stopCurrentLocationTracking());
    unawaited(stopRealtime());
    super.dispose();
  }
}
