import '../../../models/report_model.dart';
import '../report/submit_report_screen.dart';

import 'dart:async';
import 'dart:convert';
import 'dart:math' as math;
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:material_ui/material_ui.dart';
import 'package:mapbox_maps_flutter/mapbox_maps_flutter.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../config/api_config.dart';
import '../../widgets/map_comment_section.dart';
import '../../widgets/sos_request_details_sheet.dart';
import '../../widgets/sticky_comment_visibility.dart';
import '../../../models/checkpoint_model.dart';
import '../../../models/credibility_model.dart';
import '../../../models/dangerous_route_model.dart';
import '../../../models/danger_zone_model.dart';
import '../../../models/device_location.dart';
import '../../../models/location_model.dart';
import '../../../models/map_directions_model.dart';
import '../../../models/nearby_danger_alert.dart';
import '../../../models/safety_circle_model.dart';
import '../../../models/sos_model.dart';
import '../../../models/safety_verification_model.dart';
import '../../../providers/map_provider.dart';
import '../../../providers/credibility_provider.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../../providers/session_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../../utils/live_location_presentation.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_tabs.dart';
import '../../components/notification_bell.dart';
import '../../components/safety_verification_dialog.dart';
import '../../components/sos_user_profile_popup.dart';
import 'checkpoint_form_sheet.dart';
import 'dangerous_route_form_sheet.dart';

class MapScreen extends StatefulWidget {
  const MapScreen({super.key, this.initialDirectionsDestination});

  final LocationDetail? initialDirectionsDestination;

  @override
  State<MapScreen> createState() => _MapScreenState();
}

class _MapScreenState extends State<MapScreen> {
  static const _safetyVerificationRadiusMeters = 10.0;
  static const _safetyVerificationDelayAfterAlert = Duration(seconds: 15);
  static const _maritimeSourceId = 'vietnam-maritime-labels';
  static const _eastSeaLayerId = 'east-sea-label';
  static const _archipelagoLayerId = 'vietnam-archipelago-labels';
  static const _islandPointsLayerId = 'vietnam-island-points';
  static const _islandLabelsLayerId = 'vietnam-island-labels';
  static const _maritimeFeatures = {
    'type': 'FeatureCollection',
    'features': [
      {
        'type': 'Feature',
        'properties': {
          'label': 'Quần đảo Hoàng Sa (Việt Nam)',
          'kind': 'archipelago',
        },
        'geometry': {
          'type': 'Point',
          'coordinates': [111.617, 16.54],
        },
      },
      {
        'type': 'Feature',
        'properties': {
          'label': 'Quần đảo Trường Sa (Việt Nam)',
          'kind': 'archipelago',
        },
        'geometry': {
          'type': 'Point',
          'coordinates': [114.367, 10.183],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'BIỂN ĐÔNG', 'kind': 'sea'},
        'geometry': {
          'type': 'Point',
          'coordinates': [113.3, 13.5],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Hoàng Sa', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [111.617, 16.54],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Phú Lâm', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [112.339, 16.833],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Linh Côn', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [112.733, 16.667],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Tri Tôn', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [111.2, 15.783],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Song Tử Tây', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [114.329, 11.429],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Sơn Ca', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [114.478, 10.375],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Nam Yết', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [114.367, 10.183],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Sinh Tồn', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [114.33, 9.88],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo Trường Sa', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [111.917, 8.644],
        },
      },
      {
        'type': 'Feature',
        'properties': {'label': 'Đảo An Bang', 'kind': 'island'},
        'geometry': {
          'type': 'Point',
          'coordinates': [112.918, 7.887],
        },
      },
    ],
  };
  static final Point _vietnamCenter = Point(
    coordinates: Position(108.2772, 14.0583),
  );
  static const double _sharedLocationFocusZoom = 16.0;

  final TextEditingController _searchController = TextEditingController();
  Timer? _searchDebounce;
  late final CameraViewportState _initialViewport = _cameraViewport(
    _provider?.lastViewport,
  );
  MapProvider? _provider;
  SosProvider? _sosProvider;
  MapboxMap? _map;
  CircleAnnotationManager? _searchMarkerManager;
  PointAnnotationManager? _checkpointMarkerManager;
  Future<void> _checkpointRenderQueue = Future<void>.value();
  PolygonAnnotationManager? _checkpointRadiusManager;
  CircleAnnotationManager? _checkpointDraftMarkerManager;
  PolylineAnnotationManager? _dangerousRouteManager;
  CircleAnnotationManager? _dangerousRouteEndpointManager;
  PolylineAnnotationManager? _dangerousRouteDraftManager;
  PolylineAnnotationManager? _directionsPolylineManager;
  CircleAnnotationManager? _directionsPointManager;
  PolygonAnnotationManager? _dangerZoneManager;
  CircleAnnotationManager? _currentLocationMarkerManager;
  CircleAnnotationManager? _sosPulseManager;
  PointAnnotationManager? _sosIconManager;
  List<CircleAnnotation> _sosPulseAnnotations = const [];
  Timer? _sosPulseTimer;
  Uint8List? _sosMarkerImage;
  final Map<int, Uint8List> _checkpointMarkerImages = {};
  DateTime? _sosPulseStartedAt;
  bool _pulseUpdatePending = false;
  Cancelable? _checkpointTapListener;
  Cancelable? _dangerousRouteTapListener;
  Cancelable? _dangerZoneTapListener;
  Cancelable? _sosTapListener;
  final Map<String, CheckpointModel> _checkpointByAnnotationId = {};
  final Map<String, DangerousRouteModel> _dangerousRouteByAnnotationId = {};
  final Map<String, DangerZoneModel> _dangerZoneByAnnotationId = {};
  final Map<String, ActiveSosMapItem> _sosByAnnotationId = {};
  Map<String, _ProjectedCircleLocation> _projectedCircleLocations = const {};
  ui.Size _mapSize = ui.Size.zero;
  String? _selectedCircleKey;
  bool _projectingLocations = false;
  bool _projectionQueued = false;
  bool _cameraReady = false;
  Object? _renderedCircleLocations;
  LocationDetail? _renderedLocation;
  DeviceLocation? _renderedCurrentLocation;
  List<CheckpointModel>? _renderedCheckpoints;
  List<DangerousRouteModel>? _renderedDangerousRoutes;
  List<DangerZoneModel>? _renderedDangerZones;
  List<ActiveSosMapItem>? _renderedActiveSosRequests;
  MapDirectionsPlan? _renderedDirectionsPlan;
  String? _configuredToken;
  bool _hasAutoFocusedCurrentLocation = false;
  bool _initialDirectionsApplied = false;
  bool _isSelectingCheckpointLocation = false;
  bool _isOpeningCheckpointSheet = false;
  bool _isSelectingDangerousRoute = false;
  bool _isSelectingDirectionsOrigin = false;
  final List<Position> _dangerousRouteDraftPoints = [];
  final Set<String> _promptedSafetyTargets = {};
  bool _verificationPromptOpen = false;
  DateTime? _lastVerificationPromptAt;
  Timer? _safetyVerificationTimer;
  Timer? _delayedSafetyVerificationTimer;
  DateTime? _safetyVerificationAvailableAt;
  bool _dangerAlertDialogOpen = false;
  bool _credibilityAccessRequested = false;
  bool? _wasMainMapTabActive;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final tabs = MainTabScope.of(context);
    final isMainMapTabActive = tabs?.selectedIndex == 2;
    final wasMainMapTabActive = _wasMainMapTabActive;
    _wasMainMapTabActive = tabs == null ? null : isMainMapTabActive;
    if (wasMainMapTabActive == false && isMainMapTabActive) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted || MainTabScope.maybeOf(context)?.selectedIndex != 2) {
          return;
        }
        unawaited(_focusCurrentLocationOnTabReturn());
      });
    }
    final provider = context.read<MapProvider>();
    _safetyVerificationTimer ??= Timer.periodic(
      const Duration(seconds: 30),
      (_) => _checkNearbySafetyVerification(),
    );
    if (!_credibilityAccessRequested) {
      _credibilityAccessRequested = true;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) {
          final credibility = context.read<CredibilityProvider?>();
          if (credibility != null) {
            unawaited(credibility.fetchAccessStatus());
          }
        }
      });
    }
    if (!identical(provider, _provider)) {
      _provider?.removeListener(_onProviderChanged);
      _checkpointTapListener?.cancel();
      _dangerousRouteTapListener?.cancel();
      _dangerZoneTapListener?.cancel();
      _sosTapListener?.cancel();
      _provider = provider..addListener(_onProviderChanged);
      _renderedLocation = provider.selectedLocation;
      _renderedCurrentLocation = provider.currentMapLocation;
      if (provider.viewStatus == MapViewStatus.idle) {
        WidgetsBinding.instance.addPostFrameCallback((_) {
          if (mounted) unawaited(provider.initialize());
        });
      }
      if (provider.circleLocationsEnabled) {
        WidgetsBinding.instance.addPostFrameCallback((_) {
          if (mounted) unawaited(context.read<SafetyCircleProvider>().load());
        });
      }
    }
    final initialDestination = widget.initialDirectionsDestination;
    if (!_initialDirectionsApplied &&
        initialDestination != null &&
        initialDestination.hasValidCoordinates) {
      _initialDirectionsApplied = true;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) provider.startDirectionsTo(initialDestination);
      });
    }
    final sosProvider = context.read<SosProvider?>();
    if (!identical(sosProvider, _sosProvider)) {
      _sosProvider?.removeListener(_onSosProviderChanged);
      _sosProvider = sosProvider?..addListener(_onSosProviderChanged);
    }
  }

  @override
  void dispose() {
    _provider?.removeListener(_onProviderChanged);
    unawaited(_provider?.stopCurrentLocationTracking() ?? Future<void>.value());
    _sosProvider?.removeListener(_onSosProviderChanged);
    _checkpointTapListener?.cancel();
    _dangerousRouteTapListener?.cancel();
    _dangerZoneTapListener?.cancel();
    _sosTapListener?.cancel();
    _searchDebounce?.cancel();
    _safetyVerificationTimer?.cancel();
    _delayedSafetyVerificationTimer?.cancel();
    _stopSosPulse();
    unawaited(_directionsPolylineManager?.deleteAll());
    unawaited(_directionsPointManager?.deleteAll());
    _searchController.dispose();
    super.dispose();
  }

  void _onProviderChanged() {
    var shouldCheckSafetyVerification = false;
    final circles = _provider?.circleLocations;
    if (!identical(circles, _renderedCircleLocations)) {
      _renderedCircleLocations = circles;
      if (_selectedCircleKey != null &&
          !(circles ?? const <CircleLiveLocation>[]).any(
            (item) => item.key == _selectedCircleKey,
          )) {
        _selectedCircleKey = null;
      }
    }
    _queueLocationProjection();
    final location = _provider?.selectedLocation;
    if (!identical(location, _renderedLocation)) {
      _renderedLocation = location;
      if (location != null && _selectedCircleKey != null) {
        _selectedCircleKey = null;
      }
      if (location == null) {
        unawaited(_searchMarkerManager?.deleteAll());
        if (_allActiveSosLocations case final active when active.isNotEmpty) {
          unawaited(_showActiveSosLocations(active));
        }
      } else {
        _stopSosPulse();
        unawaited(_clearSosMarkers());
        unawaited(_showLocation(location));
      }
    }
    final currentLocation = _provider?.currentMapLocation;
    if (!identical(currentLocation, _renderedCurrentLocation)) {
      _renderedCurrentLocation = currentLocation;
      shouldCheckSafetyVerification = currentLocation != null;
      if (currentLocation != null) {
        unawaited(
          _showCurrentLocation(
            currentLocation,
            focus: _provider?.isFollowingCurrentLocation == true,
            followAnimation: true,
          ),
        );
      }
    }
    final checkpoints = _provider?.checkpoints;
    if (!identical(checkpoints, _renderedCheckpoints) && checkpoints != null) {
      _renderedCheckpoints = checkpoints;
      shouldCheckSafetyVerification = true;
      unawaited(_renderCheckpointsSafely(checkpoints));
    }
    final dangerousRoutes = _provider?.dangerousRoutes;
    if (!identical(dangerousRoutes, _renderedDangerousRoutes) &&
        dangerousRoutes != null) {
      _renderedDangerousRoutes = dangerousRoutes;
      shouldCheckSafetyVerification = true;
      unawaited(_renderDangerousRoutes(dangerousRoutes));
    }
    final dangerZones = _provider?.dangerZones;
    if (!identical(dangerZones, _renderedDangerZones) && dangerZones != null) {
      _renderedDangerZones = dangerZones;
      shouldCheckSafetyVerification = true;
      unawaited(_renderDangerZones(dangerZones));
    }
    if (shouldCheckSafetyVerification && currentLocation != null) {
      _checkNearbySafetyVerification();
    }
    final dangerAlert = _provider?.nearbyDangerAlert;
    if (dangerAlert != null && !_dangerAlertDialogOpen) {
      _dangerAlertDialogOpen = true;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted) {
          _dangerAlertDialogOpen = false;
          return;
        }
        unawaited(_showNearbyDangerAlert(dangerAlert));
      });
    }
    final activeSosRequests = _provider?.activeSosRequests;
    if (!identical(activeSosRequests, _renderedActiveSosRequests) &&
        activeSosRequests != null) {
      _renderedActiveSosRequests = activeSosRequests;
      if (_provider?.selectedLocation == null) {
        unawaited(_showActiveSosLocations(_allActiveSosLocations));
      }
    }
    final directionsPlan = _provider?.directionsPlan;
    if (!identical(directionsPlan, _renderedDirectionsPlan)) {
      _renderedDirectionsPlan = directionsPlan;
      unawaited(_renderDirections(directionsPlan));
    }
  }

  Future<void> _showNearbyDangerAlert(NearbyDangerAlert alert) async {
    final provider = _provider;
    if (!mounted || provider?.nearbyDangerAlert?.key != alert.key) {
      _dangerAlertDialogOpen = false;
      return;
    }
    await showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (dialogContext) => AlertDialog(
        icon: Icon(
          Icons.warning_amber_rounded,
          size: 48,
          color: Theme.of(dialogContext).colorScheme.error,
        ),
        title: const Text('Danger nearby'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'You are approaching a ${alert.typeLabel}: ${alert.name}.',
              style: const TextStyle(fontWeight: FontWeight.w600),
            ),
            const SizedBox(height: 8),
            Text('Risk level: ${alert.riskLevel.toUpperCase()}'),
            Text('Distance: about ${alert.distanceMeters.round()} m'),
            if (alert.description?.trim().isNotEmpty == true) ...[
              const SizedBox(height: 8),
              Text(alert.description!.trim()),
            ],
            const SizedBox(height: 12),
            const Text(
              'Slow down, stay alert, and choose another route if possible.',
            ),
          ],
        ),
        actions: [
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(),
            child: const Text('I understand'),
          ),
        ],
      ),
    );
    _dangerAlertDialogOpen = false;
    if (provider != null) {
      await provider.acknowledgeNearbyDangerAlert(alert.key);
    }
    _safetyVerificationAvailableAt = DateTime.now().add(
      _safetyVerificationDelayAfterAlert,
    );
    _delayedSafetyVerificationTimer?.cancel();
    _delayedSafetyVerificationTimer = Timer(
      _safetyVerificationDelayAfterAlert,
      _checkNearbySafetyVerification,
    );
  }

  void _checkNearbySafetyVerification() {
    if (!mounted ||
        _verificationPromptOpen ||
        _dangerAlertDialogOpen ||
        _isSelectingCheckpointLocation ||
        _isSelectingDangerousRoute ||
        _isSelectingDirectionsOrigin ||
        _provider?.directionsOpen == true ||
        _provider?.nearbyDangerAlert != null) {
      return;
    }
    final tabs = MainTabScope.maybeOf(context);
    if (tabs != null && tabs.selectedIndex != 2) return;
    final availableAt = _safetyVerificationAvailableAt;
    if (availableAt != null && DateTime.now().isBefore(availableAt)) return;
    final location = _provider?.currentMapLocation;
    if (location != null) {
      unawaited(_promptForNearbySafetyVerification(location));
    }
  }

  Future<void> _promptForNearbySafetyVerification(
    DeviceLocation location,
  ) async {
    if (!mounted || _verificationPromptOpen || _dangerAlertDialogOpen) return;
    final userType = context.read<SessionProvider>().currentUser?.userType;
    if (userType != 'Customer' && userType != 'Supporter') return;
    final lastPromptAt = _lastVerificationPromptAt;
    if (lastPromptAt != null &&
        DateTime.now().difference(lastPromptAt) < const Duration(minutes: 1)) {
      return;
    }

    String? targetType;
    String? targetId;
    String? targetName;
    DateTime? targetExpiresAt;
    var nearestDistance = double.infinity;
    final provider = _provider;
    if (provider == null) return;
    final now = DateTime.now();
    for (final checkpoint in provider.checkpoints) {
      final key = 'checkpoint:${checkpoint.id}';
      if (checkpoint.status != 'approved' ||
          checkpoint.visibility != 'public' ||
          !checkpoint.isSafetyVerificationDue(now) ||
          !provider.canSubmitSafetyVerification('checkpoint', checkpoint.id) ||
          _promptedSafetyTargets.contains(key)) {
        continue;
      }
      final distance = provider.distanceFromCurrent(
        checkpoint.latitude,
        checkpoint.longitude,
      );
      if (distance != null &&
          distance <= _safetyVerificationRadiusMeters &&
          distance < nearestDistance) {
        nearestDistance = distance;
        targetType = 'checkpoint';
        targetId = checkpoint.id;
        targetName = checkpoint.name;
        targetExpiresAt = checkpoint.expiresAt;
      }
    }
    for (final route in provider.dangerousRoutes) {
      final key = 'dangerous_route:${route.id}';
      if (route.status != 'approved' ||
          route.visibility != 'public' ||
          !route.isSafetyVerificationDue(now) ||
          !provider.canSubmitSafetyVerification('dangerous_route', route.id) ||
          _promptedSafetyTargets.contains(key)) {
        continue;
      }
      final distance = route.distanceTo(location.latitude, location.longitude);
      if (distance <= _safetyVerificationRadiusMeters &&
          distance < nearestDistance) {
        nearestDistance = distance;
        targetType = 'dangerous_route';
        targetId = route.id;
        targetName = route.name;
        targetExpiresAt = route.expiresAt;
      }
    }
    for (final zone in provider.dangerZones) {
      final key = 'danger_zone:${zone.id}';
      if (zone.status != 'approved' ||
          !zone.isSafetyVerificationDue(now) ||
          !provider.canSubmitSafetyVerification('danger_zone', zone.id) ||
          _promptedSafetyTargets.contains(key)) {
        continue;
      }
      final distance = zone.distanceTo(location.latitude, location.longitude);
      if (distance <= _safetyVerificationRadiusMeters &&
          distance < nearestDistance) {
        nearestDistance = distance;
        targetType = 'danger_zone';
        targetId = zone.id;
        targetName = zone.name;
        targetExpiresAt = zone.expiresAt;
      }
    }
    if (targetType == null || targetId == null) return;

    final targetKey = '$targetType:$targetId';
    _promptedSafetyTargets.add(targetKey);
    _verificationPromptOpen = true;
    _lastVerificationPromptAt = DateTime.now();
    final answer = await showModalBottomSheet<SafetyVerificationAnswer>(
      context: context,
      useSafeArea: true,
      isScrollControlled: true,
      showDragHandle: true,
      backgroundColor: Colors.transparent,
      builder: (_) => SafetyVerificationDialog(
        targetName: targetName ?? 'Nearby warning',
        targetType: targetType!,
        expiresAt: targetExpiresAt,
      ),
    );
    _verificationPromptOpen = false;
    if (!mounted || answer == null) return;
    final result = await provider.submitSafetyVerification(
      targetType: targetType,
      targetId: targetId,
      answer: answer,
      location: location,
    );
    if (!mounted) return;
    if (result == null) {
      _promptedSafetyTargets.remove(targetKey);
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          result == null
              ? provider.viewError ?? 'Unable to submit your verification.'
              : result.targetArchived
              ? 'Thank you. This warning is now marked as safe.'
              : result.targetExtended
              ? 'Thank you. This warning has been extended.'
              : 'Thank you. Your verification has been recorded.',
        ),
      ),
    );
  }

  void _onSosProviderChanged() {
    if (mounted) setState(() {});
    if (_provider?.selectedLocation != null) return;
    final active = _allActiveSosLocations;
    if (active.isEmpty) {
      _stopSosPulse();
      unawaited(_clearSosMarkers());
    } else {
      unawaited(_showActiveSosLocations(active, focus: true));
    }
  }

  LocationDetail? get _activeSosLocation {
    final provider = _sosProvider;
    final latitude = provider?.activeLatitude;
    final longitude = provider?.activeLongitude;
    if (provider == null ||
        !provider.isSosActive ||
        latitude == null ||
        longitude == null) {
      return null;
    }
    return LocationDetail(
      display: 'Latest SOS location',
      name: 'SOS location',
      address: '',
      street: '',
      ward: '',
      district: '',
      city: '',
      latitude: latitude,
      longitude: longitude,
    );
  }

  List<ActiveSosMapItem> get _allActiveSosLocations {
    final remote = _provider?.activeSosRequests ?? const <ActiveSosMapItem>[];
    final local = _activeSosLocation;
    final localId = _sosProvider?.lastSosId;
    if (local == null || localId == null) return remote;
    return [
      ActiveSosMapItem(
        id: localId,
        requesterUserId: '',
        requesterName: 'You',
        latitude: local.latitude,
        longitude: local.longitude,
        locationCapturedAt:
            _sosProvider?.activeLocationCapturedAt ??
            _sosProvider?.activeSos?.locationCapturedAt ??
            DateTime.now().toUtc(),
        dangerLevel: 'high',
        status: 'active',
        triggeredAt: DateTime.now().toUtc(),
      ),
      ...remote.where((request) => request.id != localId),
    ];
  }

  void _onMapCreated(MapboxMap map) {
    _map = map;
    _cameraReady = false;
    _hasAutoFocusedCurrentLocation = false;
    unawaited(_initializeMap(map));
  }

  Future<void> _initializeMap(MapboxMap map) async {
    await _restoreCamera(map);
    await _prepareMarkerManager();
    if (!mounted || !identical(map, _map)) return;
    await _focusCurrentLocationOnOpen();
  }

  Future<void> _focusCurrentLocationOnOpen() async {
    if (_hasAutoFocusedCurrentLocation) return;
    _hasAutoFocusedCurrentLocation = true;
    await _focusCurrentLocation();
  }

  Future<void> _focusCurrentLocationOnTabReturn() async {
    if (_map == null || _currentLocationMarkerManager == null) return;
    await _focusCurrentLocation();
  }

  Future<void> _focusCurrentLocation() async {
    final provider = _provider;
    if (provider == null) return;
    final map = _map;
    final location = await provider.startCurrentLocationTracking(
      requestPermissionIfDenied: true,
      preferLastKnownPosition: true,
    );
    if (!mounted || !identical(map, _map) || location == null) return;
    await _showCurrentLocation(location);
  }

  Future<void> _addVietnamMaritimeLayers() async {
    final map = _map;
    if (map == null) return;
    try {
      await map.style.addSource(
        GeoJsonSource(
          id: _maritimeSourceId,
          data: jsonEncode(_maritimeFeatures),
        ),
      );
      await map.style.addLayer(
        SymbolLayer(
          id: _eastSeaLayerId,
          sourceId: _maritimeSourceId,
          minZoom: 3,
          maxZoom: 9,
          filter: const [
            '==',
            ['get', 'kind'],
            'sea',
          ],
          textFieldExpression: const ['get', 'label'],
          textSizeExpression: const [
            'interpolate',
            ['linear'],
            ['zoom'],
            3,
            14,
            7,
            22,
          ],
          textLetterSpacing: 0.15,
          textAllowOverlap: true,
          textIgnorePlacement: true,
          textColor: 0xFF356B8C,
          textHaloColor: 0xE6FFFFFF,
          textHaloWidth: 1.5,
        ),
      );
      await map.style.addLayer(
        SymbolLayer(
          id: _archipelagoLayerId,
          sourceId: _maritimeSourceId,
          minZoom: 3,
          maxZoom: 8,
          filter: const [
            '==',
            ['get', 'kind'],
            'archipelago',
          ],
          textFieldExpression: const ['get', 'label'],
          textSizeExpression: const [
            'interpolate',
            ['linear'],
            ['zoom'],
            3,
            11,
            7,
            16,
          ],
          textMaxWidth: 14,
          textAllowOverlap: true,
          textIgnorePlacement: true,
          textColor: 0xFF8A2D1D,
          textHaloColor: 0xF2FFFFFF,
          textHaloWidth: 1.5,
        ),
      );
      await map.style.addLayer(
        CircleLayer(
          id: _islandPointsLayerId,
          sourceId: _maritimeSourceId,
          minZoom: 6,
          filter: const [
            '==',
            ['get', 'kind'],
            'island',
          ],
          circleRadiusExpression: const [
            'interpolate',
            ['linear'],
            ['zoom'],
            6,
            3,
            12,
            7,
            18,
            10,
          ],
          circleColor: 0xFFD63C2F,
          circleStrokeColor: 0xFFFFFFFF,
          circleStrokeWidth: 2,
        ),
      );
      await map.style.addLayer(
        SymbolLayer(
          id: _islandLabelsLayerId,
          sourceId: _maritimeSourceId,
          minZoom: 6,
          filter: const [
            '==',
            ['get', 'kind'],
            'island',
          ],
          textFieldExpression: const ['get', 'label'],
          textSizeExpression: const [
            'interpolate',
            ['linear'],
            ['zoom'],
            6,
            11,
            12,
            15,
          ],
          textAnchor: TextAnchor.LEFT,
          textOffset: const [0.8, 0],
          textMaxWidth: 12,
          textAllowOverlap: true,
          textIgnorePlacement: true,
          textColor: 0xFF641D14,
          textHaloColor: 0xFAFFFFFF,
          textHaloWidth: 2,
        ),
      );
    } catch (_) {
      // The base map remains usable if a custom label layer cannot be added.
    }
  }

  CameraViewportState _cameraViewport(MapViewport? viewport) =>
      CameraViewportState(
        center: viewport == null
            ? _vietnamCenter
            : Point(
                coordinates: Position(viewport.longitude, viewport.latitude),
              ),
        zoom: viewport?.zoom ?? 4.6,
        bearing: viewport?.bearing,
        pitch: viewport?.pitch,
        padding: viewport == null
            ? null
            : EdgeInsets.fromLTRB(
                viewport.paddingLeft,
                viewport.paddingTop,
                viewport.paddingRight,
                viewport.paddingBottom,
              ),
      );

  Future<void> _restoreCamera(MapboxMap map) async {
    final viewport = _provider?.lastViewport;
    try {
      await map.setCamera(
        CameraOptions(
          center: viewport == null
              ? _vietnamCenter
              : Point(
                  coordinates: Position(viewport.longitude, viewport.latitude),
                ),
          zoom: viewport?.zoom ?? 4.6,
          bearing: viewport?.bearing ?? 0,
          pitch: viewport?.pitch ?? 0,
          padding: MbxEdgeInsets(
            top: viewport?.paddingTop ?? 0,
            left: viewport?.paddingLeft ?? 0,
            bottom: viewport?.paddingBottom ?? 0,
            right: viewport?.paddingRight ?? 0,
          ),
        ),
      );
    } catch (_) {
      // MapWidget's initial viewport remains the fallback if restoration fails.
    }
    if (!mounted || !identical(map, _map)) return;
    _cameraReady = true;
    _queueLocationProjection();
  }

  void _onCameraChanged(CameraChangedEventData event) {
    if (!_cameraReady || ModalRoute.of(context)?.isCurrent != true) return;
    final camera = event.cameraState;
    _provider?.rememberViewport(
      MapViewport(
        latitude: camera.center.coordinates.lat.toDouble(),
        longitude: camera.center.coordinates.lng.toDouble(),
        zoom: camera.zoom,
        bearing: camera.bearing,
        pitch: camera.pitch,
        paddingTop: camera.padding.top,
        paddingLeft: camera.padding.left,
        paddingBottom: camera.padding.bottom,
        paddingRight: camera.padding.right,
      ),
    );
    _queueLocationProjection();
  }

  Future<void> _focusCircleLocation(CircleLiveLocation location) async {
    setState(() => _selectedCircleKey = location.key);
    _provider?.clearSelection();
    await _map?.flyTo(
      CameraOptions(
        center: Point(
          coordinates: Position(location.longitude, location.latitude),
        ),
        zoom: _sharedLocationFocusZoom,
        padding: MbxEdgeInsets(top: 150, left: 24, bottom: 180, right: 24),
      ),
      MapAnimationOptions(duration: 900),
    );
    _queueLocationProjection();
  }

  Future<void> _openCircleLocationSheet(CircleLiveLocation location) async {
    await _focusCircleLocation(location);
    if (!mounted ||
        !(_provider?.circleLocations.any((item) => item.key == location.key) ??
            false)) {
      return;
    }
    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _CircleMemberLocationSheet(locationKey: location.key),
    );
    if (!mounted || _selectedCircleKey != location.key) return;
    setState(() => _selectedCircleKey = null);
    _queueLocationProjection();
  }

  void _queueLocationProjection() {
    if (_projectingLocations) {
      _projectionQueued = true;
      return;
    }
    unawaited(_updateProjectedLocations());
  }

  Future<void> _updateProjectedLocations() async {
    _projectingLocations = true;
    try {
      do {
        _projectionQueued = false;
        await _projectCurrentLocations();
      } while (_projectionQueued && mounted);
    } finally {
      _projectingLocations = false;
    }
  }

  Future<void> _projectCurrentLocations() async {
    final map = _map;
    final provider = _provider;
    final size = _mapSize;
    if (map == null ||
        provider == null ||
        !_cameraReady ||
        !provider.circleLocationsEnabled ||
        size.isEmpty) {
      if (mounted && _projectedCircleLocations.isNotEmpty) {
        setState(() => _projectedCircleLocations = const {});
      }
      return;
    }
    final next = <String, _ProjectedCircleLocation>{};
    // The usable top edge starts below the search field and Circle toggle.
    // Keep the avatar clear of the member card and map controls at the bottom.
    const sideInset = 30.0;
    const topInset = 166.0;
    final bottomInset =
        _selectedCircleKey != null || provider.selectedLocation != null
        ? 165.0
        : 55.0;
    final edgeRect = ui.Rect.fromLTRB(
      sideInset,
      math.min(topInset, size.height - bottomInset - 1),
      size.width - sideInset,
      size.height - bottomInset,
    );
    final viewportRect = Offset.zero & size;
    final origin = Offset(size.width / 2, size.height / 2);
    for (final location in provider.circleLocations) {
      try {
        final pixel = await map.pixelForCoordinate(
          Point(coordinates: Position(location.longitude, location.latitude)),
        );
        if (!mounted || !identical(map, _map)) return;
        final target = Offset(pixel.x, pixel.y);
        if (!target.dx.isFinite || !target.dy.isFinite) continue;
        if (viewportRect.contains(target)) {
          next[location.key] = _ProjectedCircleLocation(target, false);
          continue;
        }
        final direction = target - origin;
        final scale = math.min(
          direction.dx > 0
              ? (edgeRect.right - origin.dx) / direction.dx
              : direction.dx < 0
              ? (edgeRect.left - origin.dx) / direction.dx
              : double.infinity,
          direction.dy > 0
              ? (edgeRect.bottom - origin.dy) / direction.dy
              : direction.dy < 0
              ? (edgeRect.top - origin.dy) / direction.dy
              : double.infinity,
        );
        next[location.key] = _ProjectedCircleLocation(
          origin + direction * scale,
          true,
        );
      } catch (_) {
        // One invalid coordinate must not hide the other members.
      }
    }
    if (mounted && identical(map, _map) && provider.circleLocationsEnabled) {
      setState(() => _projectedCircleLocations = next);
    }
  }

  String? _avatarUrlFor(
    CircleLiveLocation location,
    SafetyCircleProvider circles,
  ) {
    final own = circles.ownCircle;
    if (own?.id == location.circleId) {
      for (final person in [own!.owner, ...own.members]) {
        if (person.id == location.userId) return person.avatarUrl;
      }
    }
    for (final membership in circles.memberships) {
      if (membership.id != location.circleId) continue;
      for (final person in membership.members) {
        if (person.id == location.userId) return person.avatarUrl;
      }
      if (membership.ownerName == location.name) {
        return membership.ownerAvatarUrl;
      }
    }
    return null;
  }

  Future<void> _prepareMarkerManager() async {
    final map = _map;
    if (map == null) return;
    final checkpointRadiusManager = await map.annotations
        .createPolygonAnnotationManager();
    final currentLocationManager = await map.annotations
        .createCircleAnnotationManager();
    final searchManager = await map.annotations.createCircleAnnotationManager();
    final checkpointManager = await map.annotations
        .createPointAnnotationManager();
    final checkpointDraftMarkerManager = await map.annotations
        .createCircleAnnotationManager();
    final dangerousRouteManager = await map.annotations
        .createPolylineAnnotationManager();
    final dangerousRouteEndpointManager = await map.annotations
        .createCircleAnnotationManager();
    final dangerousRouteDraftManager = await map.annotations
        .createPolylineAnnotationManager();
    final directionsPolylineManager = await map.annotations
        .createPolylineAnnotationManager();
    final directionsPointManager = await map.annotations
        .createCircleAnnotationManager();
    final dangerZoneManager = await map.annotations
        .createPolygonAnnotationManager();
    final sosPulseManager = await map.annotations
        .createCircleAnnotationManager();
    final sosIconManager = await map.annotations.createPointAnnotationManager();
    if (!mounted || !identical(map, _map)) return;
    _searchMarkerManager = searchManager;
    _checkpointMarkerManager = checkpointManager;
    _checkpointRadiusManager = checkpointRadiusManager;
    _checkpointDraftMarkerManager = checkpointDraftMarkerManager;
    _dangerousRouteManager = dangerousRouteManager;
    _dangerousRouteEndpointManager = dangerousRouteEndpointManager;
    _dangerousRouteDraftManager = dangerousRouteDraftManager;
    _directionsPolylineManager = directionsPolylineManager;
    _directionsPointManager = directionsPointManager;
    _dangerZoneManager = dangerZoneManager;
    _currentLocationMarkerManager = currentLocationManager;
    _sosPulseManager = sosPulseManager;
    _sosIconManager = sosIconManager;
    await checkpointManager.setIconAllowOverlap(true);
    await checkpointManager.setIconIgnorePlacement(true);
    await sosIconManager.setIconAllowOverlap(true);
    await sosIconManager.setIconIgnorePlacement(true);
    _checkpointTapListener = checkpointManager.tapEvents(
      onTap: (annotation) {
        final checkpoint = _checkpointByAnnotationId[annotation.id];
        if (checkpoint != null) {
          if (_selectedCircleKey != null && mounted) {
            setState(() => _selectedCircleKey = null);
          }
          unawaited(_openCheckpoint(checkpoint));
        }
      },
    );
    _dangerousRouteTapListener = dangerousRouteManager.tapEvents(
      onTap: (annotation) {
        final route = _dangerousRouteByAnnotationId[annotation.id];
        if (route != null) unawaited(_openDangerousRoute(route));
      },
    );
    _dangerZoneTapListener = dangerZoneManager.tapEvents(
      onTap: (annotation) {
        final zone = _dangerZoneByAnnotationId[annotation.id];
        if (zone != null) _provider?.selectDangerZone(zone);
      },
    );
    _sosTapListener = sosIconManager.tapEvents(
      onTap: (annotation) {
        final request = _sosByAnnotationId[annotation.id];
        if (request != null) _openSosRequestDetails(request);
      },
    );
    await _renderCheckpointsSafely(_provider?.checkpoints ?? const []);
    await _renderDangerousRoutes(_provider?.dangerousRoutes ?? const []);
    await _renderDangerZones(_provider?.dangerZones ?? const []);
    await _renderDirections(_provider?.directionsPlan);
    final selected = _provider?.selectedLocation;
    if (selected != null) {
      await _showLocation(selected, focus: false);
    } else if (_allActiveSosLocations case final active
        when active.isNotEmpty) {
      await _showActiveSosLocations(active);
    }
    final current = _provider?.currentMapLocation;
    if (current != null) await _showCurrentLocation(current, focus: false);
  }

  Future<void> _renderDirections(MapDirectionsPlan? plan) async {
    final lineManager = _directionsPolylineManager;
    final pointManager = _directionsPointManager;
    final map = _map;
    if (lineManager == null || pointManager == null || map == null) return;

    await lineManager.deleteAll();
    await pointManager.deleteAll();
    if (plan == null || plan.coordinates.length < 2) return;

    final coordinates = plan.coordinates;
    await lineManager.create(
      PolylineAnnotationOptions(
        geometry: LineString(
          coordinates: coordinates
              .map((point) => Position(point.longitude, point.latitude))
              .toList(growable: false),
        ),
        lineColor: 0xFF2563EB,
        lineWidth: 7,
        lineOpacity: .9,
      ),
    );

    final first = coordinates.first;
    final last = coordinates.last;
    await pointManager.create(
      CircleAnnotationOptions(
        geometry: Point(coordinates: Position(first.longitude, first.latitude)),
        circleColor: 0xFF2563EB,
        circleRadius: 9,
        circleStrokeColor: 0xFFFFFFFF,
        circleStrokeWidth: 3,
      ),
    );
    await pointManager.create(
      CircleAnnotationOptions(
        geometry: Point(coordinates: Position(last.longitude, last.latitude)),
        circleColor: 0xFF16A34A,
        circleRadius: 9,
        circleStrokeColor: 0xFFFFFFFF,
        circleStrokeWidth: 3,
      ),
    );

    final bounds = CoordinateBounds(
      southwest: Point(
        coordinates: Position(
          coordinates.map((point) => point.longitude).reduce(math.min),
          coordinates.map((point) => point.latitude).reduce(math.min),
        ),
      ),
      northeast: Point(
        coordinates: Position(
          coordinates.map((point) => point.longitude).reduce(math.max),
          coordinates.map((point) => point.latitude).reduce(math.max),
        ),
      ),
      infiniteBounds: false,
    );
    final camera = await map.cameraForCoordinateBounds(
      bounds,
      MbxEdgeInsets(top: 100, left: 24, bottom: 380, right: 24),
      null,
      null,
      16,
      null,
    );
    if (!mounted ||
        !identical(map, _map) ||
        !identical(plan, _provider?.directionsPlan)) {
      return;
    }
    await map.flyTo(camera, MapAnimationOptions(duration: 750));
  }

  Future<void> _beginSelectingDirectionsOrigin() async {
    await _clearCheckpointSelection();
    await _clearDangerousRouteSelection();
    if (!mounted) return;
    setState(() => _isSelectingDirectionsOrigin = true);
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(content: Text('Tap the map to select an origin.')),
    );
  }

  Future<void> _openDirectionsOriginPicker(MapProvider provider) async {
    provider.clearDirectionsOriginSearch();
    final pickOnMap = await Navigator.of(context).push<bool>(
      MaterialPageRoute(
        builder: (_) => _DirectionsOriginPicker(provider: provider),
      ),
    );
    if (!mounted || pickOnMap != true) return;
    await _beginSelectingDirectionsOrigin();
  }

  Future<void> _openDangerousRoute(DangerousRouteModel selected) async {
    final provider = _provider;
    if (provider == null || !mounted) return;
    final overlapping = provider.dangerousRoutes
        .where((route) => selected.overlaps(route))
        .toList(growable: false);
    if (overlapping.length <= 1) {
      provider.selectDangerousRoute(selected);
      return;
    }
    final route = await showModalBottomSheet<DangerousRouteModel>(
      context: context,
      useSafeArea: true,
      showDragHandle: true,
      builder: (context) => Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 4, 20, 12),
            child: Text(
              '${overlapping.length} dangerous routes overlap here',
              style: Theme.of(
                context,
              ).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800),
            ),
          ),
          Flexible(
            child: ListView.separated(
              shrinkWrap: true,
              itemCount: overlapping.length,
              separatorBuilder: (_, _) => const Divider(height: 1),
              itemBuilder: (context, index) {
                final item = overlapping[index];
                return ListTile(
                  leading: Icon(
                    Icons.route_outlined,
                    color: Color(_riskColor(item.riskLevel)),
                  ),
                  title: Text(item.name),
                  subtitle: Text(
                    '${item.riskLevel} risk · ${item.status}'
                    '${item.description?.isNotEmpty == true ? '\n${item.description}' : ''}',
                    maxLines: 3,
                    overflow: TextOverflow.ellipsis,
                  ),
                  isThreeLine: item.description?.isNotEmpty == true,
                  onTap: () => Navigator.pop(context, item),
                );
              },
            ),
          ),
        ],
      ),
    );
    if (route != null && mounted) provider.selectDangerousRoute(route);
  }

  Future<void> _showCurrentLocation(
    DeviceLocation location, {
    bool focus = true,
    bool followAnimation = false,
  }) async {
    final map = _map;
    final manager = _currentLocationMarkerManager;
    if (map == null || manager == null) return;
    await manager.deleteAll();
    await manager.create(
      CircleAnnotationOptions(
        geometry: Point(
          coordinates: Position(location.longitude, location.latitude),
        ),
        circleColor: 0xFF1A73E8,
        circleRadius: 10,
        circleStrokeColor: 0xFFFFFFFF,
        circleStrokeWidth: 4,
      ),
    );
    if (!focus) return;
    final camera = CameraOptions(
      center: Point(
        coordinates: Position(location.longitude, location.latitude),
      ),
      zoom: 16,
      padding: MbxEdgeInsets(top: 130, left: 24, bottom: 170, right: 24),
    );
    if (followAnimation) {
      await map.easeTo(camera, MapAnimationOptions(duration: 350));
      return;
    }
    await map.flyTo(camera, MapAnimationOptions(duration: 750));
  }

  Future<void> _locateCurrentUser(MapProvider provider) async {
    final location = await provider.startCurrentLocationTracking(
      requestPermissionIfDenied: true,
      preferLastKnownPosition: true,
    );
    if (!mounted) return;
    if (location == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.locationError ?? 'Unable to determine your location.',
          ),
        ),
      );
      return;
    }
    await _showCurrentLocation(location);
  }

  void _stopFollowingCurrentLocation(MapContentGestureContext gesture) {
    if (gesture.gestureState != GestureState.started) return;
    _provider?.setFollowingCurrentLocation(false);
  }

  Future<void> _startCheckpointLocationSelection(MapProvider provider) async {
    if (!await _ensureCredibilityAccess(
      'CHECKPOINT_CREATE',
      action: 'create, update, or delete checkpoints',
      showConditions: false,
    )) {
      return;
    }
    final current = await provider.locateCurrentPosition();
    if (!mounted) return;
    if (current == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.locationError ??
                'Current location is required to add a checkpoint.',
          ),
        ),
      );
      return;
    }
    provider.setFollowingCurrentLocation(false);
    setState(() => _isSelectingCheckpointLocation = true);
    await Future.wait([
      _showCurrentLocation(current),
      _renderCheckpointSelectionRadius(current),
    ]);
  }

  Future<void> _renderCheckpointSelectionRadius(DeviceLocation origin) async {
    final manager = _checkpointRadiusManager;
    if (manager == null) return;
    await manager.deleteAll();
    await manager.create(
      PolygonAnnotationOptions(
        geometry: Polygon(
          coordinates: [
            _circleCoordinates(origin.latitude, origin.longitude, 200),
          ],
        ),
        fillColor: 0xFF2563EB,
        fillOpacity: .14,
        fillOutlineColor: 0xFF2563EB,
      ),
    );
  }

  static List<Position> _circleCoordinates(
    double latitude,
    double longitude,
    double radiusMeters,
  ) {
    const earthRadiusMeters = 6371000.0;
    const pointCount = 72;
    final angularDistance = radiusMeters / earthRadiusMeters;
    final latitudeRadians = latitude * math.pi / 180;
    final longitudeRadians = longitude * math.pi / 180;
    return [
      for (var index = 0; index <= pointCount; index++)
        (() {
          final bearing = 2 * math.pi * index / pointCount;
          final targetLatitude = math.asin(
            math.sin(latitudeRadians) * math.cos(angularDistance) +
                math.cos(latitudeRadians) *
                    math.sin(angularDistance) *
                    math.cos(bearing),
          );
          final targetLongitude =
              longitudeRadians +
              math.atan2(
                math.sin(bearing) *
                    math.sin(angularDistance) *
                    math.cos(latitudeRadians),
                math.cos(angularDistance) -
                    math.sin(latitudeRadians) * math.sin(targetLatitude),
              );
          return Position(
            targetLongitude * 180 / math.pi,
            targetLatitude * 180 / math.pi,
          );
        })(),
    ];
  }

  Future<void> _selectCheckpointLocation(
    MapProvider provider,
    double latitude,
    double longitude,
  ) async {
    if (!_isSelectingCheckpointLocation || _isOpeningCheckpointSheet) return;
    final distance = provider.distanceFromCurrent(latitude, longitude);
    if (distance == null || distance > 200) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Choose a checkpoint location inside the 200 m area.'),
        ),
      );
      return;
    }

    _isOpeningCheckpointSheet = true;
    setState(() => _isSelectingCheckpointLocation = false);
    await _showCheckpointDraftMarker(latitude, longitude);
    if (!mounted) return;
    await _showCreateCheckpointSheet(
      provider,
      latitude: latitude,
      longitude: longitude,
      distanceMeters: distance,
    );
    _isOpeningCheckpointSheet = false;
    await _clearCheckpointSelection();
  }

  Future<void> _showCheckpointDraftMarker(
    double latitude,
    double longitude,
  ) async {
    final manager = _checkpointDraftMarkerManager;
    if (manager == null) return;
    await manager.deleteAll();
    await manager.create(
      CircleAnnotationOptions(
        geometry: Point(coordinates: Position(longitude, latitude)),
        circleColor: 0xFF2563EB,
        circleRadius: 16,
        circleStrokeColor: 0xFFFFFFFF,
        circleStrokeWidth: 5,
      ),
    );
  }

  Future<void> _clearCheckpointSelection() async {
    if (mounted && _isSelectingCheckpointLocation) {
      setState(() => _isSelectingCheckpointLocation = false);
    }
    await Future.wait([
      if (_checkpointRadiusManager case final manager?) manager.deleteAll(),
      if (_checkpointDraftMarkerManager case final manager?)
        manager.deleteAll(),
    ]);
  }

  Future<void> _startDangerousRouteSelection() async {
    if (!await _ensureCredibilityAccess(
      'DANGEROUS_ROUTE_CREATE',
      action: 'create, update, or delete dangerous routes',
      showConditions: false,
    )) {
      return;
    }
    _provider?.clearSelection();
    _dangerousRouteDraftPoints.clear();
    setState(() => _isSelectingDangerousRoute = true);
  }

  Future<void> _selectDangerousRoutePoint(
    MapProvider provider,
    Position position,
  ) async {
    if (!_isSelectingDangerousRoute) return;
    _dangerousRouteDraftPoints.add(position);
    if (_dangerousRouteDraftPoints.length == 1) {
      if (mounted) setState(() {});
      return;
    }
    final selectedStart = _dangerousRouteDraftPoints.first;
    final selectedEnd = _dangerousRouteDraftPoints.last;
    final roadPath = await provider.resolveDangerousRoutePath(
      startLatitude: selectedStart.lat.toDouble(),
      startLongitude: selectedStart.lng.toDouble(),
      endLatitude: selectedEnd.lat.toDouble(),
      endLongitude: selectedEnd.lng.toDouble(),
    );
    if (roadPath == null) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(provider.viewError ?? 'No road route found.')),
        );
      }
      await _clearDangerousRouteSelection();
      return;
    }
    _dangerousRouteDraftPoints
      ..clear()
      ..addAll(
        roadPath.map((point) => Position(point.longitude, point.latitude)),
      );
    await _renderDangerousRouteDraft();
    if (!mounted) return;
    setState(() => _isSelectingDangerousRoute = false);
    final draft = await showModalBottomSheet<DangerousRouteDraft>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => const CreateDangerousRouteSheet(),
    );
    if (draft != null && mounted) {
      if (!await _ensureCredibilityAccess(
        'DANGEROUS_ROUTE_CREATE',
        action: 'create dangerous routes',
      )) {
        await _clearDangerousRouteSelection();
        return;
      }
      final start = _dangerousRouteDraftPoints[0];
      final end = _dangerousRouteDraftPoints.last;
      final created = await provider.createDangerousRoute(
        name: draft.name,
        description: draft.description,
        riskLevel: draft.riskLevel,
        expiresAt: draft.expiresAt,
        visibility: draft.visibility,
        startLatitude: start.lat.toDouble(),
        startLongitude: start.lng.toDouble(),
        endLatitude: end.lat.toDouble(),
        endLongitude: end.lng.toDouble(),
        pathCoordinates: roadPath,
      );
      if (created && mounted) {
        await context.read<CredibilityProvider?>()?.fetchAccessStatus();
      }
      if (mounted) {
        final requiresReview =
            context
                .read<CredibilityProvider?>()
                ?.accessFor('DANGEROUS_ROUTE_CREATE')
                ?.requiresReview ==
            true;
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              created
                  ? draft.visibility == 'private' && !requiresReview
                        ? 'Private dangerous route saved. Only you can see it.'
                        : 'Dangerous route submitted and waiting for moderator approval.'
                  : provider.viewError ?? 'Unable to create dangerous route.',
            ),
          ),
        );
      }
    }
    await _clearDangerousRouteSelection();
  }

  Future<void> _clearDangerousRouteSelection() async {
    if (mounted && _isSelectingDangerousRoute) {
      setState(() => _isSelectingDangerousRoute = false);
    }
    _dangerousRouteDraftPoints.clear();
    await _dangerousRouteDraftManager?.deleteAll();
  }

  Future<void> _showCreateMapItemMenu(MapProvider provider) async {
    final choice = await showModalBottomSheet<String>(
      context: context,
      useSafeArea: true,
      builder: (context) => SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            ListTile(
              leading: const Icon(Icons.add_location_alt_outlined),
              title: const Text('Create checkpoint'),
              subtitle: const Text(
                'Choose a point within 200 m and take a photo.',
              ),
              onTap: () => Navigator.pop(context, 'checkpoint'),
            ),
            ListTile(
              leading: const Icon(Icons.route_outlined),
              title: const Text('Create dangerous route'),
              subtitle: const Text(
                'Tap two points and take a photo; no 200 m restriction.',
              ),
              onTap: () => Navigator.pop(context, 'route'),
            ),
          ],
        ),
      ),
    );
    if (!mounted) return;
    if (choice == 'checkpoint') {
      await _startCheckpointLocationSelection(provider);
    } else if (choice == 'route') {
      await _startDangerousRouteSelection();
    }
  }

  Future<void> _showEditDangerousRouteSheet(
    MapProvider provider,
    DangerousRouteModel route,
  ) async {
    if (!await _ensureCredibilityAccess(
      'DANGEROUS_ROUTE_UPDATE',
      action: 'update dangerous routes',
    )) {
      return;
    }
    if (!mounted) return;
    final draft = await showModalBottomSheet<DangerousRouteDraft>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => CreateDangerousRouteSheet(
        initialName: route.name,
        initialDescription: route.description ?? '',
        initialRiskLevel: route.riskLevel,
        initialVisibility: route.visibility,
        initialExpiresAt: route.expiresAt,
        isUpdate: true,
      ),
    );
    if (draft == null || !mounted) return;
    final success = await provider.requestDangerousRouteUpdate(
      route: route,
      name: draft.name,
      description: draft.description,
      riskLevel: draft.riskLevel,
      startLatitude: route.startLatitude,
      startLongitude: route.startLongitude,
      endLatitude: route.endLatitude,
      endLongitude: route.endLongitude,
      visibility: draft.visibility,
      expiresAt: draft.expiresAt,
    );
    if (success && mounted) {
      await context.read<CredibilityProvider?>()?.fetchAccessStatus();
    }
    if (!mounted) return;
    final directPrivateUpdate =
        draft.visibility == 'private' &&
        context
                .read<CredibilityProvider?>()
                ?.accessFor('DANGEROUS_ROUTE_UPDATE')
                ?.requiresReview !=
            true;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? directPrivateUpdate
                    ? 'Private dangerous route updated.'
                    : 'Dangerous route update submitted for moderator approval.'
              : provider.viewError ?? 'Unable to submit the route update.',
        ),
      ),
    );
  }

  Future<void> _confirmDangerousRouteDeletion(
    MapProvider provider,
    DangerousRouteModel route,
  ) async {
    if (!await _ensureCredibilityAccess(
      'DANGEROUS_ROUTE_DELETE',
      action: 'delete dangerous routes',
    )) {
      return;
    }
    if (!mounted) return;
    final directPrivateDelete =
        route.visibility == 'private' &&
        context
                .read<CredibilityProvider?>()
                ?.accessFor('DANGEROUS_ROUTE_DELETE')
                ?.requiresReview !=
            true;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(
          directPrivateDelete
              ? 'Delete private dangerous route?'
              : 'Request dangerous route deletion?',
        ),
        content: Text(
          directPrivateDelete
              ? 'This private route will be deleted immediately.'
              : 'The route remains visible until a map moderator approves the deletion.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: Text(directPrivateDelete ? 'Delete' : 'Request deletion'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final success = await provider.requestDangerousRouteDelete(route);
    if (success && mounted) {
      await context.read<CredibilityProvider?>()?.fetchAccessStatus();
    }
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? directPrivateDelete
                    ? 'Private dangerous route deleted.'
                    : 'Dangerous route deletion submitted for moderator approval.'
              : provider.viewError ?? 'Unable to submit the route deletion.',
        ),
      ),
    );
  }

  Future<void> _showLocation(
    LocationDetail location, {
    bool focus = true,
  }) async {
    final map = _map;
    final manager = _searchMarkerManager;
    if (map == null || manager == null) return;

    await manager.deleteAll();
    await manager.create(
      CircleAnnotationOptions(
        geometry: Point(
          coordinates: Position(location.longitude, location.latitude),
        ),
        circleColor: 0xFF8A2D1D,
        circleRadius: 9,
        circleStrokeColor: 0xFFFFFFFF,
        circleStrokeWidth: 3,
      ),
    );
    if (!focus) return;
    await map.flyTo(
      CameraOptions(
        center: Point(
          coordinates: Position(location.longitude, location.latitude),
        ),
        zoom: 15,
        padding: MbxEdgeInsets(top: 150, left: 24, bottom: 230, right: 24),
      ),
      MapAnimationOptions(duration: 900),
    );
  }

  Future<void> _showActiveSosLocations(
    List<ActiveSosMapItem> locations, {
    bool focus = false,
  }) async {
    final map = _map;
    final pulseManager = _sosPulseManager;
    final iconManager = _sosIconManager;
    if (map == null || pulseManager == null || iconManager == null) return;

    _stopSosPulse();
    await _clearSosMarkers();
    final markerImage = await _createSosMarkerImage();
    final pulses = <CircleAnnotation>[];
    for (final location in locations) {
      final point = Point(
        coordinates: Position(location.longitude, location.latitude),
      );
      pulses.add(
        await pulseManager.create(
          CircleAnnotationOptions(
            geometry: point,
            circleColor: 0xFFEF4444,
            circleOpacity: .38,
            circleRadius: 28,
            circleStrokeColor: 0xFFDC2626,
            circleStrokeOpacity: .48,
            circleStrokeWidth: 2,
          ),
        ),
      );
      final annotation = await iconManager.create(
        PointAnnotationOptions(
          geometry: point,
          image: markerImage,
          iconAnchor: IconAnchor.BOTTOM,
          iconSize: .68,
        ),
      );
      _sosByAnnotationId[annotation.id] = location;
    }
    _sosPulseAnnotations = pulses;
    _startSosPulse();
    if (!focus || locations.isEmpty) return;
    final first = locations.first;
    final point = Point(coordinates: Position(first.longitude, first.latitude));
    await map.flyTo(
      CameraOptions(
        center: point,
        zoom: 15,
        padding: MbxEdgeInsets(top: 150, left: 24, bottom: 230, right: 24),
      ),
      MapAnimationOptions(duration: 900),
    );
  }

  Future<void> _clearSosMarkers() async {
    await Future.wait([
      if (_sosPulseManager case final manager?) manager.deleteAll(),
      if (_sosIconManager case final manager?) manager.deleteAll(),
    ]);
    _sosPulseAnnotations = const [];
    _sosByAnnotationId.clear();
  }

  void _openSosRequestDetails(ActiveSosMapItem request) {
    final provider = _provider;
    if (!mounted || provider == null) return;
    showModalBottomSheet<void>(
      context: context,
      useSafeArea: true,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (_) => SosRequestDetailsSheet(
        details: provider.getSosMapDetails(request.id),
      ),
    );
  }

  void _startSosPulse() {
    _sosPulseStartedAt = DateTime.now();
    _sosPulseTimer = Timer.periodic(
      const Duration(milliseconds: 80),
      (_) => unawaited(_updateSosPulse()),
    );
  }

  void _stopSosPulse() {
    _sosPulseTimer?.cancel();
    _sosPulseTimer = null;
    _sosPulseStartedAt = null;
  }

  Future<void> _updateSosPulse() async {
    final annotations = _sosPulseAnnotations;
    final manager = _sosPulseManager;
    final startedAt = _sosPulseStartedAt;
    if (!mounted ||
        annotations.isEmpty ||
        manager == null ||
        startedAt == null ||
        _pulseUpdatePending) {
      return;
    }
    _pulseUpdatePending = true;
    final elapsed = DateTime.now().difference(startedAt).inMilliseconds;
    final progress = (elapsed % 1500) / 1500;
    try {
      for (final annotation in annotations) {
        annotation
          ..circleRadius = 28 + (progress * 22)
          ..circleOpacity = .38 * (1 - progress)
          ..circleStrokeOpacity = .48 * (1 - progress);
        await manager.update(annotation);
      }
    } catch (_) {
      if (identical(annotations, _sosPulseAnnotations)) _stopSosPulse();
    } finally {
      _pulseUpdatePending = false;
    }
  }

  Future<Uint8List> _createSosMarkerImage() async {
    final cached = _sosMarkerImage;
    if (cached != null) return cached;

    // SOS uses a labelled marker so it remains recognizable near checkpoint pins.
    const width = 120.0;
    const height = 96.0;
    const markerColor = Color(0xFFB42318);
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder);

    final outerTail = Path()
      ..moveTo(43, 65)
      ..lineTo(width / 2, 94)
      ..lineTo(77, 65)
      ..close();
    canvas.drawShadow(outerTail, const Color(0x66000000), 5, true);
    canvas.drawPath(outerTail, Paint()..color = Colors.white);

    final innerTail = Path()
      ..moveTo(49, 64)
      ..lineTo(width / 2, 86)
      ..lineTo(71, 64)
      ..close();
    canvas.drawPath(innerTail, Paint()..color = markerColor);

    final outerBadge = RRect.fromRectAndRadius(
      const Rect.fromLTWH(7, 7, 106, 66),
      const Radius.circular(20),
    );
    canvas.drawRRect(
      outerBadge.shift(const Offset(0, 4)),
      Paint()
        ..color = const Color(0x55000000)
        ..maskFilter = const ui.MaskFilter.blur(ui.BlurStyle.normal, 5),
    );
    canvas.drawRRect(outerBadge, Paint()..color = Colors.white);
    canvas.drawRRect(
      RRect.fromRectAndRadius(
        const Rect.fromLTWH(12, 12, 96, 56),
        const Radius.circular(16),
      ),
      Paint()..color = markerColor,
    );

    final textPainter = TextPainter(
      text: const TextSpan(
        text: 'SOS',
        style: TextStyle(
          color: Colors.white,
          fontSize: 29,
          fontWeight: FontWeight.w900,
          letterSpacing: 2.2,
        ),
      ),
      textDirection: TextDirection.ltr,
      maxLines: 1,
    )..layout();
    textPainter.paint(
      canvas,
      Offset((width - textPainter.width) / 2, 40 - (textPainter.height / 2)),
    );
    final picture = recorder.endRecording();
    final image = await picture.toImage(width.toInt(), height.toInt());
    final bytes = await image.toByteData(format: ui.ImageByteFormat.png);
    image.dispose();
    picture.dispose();
    if (bytes == null) {
      throw StateError('Unable to display the SOS location marker.');
    }
    return _sosMarkerImage = bytes.buffer.asUint8List();
  }

  Future<void> _renderCheckpoints(List<CheckpointModel> checkpoints) async {
    final manager = _checkpointMarkerManager;
    if (manager == null) return;
    await manager.deleteAll();
    _checkpointByAnnotationId.clear();
    for (final checkpoint in checkpoints) {
      if (!checkpoint.hasValidCoordinates) continue;
      final markerImage = await _createCheckpointMarkerImage(checkpoint);
      final annotation = await manager.create(
        PointAnnotationOptions(
          geometry: Point(
            coordinates: Position(checkpoint.longitude, checkpoint.latitude),
          ),
          image: markerImage,
          iconAnchor: IconAnchor.BOTTOM,
          iconSize: 1,
        ),
      );
      _checkpointByAnnotationId[annotation.id] = checkpoint;
    }
  }

  Future<void> _renderCheckpointsSafely(
    List<CheckpointModel> checkpoints,
  ) async {
    final previousRender = _checkpointRenderQueue;
    final renderCompleted = Completer<void>();
    _checkpointRenderQueue = renderCompleted.future;
    await previousRender;
    try {
      await _renderCheckpoints(checkpoints);
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Unable to display checkpoint markers.')),
      );
    } finally {
      renderCompleted.complete();
    }
  }

  Future<void> _renderDangerousRoutes(List<DangerousRouteModel> routes) async {
    final manager = _dangerousRouteManager;
    final endpointManager = _dangerousRouteEndpointManager;
    if (manager == null || endpointManager == null) return;
    await manager.deleteAll();
    await endpointManager.deleteAll();
    _dangerousRouteByAnnotationId.clear();
    for (final route in routes) {
      if (!route.hasValidCoordinates) continue;
      final annotation = await manager.create(
        PolylineAnnotationOptions(
          geometry: LineString(
            coordinates: route.displayPath
                .map((point) => Position(point.longitude, point.latitude))
                .toList(growable: false),
          ),
          lineColor: route.status == 'approved'
              ? _riskColor(route.riskLevel)
              : 0xFF667085,
          lineWidth: 7,
          lineOpacity: route.status == 'approved' ? .85 : .55,
          lineBorderColor: 0xFFFFFFFF,
          lineBorderWidth: 2,
        ),
      );
      _dangerousRouteByAnnotationId[annotation.id] = route;
      final endpointColor = route.status == 'approved'
          ? _riskColor(route.riskLevel)
          : 0xFF667085;
      for (final point in [route.displayPath.first, route.displayPath.last]) {
        await endpointManager.create(
          CircleAnnotationOptions(
            geometry: Point(
              coordinates: Position(point.longitude, point.latitude),
            ),
            circleColor: endpointColor,
            circleRadius: 8,
            circleStrokeColor: 0xFFFFFFFF,
            circleStrokeWidth: 3,
            circleOpacity: route.status == 'approved' ? 1 : .72,
          ),
        );
      }
    }
  }

  Future<void> _renderDangerZones(List<DangerZoneModel> zones) async {
    final manager = _dangerZoneManager;
    if (manager == null) return;
    await manager.deleteAll();
    _dangerZoneByAnnotationId.clear();
    for (final zone in zones) {
      if (!zone.hasValidBoundary) continue;
      final color = _riskColor(zone.riskLevel);
      final annotation = await manager.create(
        PolygonAnnotationOptions(
          geometry: Polygon(
            coordinates: [
              zone.boundary
                  .map((point) => Position(point.longitude, point.latitude))
                  .toList(growable: false),
            ],
          ),
          fillColor: color,
          fillOpacity: .24,
          fillOutlineColor: color,
        ),
      );
      _dangerZoneByAnnotationId[annotation.id] = zone;
    }
  }

  Future<void> _renderDangerousRouteDraft() async {
    final manager = _dangerousRouteDraftManager;
    if (manager == null) return;
    await manager.deleteAll();
    if (_dangerousRouteDraftPoints.length < 2) return;
    await manager.create(
      PolylineAnnotationOptions(
        geometry: LineString(coordinates: List.of(_dangerousRouteDraftPoints)),
        lineColor: 0xFFDC2626,
        lineWidth: 7,
        lineOpacity: .9,
        lineBorderColor: 0xFFFFFFFF,
        lineBorderWidth: 2,
      ),
    );
  }

  Future<Uint8List> _createCheckpointMarkerImage(
    CheckpointModel checkpoint,
  ) async {
    final markerColor = _checkpointColor(checkpoint);
    final cached = _checkpointMarkerImages[markerColor];
    if (cached != null) return cached;

    const width = 48.0;
    const height = 56.0;
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder);
    final pin = Path()
      ..moveTo(24, 2)
      ..cubicTo(12, 2, 4, 11, 4, 23)
      ..cubicTo(4, 36, 17, 49, 22.6, 54)
      ..cubicTo(23.4, 54.8, 24.6, 54.8, 25.4, 54)
      ..cubicTo(31, 49, 44, 36, 44, 23)
      ..cubicTo(44, 11, 36, 2, 24, 2)
      ..close();
    canvas.drawShadow(pin, const Color(0x66000000), 4, true);
    canvas.drawPath(
      pin,
      Paint()
        ..color = Color(markerColor)
        ..style = PaintingStyle.fill,
    );
    canvas.drawPath(
      pin,
      Paint()
        ..color = Colors.white
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2,
    );
    canvas.drawCircle(const Offset(24, 22), 5, Paint()..color = Colors.white);

    final picture = recorder.endRecording();
    final image = await picture.toImage(width.toInt(), height.toInt());
    final bytes = await image.toByteData(format: ui.ImageByteFormat.png);
    image.dispose();
    picture.dispose();
    if (bytes == null) {
      throw StateError('Unable to create the checkpoint marker icon.');
    }
    final marker = bytes.buffer.asUint8List();
    _checkpointMarkerImages[markerColor] = marker;
    return marker;
  }

  static int _checkpointColor(CheckpointModel checkpoint) =>
      switch (checkpoint.status) {
        'pending' => 0xFF667085,
        'rejected' || 'archived' => 0xFF98A2B3,
        _ => _riskColor(checkpoint.riskLevel),
      };

  static int _riskColor(String riskLevel) => switch (riskLevel) {
    'critical' => 0xFF912018,
    'high' => 0xFFD92D20,
    'medium' => 0xFFDC6803,
    'low' => 0xFF157F4B,
    _ => 0xFF475467,
  };

  Future<void> _openCheckpoint(CheckpointModel checkpoint) async {
    _provider?.selectCheckpoint(checkpoint);
    await _map?.flyTo(
      CameraOptions(
        center: Point(
          coordinates: Position(checkpoint.longitude, checkpoint.latitude),
        ),
        zoom: 15,
        padding: MbxEdgeInsets(top: 100, left: 24, bottom: 380, right: 24),
      ),
      MapAnimationOptions(duration: 750),
    );
  }

  Future<void> _clearSearch() async {
    _searchDebounce?.cancel();
    _searchController.clear();
    _provider?.clearSelection();
    await _searchMarkerManager?.deleteAll();
    if (_allActiveSosLocations case final active when active.isNotEmpty) {
      await _showActiveSosLocations(active, focus: true);
      return;
    }
    await _map?.flyTo(
      CameraOptions(center: _vietnamCenter, zoom: 4.6),
      MapAnimationOptions(duration: 700),
    );
  }

  void _search([String? value]) {
    _searchDebounce?.cancel();
    FocusScope.of(context).unfocus();
    unawaited(_provider?.search(value ?? _searchController.text));
  }

  void _onSearchChanged(String value) {
    setState(() {});
    _searchDebounce?.cancel();
    final query = value.trim();
    if (query.isEmpty) {
      _provider?.clearSelection();
      return;
    }
    if (query.length < 2) return;
    _searchDebounce = Timer(const Duration(milliseconds: 450), () {
      if (mounted && _searchController.text.trim() == query) {
        unawaited(_provider?.search(query));
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      resizeToAvoidBottomInset: true,
      appBar: AppBar(
        flexibleSpace: const AppHeaderBackground(),
        title: const Text('Map'),
        leading: BackButton(
          onPressed: () {
            final tabs = MainTabScope.maybeOf(context);
            if (tabs != null) {
              tabs.select(0);
            } else {
              Navigator.maybePop(context);
            }
          },
        ),
        actions: const [NotificationBell(), SizedBox(width: 6)],
      ),
      body: Consumer2<MapProvider, SafetyCircleProvider>(
        builder: (context, provider, circles, _) {
          return LayoutBuilder(
            builder: (context, constraints) {
              final size = ui.Size(constraints.maxWidth, constraints.maxHeight);
              if (size != _mapSize) {
                _mapSize = size;
                WidgetsBinding.instance.addPostFrameCallback((_) {
                  if (mounted) _queueLocationProjection();
                });
              }
              final circleLocations = provider.circleLocationsEnabled
                  ? <String, CircleLiveLocation>{
                      for (final location in provider.circleLocations)
                        location.key: location,
                    }.values.toList()
                  : const <CircleLiveLocation>[];
              return Stack(
                children: [
                  Positioned.fill(child: _buildMap(provider)),
                  for (final location in circleLocations)
                    if (_projectedCircleLocations[location.key]
                        case final projected?)
                      Positioned(
                        key: ValueKey(location.key),
                        left: projected.position.dx - 22,
                        top: projected.position.dy - 22,
                        child: _CircleMemberAvatar(
                          name: location.name,
                          avatarUrl:
                              location.avatarUrl ??
                              _avatarUrlFor(location, circles),
                          fresh: isLiveLocation(
                            location,
                            realtimeConnected: provider.circleRealtimeConnected,
                          ),
                          edge: projected.isEdge,
                          onTap: () =>
                              unawaited(_openCircleLocationSheet(location)),
                        ),
                      ),
                  if (!provider.directionsOpen)
                    Positioned(
                      top: 12,
                      left: 12,
                      right: 12,
                      child: _buildSearch(provider),
                    )
                  else
                    Positioned(
                      top: 12,
                      left: 12,
                      right: 12,
                      child: _DirectionsEndpointsCard(
                        origin: provider.directionsOriginLabel,
                        destination: provider.directionsDestinationLabel,
                        onOriginTap: () =>
                            unawaited(_openDirectionsOriginPicker(provider)),
                        onClose: () {
                          if (_isSelectingDirectionsOrigin) {
                            setState(
                              () => _isSelectingDirectionsOrigin = false,
                            );
                          }
                          provider.cancelDirections();
                        },
                      ),
                    ),
                  if (provider.selectedCheckpoint == null &&
                      provider.selectedDangerousRoute == null &&
                      !provider.directionsOpen &&
                      !_isSelectingCheckpointLocation &&
                      !_isSelectingDangerousRoute)
                    Positioned(
                      top: 82,
                      right: 12,
                      child: Column(
                        children: [
                          FloatingActionButton.small(
                            key: const ValueKey('map-create-item-button'),
                            heroTag: 'map-create-item',
                            tooltip: 'Create map item',
                            backgroundColor: AppPalette.primary,
                            foregroundColor: AppPalette.primaryDark,
                            onPressed:
                                provider.viewStatus == MapViewStatus.ready &&
                                    !provider.isCreatingCheckpoint &&
                                    !provider.isLocating
                                ? () => unawaited(
                                    _showCreateMapItemMenu(provider),
                                  )
                                : null,
                            child: provider.isCreatingCheckpoint
                                ? const SizedBox.square(
                                    dimension: 18,
                                    child: CircularProgressIndicator(
                                      strokeWidth: 2,
                                    ),
                                  )
                                : const Icon(Icons.add_outlined),
                          ),
                          const SizedBox(height: 12),
                          FloatingActionButton.small(
                            key: const ValueKey('map-current-location-button'),
                            heroTag: 'map-current-location',
                            tooltip: 'Show my current location',
                            onPressed: provider.isLocating
                                ? null
                                : () => _locateCurrentUser(provider),
                            child: provider.isLocating
                                ? const SizedBox.square(
                                    dimension: 18,
                                    child: CircularProgressIndicator(
                                      strokeWidth: 2,
                                    ),
                                  )
                                : const Icon(Icons.my_location),
                          ),
                        ],
                      ),
                    ),
                  if (provider.circleLocationsError != null)
                    Positioned(
                      top: 190,
                      left: 12,
                      right: 12,
                      child: _MessageCard(
                        message: provider.circleLocationsError!,
                        isError: true,
                      ),
                    ),
                  if (provider.checkpointError case final error?)
                    Positioned(
                      top: provider.circleLocationsError == null ? 190 : 256,
                      left: 12,
                      right: 12,
                      child: _MessageCard(message: error, isError: true),
                    ),
                  if (provider.suggestions.isNotEmpty)
                    Positioned(
                      top: 76,
                      left: 12,
                      right: 12,
                      child: _SearchResults(
                        suggestions: provider.suggestions,
                        onSelected: provider.selectLocation,
                      ),
                    ),
                  if (provider.searchError case final error?)
                    Positioned(
                      top: 76,
                      left: 12,
                      right: 68,
                      child: _MessageCard(message: error, isError: true),
                    )
                  else if (provider.searchStatus == MapSearchStatus.success &&
                      provider.suggestions.isEmpty &&
                      provider.selectedLocation == null)
                    const Positioned(
                      top: 76,
                      left: 12,
                      right: 68,
                      child: _MessageCard(message: 'No matching places found.'),
                    ),
                  if (provider.directionsOpen)
                    Positioned.fill(
                      child: Align(
                        alignment: Alignment.bottomCenter,
                        child: _DirectionsDraggableSheet(
                          provider: provider,
                          onClose: () {
                            if (_isSelectingDirectionsOrigin) {
                              setState(
                                () => _isSelectingDirectionsOrigin = false,
                              );
                            }
                            provider.cancelDirections();
                          },
                        ),
                      ),
                    ),
                  if (!provider.directionsOpen)
                    if (provider.selectedLocation case final location?)
                      Positioned(
                        left: 12,
                        right: 12,
                        bottom: 12,
                        child: _LocationPopup(
                          location: location,
                          onClose: _clearSearch,
                          onDirections: () =>
                              provider.startDirectionsTo(location),
                        ),
                      ),
                  if (provider.selectedCheckpoint case final checkpoint?)
                    Positioned(
                      left: 0,
                      right: 0,
                      bottom: 0,
                      child: _CheckpointDetailsSheet(
                        checkpoint: checkpoint,
                        onClose: provider.closeCheckpointDetails,
                        onRecenter: () => _openCheckpoint(checkpoint),
                        onEdit: provider.isChangingCheckpoint
                            ? null
                            : () => unawaited(
                                _showEditCheckpointSheet(provider, checkpoint),
                              ),
                        onDelete: provider.isChangingCheckpoint
                            ? null
                            : () => unawaited(
                                _confirmCheckpointDeletion(
                                  provider,
                                  checkpoint,
                                ),
                              ),
                      ),
                    )
                  else if (provider.selectedDangerousRoute case final route?)
                    Positioned(
                      left: 0,
                      right: 0,
                      bottom: 0,
                      child: _DangerousRouteDetailsSheet(
                        route: route,
                        onClose: provider.closeDangerousRouteDetails,
                        onEdit:
                            provider.isChangingDangerousRoute ||
                                !route.isOwnedByCurrentUser ||
                                route.status != 'approved' ||
                                route.pendingChangeStatus == 'pending'
                            ? null
                            : () => unawaited(
                                _showEditDangerousRouteSheet(provider, route),
                              ),
                        onDelete:
                            provider.isChangingDangerousRoute ||
                                !route.isOwnedByCurrentUser ||
                                route.status != 'approved' ||
                                route.pendingChangeStatus == 'pending'
                            ? null
                            : () => unawaited(
                                _confirmDangerousRouteDeletion(provider, route),
                              ),
                      ),
                    )
                  else if (provider.selectedDangerZone case final zone?)
                    Positioned(
                      left: 0,
                      right: 0,
                      bottom: 0,
                      child: _DangerZoneDetailsSheet(
                        zone: zone,
                        onClose: provider.closeDangerZoneDetails,
                      ),
                    )
                  else if (_isSelectingCheckpointLocation)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: Card(
                        elevation: 7,
                        child: Padding(
                          padding: const EdgeInsets.all(14),
                          child: Row(
                            children: [
                              const Icon(Icons.touch_app_outlined),
                              const SizedBox(width: 12),
                              const Expanded(
                                child: Text(
                                  'Tap a position inside the blue 200 m area to place the checkpoint.',
                                  style: TextStyle(fontWeight: FontWeight.w600),
                                ),
                              ),
                              TextButton(
                                onPressed: () =>
                                    unawaited(_clearCheckpointSelection()),
                                child: const Text('Cancel'),
                              ),
                            ],
                          ),
                        ),
                      ),
                    )
                  else if (_isSelectingDangerousRoute)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: Card(
                        elevation: 7,
                        child: Padding(
                          padding: const EdgeInsets.all(14),
                          child: Row(
                            children: [
                              const Icon(Icons.route_outlined),
                              const SizedBox(width: 12),
                              Expanded(
                                child: Text(
                                  _dangerousRouteDraftPoints.isEmpty
                                      ? 'Tap the first point of the dangerous route.'
                                      : 'Tap the second point to connect the route.',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w600,
                                  ),
                                ),
                              ),
                              TextButton(
                                onPressed: () =>
                                    unawaited(_clearDangerousRouteSelection()),
                                child: const Text('Cancel'),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ),
                ],
              );
            },
          );
        },
      ),
      bottomNavigationBar: const MainBottomNavigation(selectedIndex: 2),
    );
  }

  Widget _buildMap(MapProvider provider) {
    if (provider.viewStatus == MapViewStatus.loading ||
        provider.viewStatus == MapViewStatus.idle) {
      return const Center(child: CircularProgressIndicator());
    }
    if (provider.viewStatus == MapViewStatus.error) {
      return _MapError(
        message: provider.viewError ?? 'Unable to load the map.',
        onRetry: provider.initialize,
      );
    }

    final configuration = provider.configuration!;
    if (_configuredToken != configuration.apiKey) {
      MapboxOptions.setAccessToken(configuration.apiKey);
      _configuredToken = configuration.apiKey;
    }
    return MapWidget(
      key: const ValueKey('view-map'),
      styleUri: configuration.styleUrl,
      viewport: _initialViewport,
      onMapCreated: _onMapCreated,
      onStyleLoadedListener: (_) => unawaited(_addVietnamMaritimeLayers()),
      onTapListener: (gesture) {
        if (gesture.gestureState != GestureState.ended) return;
        final coordinate = gesture.point.coordinates;
        if (_isSelectingDirectionsOrigin) {
          setState(() => _isSelectingDirectionsOrigin = false);
          provider.setDirectionsOrigin(
            coordinate.lat.toDouble(),
            coordinate.lng.toDouble(),
            label: 'Selected on map',
          );
          return;
        }
        if (_isSelectingDangerousRoute) {
          unawaited(_selectDangerousRoutePoint(provider, coordinate));
          return;
        }
        if (!_isSelectingCheckpointLocation) return;
        unawaited(
          _selectCheckpointLocation(
            provider,
            coordinate.lat.toDouble(),
            coordinate.lng.toDouble(),
          ),
        );
      },
      onCameraChangeListener: _onCameraChanged,
      onMapIdleListener: (_) => _queueLocationProjection(),
      onScrollListener: _stopFollowingCurrentLocation,
      onZoomListener: _stopFollowingCurrentLocation,
    );
  }

  Widget _buildSearch(MapProvider provider) {
    return Container(
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: AppPalette.border),
        boxShadow: const [
          BoxShadow(
            color: Color(0x2407502E),
            blurRadius: 18,
            offset: Offset(0, 7),
          ),
        ],
      ),
      child: TextField(
        key: const ValueKey('map-search-field'),
        controller: _searchController,
        enabled: provider.viewStatus == MapViewStatus.ready,
        textInputAction: TextInputAction.search,
        onSubmitted: _search,
        decoration: InputDecoration(
          hintText: 'Search location or checkpoint',
          prefixIcon: const Icon(Icons.search_rounded),
          suffixIcon: provider.isSearching
              ? const Padding(
                  padding: EdgeInsets.all(14),
                  child: SizedBox.square(
                    dimension: 20,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  ),
                )
              : Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    if (_searchController.text.isNotEmpty)
                      IconButton(
                        tooltip: 'Clear',
                        onPressed: _clearSearch,
                        icon: const Icon(Icons.close_rounded),
                      ),
                    IconButton(
                      tooltip: 'Search',
                      onPressed: _search,
                      icon: const Icon(Icons.search_rounded),
                    ),
                  ],
                ),
          filled: false,
          border: InputBorder.none,
          enabledBorder: InputBorder.none,
          focusedBorder: InputBorder.none,
          contentPadding: const EdgeInsets.symmetric(vertical: 15),
        ),
        onChanged: _onSearchChanged,
      ),
    );
  }

  Future<void> _showCreateCheckpointSheet(
    MapProvider provider, {
    required double latitude,
    required double longitude,
    required double distanceMeters,
  }) async {
    if (!await _ensureCredibilityAccess(
      'CHECKPOINT_CREATE',
      action: 'create checkpoints',
    )) {
      return;
    }
    if (!mounted) return;
    final draft = await showModalBottomSheet<CreateCheckpointDraft>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => CreateCheckpointSheet(distanceMeters: distanceMeters),
    );
    if (draft == null || !mounted) return;
    await _clearCheckpointSelection();
    if (!mounted) return;
    final created = await provider.createCheckpoint(
      name: draft.name,
      description: draft.description,
      riskLevel: draft.riskLevel,
      visibility: draft.visibility,
      expiresAt: draft.expiresAt,
      latitude: latitude,
      longitude: longitude,
    );
    if (created && mounted) {
      await context.read<CredibilityProvider?>()?.fetchAccessStatus();
    }
    if (!mounted) return;
    final requiresReview =
        context
            .read<CredibilityProvider?>()
            ?.accessFor('CHECKPOINT_CREATE')
            ?.requiresReview ==
        true;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          created
              ? draft.visibility == 'private' && !requiresReview
                    ? 'Private checkpoint saved. Only you can see it.'
                    : 'Checkpoint submitted and waiting for moderator approval.'
              : provider.viewError ?? 'Unable to create checkpoint.',
        ),
      ),
    );
  }

  Future<void> _showEditCheckpointSheet(
    MapProvider provider,
    CheckpointModel checkpoint,
  ) async {
    if (!await _ensureCredibilityAccess(
      'CHECKPOINT_UPDATE',
      action: 'update checkpoints',
    )) {
      return;
    }
    if (!mounted) return;
    final draft = await showModalBottomSheet<UpdateCheckpointDraft>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => UpdateCheckpointSheet(
        initialName: checkpoint.name,
        initialDescription: checkpoint.description ?? '',
        initialVisibility: checkpoint.visibility,
        initialExpiresAt: checkpoint.expiresAt,
      ),
    );
    if (draft == null || !mounted) return;
    final success = await provider.requestCheckpointUpdate(
      checkpoint: checkpoint,
      name: draft.name,
      description: draft.description,
      visibility: draft.visibility,
      expiresAt: draft.expiresAt,
    );
    if (success && mounted) {
      await context.read<CredibilityProvider?>()?.fetchAccessStatus();
    }
    if (!mounted) return;
    final directPrivateUpdate =
        draft.visibility == 'private' &&
        context
                .read<CredibilityProvider?>()
                ?.accessFor('CHECKPOINT_UPDATE')
                ?.requiresReview !=
            true;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? directPrivateUpdate
                    ? 'Private checkpoint updated.'
                    : 'Update request submitted for moderator approval.'
              : provider.viewError ?? 'Unable to submit the update request.',
        ),
      ),
    );
  }

  Future<void> _confirmCheckpointDeletion(
    MapProvider provider,
    CheckpointModel checkpoint,
  ) async {
    if (!await _ensureCredibilityAccess(
      'CHECKPOINT_DELETE',
      action: 'delete checkpoints',
    )) {
      return;
    }
    if (!mounted) return;
    final directPrivateDelete =
        checkpoint.visibility == 'private' &&
        context
                .read<CredibilityProvider?>()
                ?.accessFor('CHECKPOINT_DELETE')
                ?.requiresReview !=
            true;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(
          directPrivateDelete
              ? 'Delete private checkpoint?'
              : 'Request checkpoint deletion?',
        ),
        content: Text(
          directPrivateDelete
              ? 'This private checkpoint will be deleted immediately.'
              : 'The checkpoint remains visible until a map moderator approves the deletion.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: Text(directPrivateDelete ? 'Delete' : 'Submit request'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final success = await provider.requestCheckpointDelete(checkpoint);
    if (success && mounted) {
      await context.read<CredibilityProvider?>()?.fetchAccessStatus();
    }
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          success
              ? directPrivateDelete
                    ? 'Private checkpoint deleted.'
                    : 'Deletion request submitted for moderator approval.'
              : provider.viewError ?? 'Unable to submit the deletion request.',
        ),
      ),
    );
  }

  Future<bool> _ensureCredibilityAccess(
    String featureCode, {
    required String action,
    bool showConditions = true,
  }) async {
    final provider = context.read<CredibilityProvider?>();
    if (provider == null) {
      await _showAccessUnavailable(action);
      return false;
    }
    var decision = provider.accessFor(featureCode);
    if (decision == null) {
      await provider.fetchAccessStatus();
      if (!mounted) return false;
      decision = provider.accessFor(featureCode);
    }
    if (decision == null) {
      await _showAccessUnavailable(action, provider.accessErrorMessage);
      return false;
    }
    if (decision.isAllowed &&
        showConditions &&
        (decision.requiresReview || decision.maxUsage != null)) {
      return await _confirmConditionalAccess(action, decision);
    }
    if (decision.isAllowed) return true;

    final currentScore = provider.accessStatus?.score;
    final requiredScore = decision!.requiredScore;
    final scoreText = currentScore == null
        ? ''
        : ' Current score: $currentScore.';
    final requiredText = requiredScore > 0
        ? ' This action requires at least $requiredScore credibility points.'
        : '';
    await showDialog<void>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Feature unavailable'),
        content: Text(
          'You cannot $action at your current credibility level.'
          '$requiredText$scoreText',
        ),
        actions: [
          FilledButton(
            onPressed: () => Navigator.pop(dialogContext),
            child: const Text('OK'),
          ),
        ],
      ),
    );
    return false;
  }

  Future<void> _showAccessUnavailable(
    String action, [
    String? detail,
  ]) => showDialog<void>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: const Text('Unable to verify access'),
      content: Text(
        detail?.trim().isNotEmpty == true
            ? detail!
            : 'Access for $action could not be checked. Check your connection and try again.',
      ),
      actions: [
        FilledButton(
          onPressed: () => Navigator.pop(dialogContext),
          child: const Text('OK'),
        ),
      ],
    ),
  );

  Future<bool> _confirmConditionalAccess(
    String action,
    CredibilityFeatureAccessModel decision,
  ) async {
    final details = <String>[];
    if (decision.requiresReview) {
      details.add(
        'A moderator must approve this action before it takes effect.',
      );
    }
    if (decision.maxUsage != null) {
      details.add(
        '${decision.remainingUsage ?? 0} of ${decision.maxUsage} submissions remain in the current quota window.',
      );
    }
    if (decision.resetAt != null) {
      details.add('Quota resets at ${decision.resetAt!.toLocal()}.');
    }
    return await showDialog<bool>(
          context: context,
          builder: (dialogContext) => AlertDialog(
            title: const Text('Credibility conditions'),
            content: Text(details.join('\n\n')),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(dialogContext, false),
                child: const Text('Cancel'),
              ),
              FilledButton(
                onPressed: () => Navigator.pop(dialogContext, true),
                child: Text('Continue to $action'),
              ),
            ],
          ),
        ) ??
        false;
  }
}

class _StickyCommentSheetBody extends StatefulWidget {
  const _StickyCommentSheetBody({
    required this.padding,
    required this.horizontalPadding,
    required this.commentsEnabled,
    required this.builder,
    super.key,
  });

  final EdgeInsetsGeometry padding;
  final double horizontalPadding;
  final bool commentsEnabled;
  final Widget Function(BuildContext context, GlobalKey commentsKey) builder;

  @override
  State<_StickyCommentSheetBody> createState() =>
      _StickyCommentSheetBodyState();
}

class _StickyCommentSheetBodyState extends State<_StickyCommentSheetBody> {
  final ScrollController _scrollController = ScrollController();
  final GlobalKey _viewportKey = GlobalKey();
  final GlobalKey _commentsKey = GlobalKey();
  final GlobalKey _composerKey = GlobalKey();
  bool _commentsActive = false;
  bool _visibilityCheckScheduled = false;

  @override
  void initState() {
    super.initState();
    _scrollController.addListener(_scheduleVisibilityCheck);
  }

  @override
  void didUpdateWidget(covariant _StickyCommentSheetBody oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (!widget.commentsEnabled && _commentsActive) {
      _commentsActive = false;
    }
    _scheduleVisibilityCheck();
  }

  void _scheduleVisibilityCheck() {
    if (_visibilityCheckScheduled) return;
    _visibilityCheckScheduled = true;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _visibilityCheckScheduled = false;
      if (mounted) _updateCommentVisibility();
    });
  }

  void _updateCommentVisibility() {
    if (!widget.commentsEnabled) return;
    final commentsBox = _commentsKey.currentContext?.findRenderObject();
    final viewportBox = _viewportKey.currentContext?.findRenderObject();
    if (commentsBox is! RenderBox ||
        viewportBox is! RenderBox ||
        !commentsBox.hasSize ||
        !viewportBox.hasSize) {
      return;
    }
    final commentsTop = commentsBox.localToGlobal(Offset.zero).dy;
    final commentsBottom = commentsTop + commentsBox.size.height;
    final viewportTop = viewportBox.localToGlobal(Offset.zero).dy;
    final viewportBottom = viewportTop + viewportBox.size.height;
    final composerBox = _composerKey.currentContext?.findRenderObject();
    final composerHeight = composerBox is RenderBox && composerBox.hasSize
        ? composerBox.size.height
        : 0.0;
    final keyboardVisible = MediaQuery.viewInsetsOf(context).bottom > 0;
    final nextActive = shouldShowStickyCommentComposer(
      isActive: _commentsActive,
      keyboardVisible: keyboardVisible,
      commentsTop: commentsTop,
      commentsBottom: commentsBottom,
      viewportTop: viewportTop,
      viewportBottom: viewportBottom,
      composerHeight: composerHeight,
    );
    if (nextActive != _commentsActive) {
      setState(() => _commentsActive = nextActive);
    }
  }

  @override
  void dispose() {
    _scrollController
      ..removeListener(_scheduleVisibilityCheck)
      ..dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final userType = context.select<SessionProvider, String?>(
      (provider) => provider.currentUser?.userType,
    );
    final canCreateComment =
        widget.commentsEnabled &&
        (userType == 'Customer' || userType == 'Supporter');
    final keyboardVisible = MediaQuery.viewInsetsOf(context).bottom > 0;
    _scheduleVisibilityCheck();
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Flexible(
          child: SingleChildScrollView(
            key: _viewportKey,
            controller: _scrollController,
            padding: widget.padding,
            keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
            child: widget.builder(context, _commentsKey),
          ),
        ),
        if (canCreateComment)
          Offstage(
            offstage: !_commentsActive,
            child: DecoratedBox(
              key: _composerKey,
              decoration: BoxDecoration(
                color: Theme.of(context).colorScheme.surface,
                border: Border(
                  top: BorderSide(color: Theme.of(context).dividerColor),
                ),
              ),
              child: SafeArea(
                top: false,
                minimum: EdgeInsets.fromLTRB(
                  widget.horizontalPadding,
                  0,
                  widget.horizontalPadding,
                  MainBottomNavigation.sosBodyOverlap +
                      (keyboardVisible ? 4 : 8),
                ),
                child: const MapCommentComposer(),
              ),
            ),
          ),
      ],
    );
  }
}

const _pendingMapReferenceNotice = Text(
  'This item is awaiting moderation. For reference only. Reporting is available after approval.',
);

class _DangerousRouteDetailsSheet extends StatelessWidget {
  const _DangerousRouteDetailsSheet({
    required this.route,
    required this.onClose,
    required this.onEdit,
    required this.onDelete,
  });

  final DangerousRouteModel route;
  final VoidCallback onClose;
  final VoidCallback? onEdit;
  final VoidCallback? onDelete;

  @override
  Widget build(BuildContext context) => Material(
    elevation: 16,
    color: Theme.of(context).colorScheme.surface,
    borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
    child: ConstrainedBox(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.sizeOf(context).height * 0.78,
      ),
      child: _StickyCommentSheetBody(
        key: ValueKey('route-comments-${route.id}'),
        padding: const EdgeInsets.fromLTRB(20, 14, 20, 24),
        horizontalPadding: 20,
        commentsEnabled: route.status.toLowerCase() == 'approved',
        builder: (context, commentsKey) => Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    route.name,
                    style: Theme.of(context).textTheme.titleLarge?.copyWith(
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                ),
                IconButton(
                  onPressed: onClose,
                  icon: const Icon(Icons.close),
                  tooltip: 'Close route details',
                ),
              ],
            ),
            Wrap(
              spacing: 8,
              children: [
                _DetailChip(
                  icon: Icons.warning_amber_rounded,
                  label: '${route.riskLevel} risk',
                  color: Color(_MapScreenState._riskColor(route.riskLevel)),
                ),
                _DetailChip(
                  icon: Icons.fact_check_outlined,
                  label: route.status,
                  color: const Color(0xFF356B8C),
                ),
                _DetailChip(
                  icon: route.visibility == 'private'
                      ? Icons.lock_outline
                      : Icons.public,
                  label: route.visibility,
                  color: const Color(0xFF6B5B95),
                ),
              ],
            ),
            if (route.imageUrl case final imageUrl?) ...[
              const SizedBox(height: 14),
              ClipRRect(
                borderRadius: BorderRadius.circular(16),
                child: Image.network(
                  imageUrl.startsWith('http')
                      ? imageUrl
                      : '${ApiConfig.baseUrl}$imageUrl',
                  height: 180,
                  width: double.infinity,
                  fit: BoxFit.cover,
                  errorBuilder: (_, _, _) => Container(
                    height: 96,
                    alignment: Alignment.center,
                    color: Theme.of(
                      context,
                    ).colorScheme.surfaceContainerHighest,
                    child: const Text('Route photo unavailable'),
                  ),
                ),
              ),
            ],
            if (route.description?.isNotEmpty == true) ...[
              const SizedBox(height: 14),
              Text(route.description!),
            ],
            const SizedBox(height: 10),
            Text(
              route.expiresAt == null
                  ? 'Active until manually turned off'
                  : 'Active until ${_formatMapExpiry(route.expiresAt!)}',
              style: Theme.of(context).textTheme.bodySmall,
            ),
            if (route.pendingChangeStatus == 'pending')
              const Text('A route change is waiting for moderator approval.'),
            if (onEdit != null || onDelete != null) ...[
              const SizedBox(height: 12),
              Row(
                children: [
                  Expanded(
                    child: OutlinedButton.icon(
                      onPressed: onEdit,
                      icon: const Icon(Icons.edit_outlined),
                      label: const Text('Edit'),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: OutlinedButton.icon(
                      onPressed: onDelete,
                      icon: const Icon(Icons.delete_outline),
                      label: const Text('Delete'),
                    ),
                  ),
                ],
              ),
            ],
            if (route.createdBy?.trim().isNotEmpty == true)
              _DetailRow(
                icon: Icons.person_outline,
                title: 'Created by',
                value: route.createdBy!,
                onTap: () => SosUserProfilePopup.showMapCreator(
                  context,
                  targetType: 'dangerous_route',
                  targetId: route.id,
                ),
              ),
            if (route.status.toLowerCase() == 'pending')
              _pendingMapReferenceNotice,
            if (route.status.toLowerCase() == 'approved')
              ReportEntryButton(
                target: ReportTarget(
                  type: 'dangerous_route',
                  id: route.id,
                  name: route.name,
                ),
                label: 'Report this route',
              ),
            if (route.status.toLowerCase() == 'approved')
              MapCommentSection(
                key: commentsKey,
                targetType: 'dangerous_route',
                targetId: route.id,
              ),
          ],
        ),
      ),
    ),
  );
}

class _DangerZoneDetailsSheet extends StatelessWidget {
  const _DangerZoneDetailsSheet({required this.zone, required this.onClose});

  final DangerZoneModel zone;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    final color = Color(_MapScreenState._riskColor(zone.riskLevel));
    final updated = zone.updatedAt?.toLocal();
    return SafeArea(
      top: false,
      child: Card(
        margin: const EdgeInsets.all(12),
        elevation: 8,
        child: ConstrainedBox(
          constraints: BoxConstraints(
            maxHeight: MediaQuery.sizeOf(context).height * 0.78,
          ),
          child: _StickyCommentSheetBody(
            key: ValueKey('zone-comments-${zone.id}'),
            padding: const EdgeInsets.all(16),
            horizontalPadding: 16,
            commentsEnabled: zone.status.toLowerCase() == 'approved',
            builder: (context, commentsKey) => Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Icon(Icons.warning_amber_rounded, color: color),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Text(
                        zone.name,
                        style: Theme.of(context).textTheme.titleLarge?.copyWith(
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: onClose,
                      tooltip: 'Close danger zone details',
                      icon: const Icon(Icons.close),
                    ),
                  ],
                ),
                Wrap(
                  spacing: 8,
                  children: [Chip(label: Text('${zone.riskLevel} risk'))],
                ),
                if (zone.description?.isNotEmpty == true) ...[
                  const SizedBox(height: 8),
                  Text(zone.description!),
                ],
                if (updated != null) ...[
                  const SizedBox(height: 10),
                  Text(
                    'Updated ${updated.day.toString().padLeft(2, '0')}/'
                    '${updated.month.toString().padLeft(2, '0')}/${updated.year} '
                    '${updated.hour.toString().padLeft(2, '0')}:'
                    '${updated.minute.toString().padLeft(2, '0')}',
                    style: Theme.of(context).textTheme.bodySmall,
                  ),
                ],
                const SizedBox(height: 6),
                Text(
                  zone.expiresAt == null
                      ? 'Active until manually turned off'
                      : 'Active until ${_formatMapExpiry(zone.expiresAt!)}',
                  style: Theme.of(context).textTheme.bodySmall,
                ),
                if (zone.createdBy?.trim().isNotEmpty == true)
                  _DetailRow(
                    icon: Icons.person_outline,
                    title: 'Created by',
                    value: zone.createdBy!,
                    onTap: () => SosUserProfilePopup.showMapCreator(
                      context,
                      targetType: 'danger_zone',
                      targetId: zone.id,
                    ),
                  ),
                if (zone.status.toLowerCase() == 'pending')
                  _pendingMapReferenceNotice,
                if (zone.status.toLowerCase() == 'approved')
                  ReportEntryButton(
                    target: ReportTarget(
                      type: 'danger_zone',
                      id: zone.id,
                      name: zone.name,
                    ),
                    label: 'Report this zone',
                  ),
                if (zone.status.toLowerCase() == 'approved')
                  MapCommentSection(
                    key: commentsKey,
                    targetType: 'danger_zone',
                    targetId: zone.id,
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _CheckpointDetailsSheet extends StatelessWidget {
  const _CheckpointDetailsSheet({
    required this.checkpoint,
    required this.onClose,
    required this.onRecenter,
    required this.onEdit,
    required this.onDelete,
  });

  final CheckpointModel checkpoint;
  final VoidCallback onClose;
  final VoidCallback onRecenter;
  final VoidCallback? onEdit;
  final VoidCallback? onDelete;

  @override
  Widget build(BuildContext context) {
    final imageUrl = checkpoint.imageUrl;
    final resolvedImageUrl = imageUrl == null
        ? null
        : imageUrl.startsWith('http')
        ? imageUrl
        : '${ApiConfig.baseUrl}$imageUrl';
    final riskColor = Color(_MapScreenState._riskColor(checkpoint.riskLevel));
    final theme = Theme.of(context);
    return Material(
      elevation: 16,
      color: theme.colorScheme.surface,
      borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
      clipBehavior: Clip.antiAlias,
      child: ConstrainedBox(
        constraints: BoxConstraints(
          maxHeight: MediaQuery.sizeOf(context).height * 0.78,
        ),
        child: _StickyCommentSheetBody(
          key: ValueKey('checkpoint-comments-${checkpoint.id}'),
          padding: const EdgeInsets.fromLTRB(20, 10, 20, 24),
          horizontalPadding: 20,
          commentsEnabled: checkpoint.status.toLowerCase() == 'approved',
          builder: (context, commentsKey) => Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Center(
                child: Container(
                  width: 42,
                  height: 4,
                  decoration: BoxDecoration(
                    color: theme.colorScheme.onSurfaceVariant.withValues(
                      alpha: 0.3,
                    ),
                    borderRadius: BorderRadius.circular(99),
                  ),
                ),
              ),
              const SizedBox(height: 12),
              if (resolvedImageUrl != null) ...[
                ClipRRect(
                  borderRadius: BorderRadius.circular(20),
                  child: Stack(
                    children: [
                      Image.network(
                        resolvedImageUrl,
                        height: 170,
                        width: double.infinity,
                        fit: BoxFit.cover,
                        errorBuilder: (_, _, _) =>
                            const _CheckpointImageFallback(),
                      ),
                      Positioned(
                        top: 10,
                        right: 10,
                        child: _RoundMapButton(
                          tooltip: 'Close checkpoint details',
                          icon: Icons.close,
                          onPressed: onClose,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 16),
              ],
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          checkpoint.name,
                          style: theme.textTheme.titleLarge?.copyWith(
                            fontWeight: FontWeight.w800,
                            height: 1.15,
                          ),
                        ),
                        const SizedBox(height: 9),
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: [
                            _DetailChip(
                              icon: Icons.warning_amber_rounded,
                              label: _riskLabel(checkpoint.riskLevel),
                              color: riskColor,
                            ),
                            _DetailChip(
                              icon: Icons.verified_outlined,
                              label: _statusLabel(checkpoint.status),
                              color: const Color(0xFF356B8C),
                            ),
                            _DetailChip(
                              icon: checkpoint.visibility == 'private'
                                  ? Icons.lock_outline
                                  : Icons.public,
                              label: checkpoint.visibility,
                              color: const Color(0xFF6B5B95),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                  if (resolvedImageUrl == null)
                    _RoundMapButton(
                      tooltip: 'Close checkpoint details',
                      icon: Icons.close,
                      onPressed: onClose,
                    ),
                ],
              ),
              if (checkpoint.description?.isNotEmpty == true) ...[
                const SizedBox(height: 14),
                Text(
                  checkpoint.description!,
                  style: theme.textTheme.bodyMedium?.copyWith(height: 1.45),
                ),
              ],
              const SizedBox(height: 16),
              if (checkpoint.createdBy?.isNotEmpty == true)
                _DetailRow(
                  icon: Icons.person_outline,
                  title: 'Created by',
                  value: checkpoint.createdBy!,
                  onTap: () => SosUserProfilePopup.showMapCreator(
                    context,
                    targetType: 'checkpoint',
                    targetId: checkpoint.id,
                  ),
                ),
              _DetailRow(
                icon: Icons.schedule_outlined,
                title: 'Reported',
                value: _formatDate(checkpoint.createdAt),
              ),
              _DetailRow(
                icon: Icons.timer_outlined,
                title: 'Active until',
                value: checkpoint.expiresAt == null
                    ? 'Manually turned off'
                    : _formatMapExpiry(checkpoint.expiresAt!),
              ),
              const SizedBox(height: 12),
              if (checkpoint.pendingChangeStatus == 'pending') ...[
                Container(
                  width: double.infinity,
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: theme.colorScheme.secondaryContainer,
                    borderRadius: BorderRadius.circular(12),
                  ),
                  child: Text(
                    checkpoint.pendingChangeType == 'delete'
                        ? 'Deletion request pending moderator approval.'
                        : 'Update request pending moderator approval.',
                  ),
                ),
                const SizedBox(height: 12),
              ],
              SizedBox(
                width: double.infinity,
                child: FilledButton.icon(
                  onPressed: onRecenter,
                  icon: const Icon(Icons.my_location),
                  label: const Text('Center on map'),
                  style: FilledButton.styleFrom(
                    padding: const EdgeInsets.symmetric(vertical: 14),
                  ),
                ),
              ),
              if (checkpoint.isOwnedByCurrentUser &&
                  checkpoint.status == 'approved' &&
                  checkpoint.pendingChangeStatus != 'pending') ...[
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: OutlinedButton.icon(
                        onPressed: onEdit,
                        icon: const Icon(Icons.edit_outlined),
                        label: const Text('Edit'),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: OutlinedButton.icon(
                        onPressed: onDelete,
                        icon: const Icon(Icons.delete_outline),
                        label: const Text('Delete'),
                      ),
                    ),
                  ],
                ),
              ],
              if (checkpoint.status.toLowerCase() == 'pending')
                _pendingMapReferenceNotice,
              if (checkpoint.status.toLowerCase() == 'approved')
                ReportEntryButton(
                  target: ReportTarget(
                    type: 'checkpoint',
                    id: checkpoint.id,
                    name: checkpoint.name,
                  ),
                  label: 'Report this checkpoint',
                ),
              if (checkpoint.status.toLowerCase() == 'approved')
                MapCommentSection(
                  key: commentsKey,
                  targetType: 'checkpoint',
                  targetId: checkpoint.id,
                ),
            ],
          ),
        ),
      ),
    );
  }

  static String _riskLabel(String value) => switch (value.toLowerCase()) {
    'critical' => 'Critical risk',
    'high' => 'High risk',
    'medium' => 'Medium risk',
    'low' => 'Low risk',
    _ => 'Risk unverified',
  };

  static String _statusLabel(String value) => switch (value.toLowerCase()) {
    'approved' => 'Verified checkpoint',
    'pending' => 'Pending review',
    'rejected' => 'Rejected',
    'archived' => 'Archived',
    _ => 'Checkpoint',
  };

  static String _formatDate(DateTime value) {
    final local = value.toLocal();
    String two(int number) => number.toString().padLeft(2, '0');
    return '${two(local.hour)}:${two(local.minute)} · '
        '${two(local.day)}/${two(local.month)}/${local.year}';
  }
}

class _DetailChip extends StatelessWidget {
  const _DetailChip({
    required this.icon,
    required this.label,
    required this.color,
  });

  final IconData icon;
  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
    decoration: BoxDecoration(
      color: color.withValues(alpha: 0.1),
      borderRadius: BorderRadius.circular(99),
      border: Border.all(color: color.withValues(alpha: 0.24)),
    ),
    child: Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(icon, size: 16, color: color),
        const SizedBox(width: 6),
        Text(
          label,
          style: TextStyle(
            color: color,
            fontWeight: FontWeight.w700,
            fontSize: 12,
          ),
        ),
      ],
    ),
  );
}

class _DetailRow extends StatelessWidget {
  const _DetailRow({
    required this.icon,
    required this.title,
    required this.value,
    this.onTap,
  });

  final IconData icon;
  final String title;
  final String value;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 10),
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Icon(icon, size: 21, color: Theme.of(context).colorScheme.primary),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                title,
                style: Theme.of(context).textTheme.labelMedium?.copyWith(
                  color: Theme.of(context).colorScheme.onSurfaceVariant,
                ),
              ),
              const SizedBox(height: 1),
              if (onTap == null)
                Text(value, style: Theme.of(context).textTheme.bodyMedium)
              else
                InkWell(
                  onTap: onTap,
                  child: Text(
                    value,
                    style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                      decoration: TextDecoration.underline,
                    ),
                  ),
                ),
            ],
          ),
        ),
      ],
    ),
  );
}

class _RoundMapButton extends StatelessWidget {
  const _RoundMapButton({
    required this.tooltip,
    required this.icon,
    required this.onPressed,
  });

  final String tooltip;
  final IconData icon;
  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) => Material(
    color: Theme.of(context).colorScheme.surface.withValues(alpha: 0.94),
    shape: const CircleBorder(),
    elevation: 2,
    child: IconButton(tooltip: tooltip, onPressed: onPressed, icon: Icon(icon)),
  );
}

class _CheckpointImageFallback extends StatelessWidget {
  const _CheckpointImageFallback();

  @override
  Widget build(BuildContext context) => Container(
    height: 170,
    color: Theme.of(context).colorScheme.surfaceContainerHighest,
    alignment: Alignment.center,
    child: const Icon(Icons.broken_image_outlined, size: 42),
  );
}

class _ProjectedCircleLocation {
  const _ProjectedCircleLocation(this.position, this.isEdge);

  final Offset position;
  final bool isEdge;
}

class _CircleMemberLocationSheet extends StatefulWidget {
  const _CircleMemberLocationSheet({required this.locationKey});

  final String locationKey;

  @override
  State<_CircleMemberLocationSheet> createState() =>
      _CircleMemberLocationSheetState();
}

class _CircleMemberLocationSheetState
    extends State<_CircleMemberLocationSheet> {
  Timer? _clock;
  bool _closeScheduled = false;
  bool _addressLoading = false;
  DateTime? _addressRequestedAt;
  CircleLiveLocation? _addressLocation;
  String? _address;

  void _updateAddress(MapProvider provider, CircleLiveLocation location) {
    if (_addressLoading) return;
    final previous = _addressLocation;
    // About 100 m: avoid reverse-geocoding each GPS sample.
    final moved =
        previous == null ||
        (previous.latitude - location.latitude).abs() > 0.0009 ||
        (previous.longitude - location.longitude).abs() > 0.0009;
    if (!moved && _address != null) return;
    if (_addressRequestedAt != null &&
        DateTime.now().difference(_addressRequestedAt!) <
            const Duration(minutes: 1)) {
      if (moved) _address = null;
      return;
    }
    _addressLoading = true;
    _addressRequestedAt = DateTime.now();
    _addressLocation = location;
    _address = null;
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      if (!mounted) return;
      final address = await provider.resolveCircleAddress(widget.locationKey);
      if (!mounted) return;
      setState(() {
        _addressLoading = false;
        _address = address;
      });
    });
  }

  @override
  void initState() {
    super.initState();
    _clock = Timer.periodic(const Duration(seconds: 1), (_) {
      if (mounted) setState(() {});
    });
  }

  @override
  void dispose() {
    _clock?.cancel();
    super.dispose();
  }

  void _closeAfterBuild() {
    if (_closeScheduled) return;
    _closeScheduled = true;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) Navigator.of(context).maybePop();
    });
  }

  String _circleLabelFor(
    CircleLiveLocation location,
    SafetyCircleProvider circles,
  ) {
    final own = circles.ownCircle;
    if (own?.id == location.circleId) {
      return own!.owner.id == location.userId
          ? 'Owner Circle'
          : '${own.owner.name}\'s Circle';
    }
    for (final membership in circles.memberships) {
      if (membership.id != location.circleId) continue;
      return membership.ownerName.trim().toLowerCase() ==
              location.name.trim().toLowerCase()
          ? 'Owner Circle'
          : '${membership.ownerName}\'s Circle';
    }
    return 'Safety Circle';
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<MapProvider>();
    final location = provider.circleLocations
        .where((item) => item.key == widget.locationKey)
        .firstOrNull;
    final now = DateTime.now();
    if (location == null ||
        (location.expiresAt != null && !location.expiresAt!.isAfter(now))) {
      _closeAfterBuild();
      return const SizedBox.shrink();
    }

    final live = isLiveLocation(
      location,
      now: now,
      realtimeConnected: provider.circleRealtimeConnected,
    );
    _updateAddress(provider, location);
    final device = live && location.device?.isFresh(now) == true
        ? location.device
        : null;
    final viewer = provider.currentMapLocation;
    final distance =
        viewer != null &&
            now.difference(viewer.timestamp) < const Duration(minutes: 2)
        ? provider.distanceFromCurrent(location.latitude, location.longitude)
        : null;
    final circleLabel = _circleLabelFor(
      location,
      context.watch<SafetyCircleProvider>(),
    );
    final displayName = location.name.trim().isEmpty
        ? 'Safety Circle member'
        : location.name.trim();
    return Material(
      color: Theme.of(context).colorScheme.surface,
      borderRadius: const BorderRadius.vertical(top: Radius.circular(24)),
      clipBehavior: Clip.antiAlias,
      child: SafeArea(
        top: false,
        child: ConstrainedBox(
          constraints: BoxConstraints(
            maxHeight: MediaQuery.sizeOf(context).height * 0.85,
          ),
          child: SingleChildScrollView(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(20, 10, 20, 24),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Container(
                    width: 42,
                    height: 4,
                    decoration: BoxDecoration(
                      color: Theme.of(context).colorScheme.outlineVariant,
                      borderRadius: BorderRadius.circular(999),
                    ),
                  ),
                  const SizedBox(height: 10),
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      _MemberInfoAvatar(
                        name: displayName,
                        avatarUrl: location.avatarUrl,
                      ),
                      const SizedBox(width: 14),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              displayName,
                              style: Theme.of(context).textTheme.titleLarge
                                  ?.copyWith(fontWeight: FontWeight.w700),
                            ),
                            const SizedBox(height: 6),
                            _LocationStatusChip(live: live, label: circleLabel),
                          ],
                        ),
                      ),
                      IconButton(
                        tooltip: 'Close member information',
                        onPressed: () => Navigator.of(context).pop(),
                        icon: const Icon(Icons.close),
                      ),
                    ],
                  ),
                  const SizedBox(height: 18),
                  _MemberLocationRow(
                    icon: Icons.schedule_outlined,
                    label: 'Last Updated',
                    value: formatLiveLocationAge(location.capturedAt, now: now),
                  ),
                  const SizedBox(height: 12),
                  _MemberLocationRow(
                    icon: Icons.location_on_outlined,
                    label: 'Address',
                    value: _address ?? unknownLiveLocationAddress,
                  ),
                  const SizedBox(height: 12),
                  _MemberLocationRow(
                    icon: Icons.gps_fixed,
                    label: 'GPS accuracy',
                    value: location.accuracy == null
                        ? 'Unavailable'
                        : '±${location.accuracy!.round()} m',
                  ),
                  const SizedBox(height: 12),
                  _MemberLocationRow(
                    icon: Icons.straighten,
                    label: 'Distance from you',
                    value: distance == null
                        ? 'Unavailable'
                        : distance < 1000
                        ? '${distance.round()} m'
                        : '${(distance / 1000).toStringAsFixed(1)} km',
                  ),
                  const SizedBox(height: 12),
                  _MemberLocationRow(
                    icon: Icons.battery_std,
                    label: 'Battery',
                    value: device?.batteryPercentage == null
                        ? 'Unavailable'
                        : '${device!.batteryPercentage}%',
                  ),
                  if (!live) ...[
                    const SizedBox(height: 16),
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFFFF4E5),
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: const Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Icon(
                            Icons.warning_amber_rounded,
                            color: Color(0xFF9A5B00),
                          ),
                          SizedBox(width: 10),
                          Expanded(
                            child: Text(
                              'The last known location may no longer be accurate.',
                              style: TextStyle(color: Color(0xFF714200)),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _MemberInfoAvatar extends StatelessWidget {
  const _MemberInfoAvatar({required this.name, required this.avatarUrl});

  final String name;
  final String? avatarUrl;

  String get _initial {
    final trimmed = name.trim();
    return trimmed.isEmpty
        ? '?'
        : String.fromCharCode(trimmed.runes.first).toUpperCase();
  }

  @override
  Widget build(BuildContext context) {
    final fallback = Container(
      color: const Color(0xFFD5F5EA),
      alignment: Alignment.center,
      child: Text(
        _initial,
        style: const TextStyle(
          color: Color(0xFF0F766E),
          fontSize: 22,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
    final url = avatarUrl?.trim();
    return ClipOval(
      child: SizedBox.square(
        dimension: 64,
        child: url == null || url.isEmpty
            ? fallback
            : Image.network(
                url,
                fit: BoxFit.cover,
                loadingBuilder: (_, image, progress) =>
                    progress == null ? image : fallback,
                errorBuilder: (_, _, _) => fallback,
              ),
      ),
    );
  }
}

class _LocationStatusChip extends StatelessWidget {
  const _LocationStatusChip({required this.live, required this.label});

  final bool live;
  final String label;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
    decoration: BoxDecoration(
      color: live ? const Color(0xFFDDF8EC) : const Color(0xFFE9ECEB),
      borderRadius: BorderRadius.circular(999),
    ),
    child: Text(
      label,
      style: TextStyle(
        color: live ? const Color(0xFF087A55) : const Color(0xFF59635F),
        fontWeight: FontWeight.w700,
      ),
    ),
  );
}

class _MemberLocationRow extends StatelessWidget {
  const _MemberLocationRow({
    required this.icon,
    required this.label,
    required this.value,
  });

  final IconData icon;
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) => Row(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Icon(icon, size: 22, color: Theme.of(context).colorScheme.primary),
      const SizedBox(width: 12),
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              label,
              style: Theme.of(context).textTheme.labelMedium?.copyWith(
                color: Theme.of(context).colorScheme.onSurfaceVariant,
              ),
            ),
            const SizedBox(height: 2),
            Text(value, style: Theme.of(context).textTheme.bodyLarge),
          ],
        ),
      ),
    ],
  );
}

class _CircleMemberAvatar extends StatelessWidget {
  const _CircleMemberAvatar({
    required this.name,
    required this.avatarUrl,
    required this.fresh,
    required this.edge,
    required this.onTap,
  });

  final String name;
  final String? avatarUrl;
  final bool fresh;
  final bool edge;
  final VoidCallback onTap;

  String get _initials {
    final parts = name
        .trim()
        .split(RegExp(r'\s+'))
        .where((part) => part.isNotEmpty)
        .toList();
    if (parts.isEmpty) return '?';
    String first(String part) =>
        String.fromCharCode(part.runes.first).toUpperCase();
    return parts.length == 1
        ? first(parts.first)
        : '${first(parts.first)}${first(parts.last)}';
  }

  @override
  Widget build(BuildContext context) {
    final fallback = CircleAvatar(
      backgroundColor: const Color(0xFFD5F5EA),
      child: Text(
        _initials,
        style: const TextStyle(
          color: Color(0xFF0F766E),
          fontWeight: FontWeight.w700,
        ),
      ),
    );
    final url = avatarUrl?.trim();
    return Tooltip(
      message: '${edge ? 'Focus' : 'View'} ${name.isEmpty ? 'member' : name}',
      child: Material(
        color: Colors.white,
        elevation: edge ? 5 : 3,
        shape: CircleBorder(
          side: BorderSide(
            color: fresh ? const Color(0xFF20A879) : const Color(0xFF909A97),
            width: 2,
          ),
        ),
        child: InkWell(
          customBorder: const CircleBorder(),
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.all(2),
            child: ClipOval(
              child: SizedBox.square(
                dimension: 36,
                child: url == null || url.isEmpty
                    ? fallback
                    : Image.network(
                        url,
                        fit: BoxFit.cover,
                        loadingBuilder: (_, image, progress) =>
                            progress == null ? image : fallback,
                        errorBuilder: (_, _, _) => fallback,
                      ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _SearchResults extends StatelessWidget {
  const _SearchResults({required this.suggestions, required this.onSelected});

  final List<LocationSuggestion> suggestions;
  final ValueChanged<LocationSuggestion> onSelected;

  @override
  Widget build(BuildContext context) {
    return Material(
      elevation: 5,
      color: Colors.white,
      borderRadius: BorderRadius.circular(14),
      clipBehavior: Clip.antiAlias,
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxHeight: 300),
        child: ListView.separated(
          padding: EdgeInsets.zero,
          shrinkWrap: true,
          itemCount: suggestions.length,
          separatorBuilder: (_, _) => const Divider(height: 1),
          itemBuilder: (context, index) {
            final place = suggestions[index];
            return ListTile(
              leading: const Icon(Icons.location_on_outlined),
              title: Text(place.name.isEmpty ? place.display : place.name),
              subtitle: Text(
                place.address.isEmpty ? place.display : place.address,
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
              ),
              onTap: () => onSelected(place),
            );
          },
        ),
      ),
    );
  }
}

class _LocationPopup extends StatelessWidget {
  const _LocationPopup({
    required this.location,
    required this.onClose,
    required this.onDirections,
  });

  final LocationDetail location;
  final VoidCallback onClose;
  final VoidCallback onDirections;

  @override
  Widget build(BuildContext context) {
    final rows = <(String, String)>[
      ('Street', location.street),
      ('Ward', location.ward),
      ('District', location.district),
      ('City / Province', location.city),
      (
        'Coordinates',
        '${location.latitude.toStringAsFixed(6)}, ${location.longitude.toStringAsFixed(6)}',
      ),
    ].where((row) => row.$2.trim().isNotEmpty);

    return Container(
      key: const ValueKey('location-detail-popup'),
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(24),
        border: Border.all(color: AppPalette.border),
        boxShadow: const [
          BoxShadow(
            color: Color(0x3807502E),
            blurRadius: 26,
            offset: Offset(0, 12),
          ),
        ],
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: double.infinity,
            padding: const EdgeInsets.fromLTRB(16, 15, 8, 15),
            decoration: const BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.centerLeft,
                end: Alignment.centerRight,
                colors: [AppPalette.headerStart, AppPalette.headerEnd],
              ),
            ),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: 46,
                  height: 46,
                  decoration: BoxDecoration(
                    color: Colors.white.withValues(alpha: 0.16),
                    borderRadius: BorderRadius.circular(15),
                    border: Border.all(
                      color: Colors.white.withValues(alpha: 0.24),
                    ),
                  ),
                  child: const Icon(
                    Icons.location_on_rounded,
                    color: Colors.white,
                    size: 27,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        location.name.isEmpty
                            ? 'Selected location'
                            : location.name,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 17,
                          fontWeight: FontWeight.w800,
                        ),
                      ),
                      if (location.display.isNotEmpty) ...[
                        const SizedBox(height: 4),
                        Text(
                          location.display,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(
                            color: Colors.white.withValues(alpha: 0.82),
                            fontSize: 12,
                            height: 1.3,
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
                IconButton(
                  tooltip: 'Close location details',
                  onPressed: onClose,
                  style: IconButton.styleFrom(foregroundColor: Colors.white),
                  icon: const Icon(Icons.close_rounded),
                ),
              ],
            ),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(15, 14, 15, 15),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                for (final row in rows)
                  _LocationDetailLine(label: row.$1, value: row.$2),
                const SizedBox(height: 10),
                SizedBox(
                  width: double.infinity,
                  child: FilledButton.icon(
                    onPressed: onDirections,
                    style: FilledButton.styleFrom(
                      minimumSize: const ui.Size.fromHeight(50),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(15),
                      ),
                    ),
                    icon: const Icon(Icons.directions_rounded),
                    label: const Text('Directions'),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _LocationDetailLine extends StatelessWidget {
  const _LocationDetailLine({required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final icon = switch (label) {
      'Street' => Icons.signpost_outlined,
      'Ward' => Icons.location_city_outlined,
      'District' => Icons.apartment_rounded,
      'City / Province' => Icons.map_outlined,
      _ => Icons.my_location_rounded,
    };
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Container(
        width: double.infinity,
        padding: const EdgeInsets.symmetric(horizontal: 11, vertical: 9),
        decoration: BoxDecoration(
          color: AppPalette.ground,
          borderRadius: BorderRadius.circular(13),
        ),
        child: Row(
          children: [
            Icon(icon, size: 18, color: AppPalette.primaryDark),
            const SizedBox(width: 9),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    label,
                    style: const TextStyle(
                      color: AppPalette.textMuted,
                      fontSize: 10,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                  const SizedBox(height: 1),
                  Text(
                    value,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      color: AppPalette.text,
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _DirectionsEndpointsCard extends StatelessWidget {
  const _DirectionsEndpointsCard({
    required this.origin,
    required this.destination,
    required this.onOriginTap,
    required this.onClose,
  });

  final String origin;
  final String destination;
  final VoidCallback onOriginTap;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) => Card(
    elevation: 8,
    margin: EdgeInsets.zero,
    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
    child: Padding(
      padding: const EdgeInsets.fromLTRB(12, 8, 4, 8),
      child: Row(
        children: [
          const Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(Icons.my_location, size: 20, color: Color(0xFF2563EB)),
              SizedBox(height: 4),
              Text('⋮', style: TextStyle(color: Colors.grey, height: 0.8)),
              SizedBox(height: 4),
              Icon(Icons.location_on, size: 22, color: Color(0xFFB42318)),
            ],
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                InkWell(
                  key: const ValueKey('directions-origin-field'),
                  borderRadius: BorderRadius.circular(10),
                  onTap: onOriginTap,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 8,
                      vertical: 10,
                    ),
                    child: Row(
                      children: [
                        Expanded(
                          child: Text(
                            origin,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(fontWeight: FontWeight.w600),
                          ),
                        ),
                        const Icon(Icons.edit_location_alt_outlined, size: 20),
                      ],
                    ),
                  ),
                ),
                const Divider(height: 1),
                Padding(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 8,
                    vertical: 10,
                  ),
                  child: Align(
                    alignment: Alignment.centerLeft,
                    child: Text(
                      destination,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(fontWeight: FontWeight.w600),
                    ),
                  ),
                ),
              ],
            ),
          ),
          IconButton(
            tooltip: 'Close directions',
            onPressed: onClose,
            icon: const Icon(Icons.close),
          ),
        ],
      ),
    ),
  );
}

class _DirectionsOriginPicker extends StatefulWidget {
  const _DirectionsOriginPicker({required this.provider});

  final MapProvider provider;

  @override
  State<_DirectionsOriginPicker> createState() =>
      _DirectionsOriginPickerState();
}

class _DirectionsOriginPickerState extends State<_DirectionsOriginPicker> {
  final _controller = TextEditingController();
  Timer? _debounce;

  @override
  void dispose() {
    _debounce?.cancel();
    _controller.dispose();
    super.dispose();
  }

  void _onChanged(String value) {
    _debounce?.cancel();
    final query = value.trim();
    if (query.isEmpty) {
      widget.provider.clearDirectionsOriginSearch();
      return;
    }
    _debounce = Timer(const Duration(milliseconds: 400), () {
      widget.provider.searchDirectionsOrigins(query);
    });
  }

  Future<void> _select(LocationSuggestion suggestion) async {
    final selected = await widget.provider.selectDirectionsOrigin(suggestion);
    if (mounted && selected) Navigator.of(context).pop(false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      flexibleSpace: const AppHeaderBackground(),
      titleSpacing: 0,
      title: TextField(
        key: const ValueKey('directions-origin-search-field'),
        controller: _controller,
        autofocus: true,
        textInputAction: TextInputAction.search,
        onChanged: _onChanged,
        onSubmitted: widget.provider.searchDirectionsOrigins,
        decoration: const InputDecoration(
          hintText: 'Choose starting location',
          border: InputBorder.none,
        ),
      ),
    ),
    body: AnimatedBuilder(
      animation: widget.provider,
      builder: (context, _) {
        final provider = widget.provider;
        final loading =
            provider.directionsOriginSearchStatus == MapSearchStatus.loading;
        return Column(
          children: [
            ListTile(
              key: const ValueKey('directions-pick-origin-on-map'),
              leading: const CircleAvatar(child: Icon(Icons.location_on)),
              title: const Text('Choose on map'),
              subtitle: const Text('Tap a point directly on the map'),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => Navigator.of(context).pop(true),
            ),
            if (loading) const LinearProgressIndicator(),
            const Divider(height: 1),
            if (provider.directionsOriginSearchError case final error?)
              Padding(
                padding: const EdgeInsets.all(16),
                child: Text(
                  error,
                  style: TextStyle(color: Theme.of(context).colorScheme.error),
                ),
              ),
            Expanded(
              child: provider.directionsOriginSuggestions.isEmpty
                  ? Center(
                      child: Padding(
                        padding: const EdgeInsets.all(24),
                        child: Text(
                          loading
                              ? 'Searching…'
                              : 'Enter an address or place name, or choose a point on the map.',
                          textAlign: TextAlign.center,
                          style: Theme.of(context).textTheme.bodyLarge,
                        ),
                      ),
                    )
                  : ListView.separated(
                      itemCount: provider.directionsOriginSuggestions.length,
                      separatorBuilder: (_, _) => const Divider(height: 1),
                      itemBuilder: (context, index) {
                        final place =
                            provider.directionsOriginSuggestions[index];
                        return ListTile(
                          leading: const CircleAvatar(
                            child: Icon(Icons.place_outlined),
                          ),
                          title: Text(
                            place.name.isEmpty ? place.display : place.name,
                          ),
                          subtitle: Text(
                            place.address.isEmpty
                                ? place.display
                                : place.address,
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                          ),
                          onTap: loading ? null : () => _select(place),
                        );
                      },
                    ),
            ),
          ],
        );
      },
    ),
  );
}

class _DirectionsPanel extends StatelessWidget {
  const _DirectionsPanel({
    required this.provider,
    required this.onClose,
    required this.scrollController,
  });

  final MapProvider provider;
  final VoidCallback onClose;
  final ScrollController scrollController;

  @override
  Widget build(BuildContext context) {
    final plan = provider.directionsPlan;
    final loading = provider.directionsStatus == MapDirectionsStatus.loading;

    String durationText(double seconds) {
      final minutes = (seconds / 60).ceil();
      if (minutes < 60) return '$minutes min';
      final remaining = minutes % 60;
      return '${minutes ~/ 60} hr${remaining == 0 ? '' : ' $remaining min'}';
    }

    return Card(
      elevation: 8,
      margin: EdgeInsets.zero,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      clipBehavior: Clip.antiAlias,
      child: ListView(
        controller: scrollController,
        padding: const EdgeInsets.fromLTRB(16, 10, 16, 20),
        children: [
          Center(
            child: Container(
              width: 44,
              height: 5,
              decoration: BoxDecoration(
                color: Theme.of(context).colorScheme.outlineVariant,
                borderRadius: BorderRadius.circular(99),
              ),
            ),
          ),
          const SizedBox(height: 4),
          Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      'Directions',
                      style: TextStyle(
                        fontSize: 18,
                        fontWeight: FontWeight.bold,
                      ),
                    ),
                    if (plan != null)
                      Text(
                        '${(plan.distanceMeters / 1000).toStringAsFixed(1)} km'
                        ' · ${durationText(plan.durationSeconds)}',
                        style: Theme.of(context).textTheme.bodySmall,
                      ),
                  ],
                ),
              ),
              IconButton(
                tooltip: 'Close directions',
                onPressed: onClose,
                icon: const Icon(Icons.close),
              ),
            ],
          ),
          const SizedBox(height: 4),
          if (loading) const LinearProgressIndicator(),
          if (provider.directionsError case final error?)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 8),
              child: Text(
                error,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
            ),
          if (plan != null) ...[
            const Divider(),
            Text(
              'Distance: '
              '${(plan.distanceMeters / 1000).toStringAsFixed(1)} km',
            ),
            Text(
              'Estimated travel time: ${durationText(plan.durationSeconds)}',
            ),
            Text(
              'Estimated arrival: '
              '${TimeOfDay.fromDateTime(plan.estimatedArrivalAt.toLocal()).format(context)}',
            ),
            if (plan.riskAssessment case final assessment?) ...[
              const SizedBox(height: 14),
              _RouteRiskCard(
                assessment: assessment,
                recommendationReason: plan.recommendationReason,
              ),
            ],
            const SizedBox(height: 12),
            const Text(
              'Turn-by-turn directions',
              style: TextStyle(fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 8),
            for (var index = 0; index < plan.steps.length; index++)
              Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: Text(
                  '${index + 1}. '
                  '${plan.steps[index].instruction.isEmpty ? 'Continue' : plan.steps[index].instruction} '
                  '(${plan.steps[index].distanceMeters.round()} m)',
                ),
              ),
          ],
        ],
      ),
    );
  }
}

class _RouteRiskCard extends StatelessWidget {
  const _RouteRiskCard({
    required this.assessment,
    required this.recommendationReason,
  });

  final MapRouteRiskAssessment assessment;
  final String? recommendationReason;

  @override
  Widget build(BuildContext context) {
    final level = assessment.level.toLowerCase();
    final color = switch (level) {
      'critical' => const Color(0xFFB4232B),
      'high' => const Color(0xFFE5484D),
      'medium' => const Color(0xFFE18A00),
      _ => AppPalette.primaryDark,
    };
    final warningCount = assessment.warnings.length;
    return Container(
      key: const ValueKey('directions-risk-assessment'),
      padding: const EdgeInsets.all(15),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.08),
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: color.withValues(alpha: 0.28)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Container(
                width: 42,
                height: 42,
                decoration: BoxDecoration(
                  color: color.withValues(alpha: 0.14),
                  borderRadius: BorderRadius.circular(13),
                ),
                child: Icon(
                  warningCount == 0
                      ? Icons.shield_rounded
                      : Icons.warning_amber_rounded,
                  color: color,
                ),
              ),
              const SizedBox(width: 11),
              const Expanded(
                child: Text(
                  'Route risk',
                  style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800),
                ),
              ),
              Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 10,
                  vertical: 6,
                ),
                decoration: BoxDecoration(
                  color: color,
                  borderRadius: BorderRadius.circular(99),
                ),
                child: Text(
                  '${assessment.score.round()}/100 · ${level.toUpperCase()}',
                  style: const TextStyle(
                    color: Colors.white,
                    fontSize: 11,
                    fontWeight: FontWeight.w800,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 10),
          Text(
            warningCount == 0
                ? 'No active public hazards were detected along this route.'
                : '$warningCount active hazard${warningCount == 1 ? '' : 's'} detected along this route.',
            style: const TextStyle(fontWeight: FontWeight.w600, height: 1.35),
          ),
          if (recommendationReason?.trim().isNotEmpty == true) ...[
            const SizedBox(height: 5),
            Text(
              recommendationReason!.trim(),
              style: const TextStyle(
                color: AppPalette.textMuted,
                fontSize: 12,
                height: 1.35,
              ),
            ),
          ],
          for (final warning in assessment.warnings) ...[
            const SizedBox(height: 10),
            _RouteRiskWarningTile(warning: warning, color: color),
          ],
          const SizedBox(height: 9),
          const Text(
            'Estimated from active public reports. This does not guarantee that a route is safe.',
            style: TextStyle(
              color: AppPalette.textMuted,
              fontSize: 10,
              height: 1.3,
            ),
          ),
        ],
      ),
    );
  }
}

class _RouteRiskWarningTile extends StatelessWidget {
  const _RouteRiskWarningTile({required this.warning, required this.color});

  final MapRouteRiskWarning warning;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final icon = switch (warning.type) {
      'checkpoint' => Icons.shield_outlined,
      'dangerous_route' => Icons.route_outlined,
      'danger_zone' => Icons.crisis_alert_rounded,
      _ => Icons.warning_amber_rounded,
    };
    return Container(
      padding: const EdgeInsets.all(11),
      decoration: BoxDecoration(
        color: Colors.white.withValues(alpha: 0.82),
        borderRadius: BorderRadius.circular(14),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(icon, color: color, size: 21),
          const SizedBox(width: 9),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        warning.name,
                        style: const TextStyle(fontWeight: FontWeight.w800),
                      ),
                    ),
                    Text(
                      warning.severity.toUpperCase(),
                      style: TextStyle(
                        color: color,
                        fontSize: 10,
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 3),
                Text(
                  warning.message,
                  style: const TextStyle(
                    color: AppPalette.textMuted,
                    fontSize: 11,
                    height: 1.35,
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _DirectionsDraggableSheet extends StatelessWidget {
  const _DirectionsDraggableSheet({
    required this.provider,
    required this.onClose,
  });

  final MapProvider provider;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) => DraggableScrollableSheet(
    expand: false,
    initialChildSize: 0.34,
    minChildSize: 0.12,
    maxChildSize: 0.68,
    snap: true,
    snapSizes: const [0.12, 0.34, 0.68],
    builder: (context, scrollController) => Padding(
      padding: const EdgeInsets.fromLTRB(8, 0, 8, 8),
      child: _DirectionsPanel(
        provider: provider,
        onClose: onClose,
        scrollController: scrollController,
      ),
    ),
  );
}

class _MessageCard extends StatelessWidget {
  const _MessageCard({required this.message, this.isError = false});

  final String message;
  final bool isError;

  @override
  Widget build(BuildContext context) {
    return Card(
      color: isError
          ? Theme.of(context).colorScheme.errorContainer
          : Colors.white,
      child: Padding(padding: const EdgeInsets.all(12), child: Text(message)),
    );
  }
}

String _formatMapExpiry(DateTime value) {
  final local = value.toLocal();
  return '${local.day.toString().padLeft(2, '0')}/'
      '${local.month.toString().padLeft(2, '0')}/${local.year} '
      '${local.hour.toString().padLeft(2, '0')}:'
      '${local.minute.toString().padLeft(2, '0')}';
}

class _MapError extends StatelessWidget {
  const _MapError({required this.message, required this.onRetry});

  final String message;
  final Future<void> Function() onRetry;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.map_outlined, size: 48),
            const SizedBox(height: 12),
            Text(message, textAlign: TextAlign.center),
            const SizedBox(height: 12),
            FilledButton.icon(
              onPressed: onRetry,
              icon: const Icon(Icons.refresh),
              label: const Text('Try again'),
            ),
          ],
        ),
      ),
    );
  }
}
