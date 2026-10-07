import 'dart:async';
import 'dart:math' as math;
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:mapbox_maps_flutter/mapbox_maps_flutter.dart';
import 'package:provider/provider.dart';

import '../../../config/api_config.dart';
import '../../../models/checkpoint_model.dart';
import '../../../models/location_model.dart';
import '../../../models/safety_circle_model.dart';
import '../../../providers/map_provider.dart';
import '../../../providers/safety_circle_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_bottom_navigation.dart';
import '../../components/main_tabs.dart';
import '../../components/notification_bell.dart';

class MapScreen extends StatefulWidget {
  const MapScreen({super.key});

  @override
  State<MapScreen> createState() => _MapScreenState();
}

class _MapScreenState extends State<MapScreen> {
  static final Point _vietnamCenter = Point(
    coordinates: Position(108.2772, 14.0583),
  );
  static const double _sharedLocationFocusZoom = 16.0;

  final TextEditingController _searchController = TextEditingController();
  late final CameraViewportState _initialViewport = _cameraViewport(
    _provider?.lastViewport,
  );
  MapProvider? _provider;
  SosProvider? _sosProvider;
  MapboxMap? _map;
  CircleAnnotationManager? _searchMarkerManager;
  CircleAnnotationManager? _checkpointMarkerManager;
  CircleAnnotationManager? _sosPulseManager;
  PointAnnotationManager? _sosIconManager;
  CircleAnnotation? _sosPulseAnnotation;
  Timer? _sosPulseTimer;
  Uint8List? _sosMarkerImage;
  DateTime? _sosPulseStartedAt;
  bool _pulseUpdatePending = false;
  Cancelable? _checkpointTapListener;
  final Map<String, CheckpointModel> _checkpointByAnnotationId = {};
  Map<String, _ProjectedCircleLocation> _projectedCircleLocations = const {};
  ui.Size _mapSize = ui.Size.zero;
  String? _selectedCircleKey;
  bool _projectingLocations = false;
  bool _projectionQueued = false;
  bool _cameraReady = false;
  Object? _renderedCircleLocations;
  LocationDetail? _renderedLocation;
  List<CheckpointModel>? _renderedCheckpoints;
  String? _configuredToken;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final provider = context.read<MapProvider>();
    if (!identical(provider, _provider)) {
      _provider?.removeListener(_onProviderChanged);
      _checkpointTapListener?.cancel();
      _provider = provider..addListener(_onProviderChanged);
      _renderedLocation = provider.selectedLocation;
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
    final sosProvider = context.read<SosProvider?>();
    if (!identical(sosProvider, _sosProvider)) {
      _sosProvider?.removeListener(_onSosProviderChanged);
      _sosProvider = sosProvider?..addListener(_onSosProviderChanged);
    }
  }

  @override
  void dispose() {
    _provider?.removeListener(_onProviderChanged);
    _sosProvider?.removeListener(_onSosProviderChanged);
    _checkpointTapListener?.cancel();
    _stopSosPulse();
    _searchController.dispose();
    super.dispose();
  }

  void _onProviderChanged() {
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
        if (_activeSosLocation case final active?) {
          unawaited(_showActiveSosLocation(active, focus: false));
        }
      } else {
        _stopSosPulse();
        unawaited(_clearSosMarkers());
        unawaited(_showLocation(location));
      }
    }
    final checkpoints = _provider?.checkpoints;
    if (!identical(checkpoints, _renderedCheckpoints) && checkpoints != null) {
      _renderedCheckpoints = checkpoints;
      unawaited(_renderCheckpoints(checkpoints));
    }
  }

  void _onSosProviderChanged() {
    if (mounted) setState(() {});
    if (_provider?.selectedLocation != null) return;
    final active = _activeSosLocation;
    if (active == null) {
      _stopSosPulse();
      unawaited(_clearSosMarkers());
    } else {
      unawaited(_showActiveSosLocation(active));
    }
  }

  LocationDetail? get _activeSosLocation {
    final provider = _sosProvider;
    final latitude = provider?.activeLatitude;
    final longitude = provider?.activeLongitude;
    if (provider == null ||
        !provider.isSosActive ||
        !provider.isSharingLiveLocation ||
        latitude == null ||
        longitude == null) {
      return null;
    }
    return LocationDetail(
      display: 'Vị trí đang được chia sẻ từ SOS',
      name: 'Vị trí SOS trực tiếp',
      address: '',
      street: '',
      ward: '',
      district: '',
      city: '',
      latitude: latitude,
      longitude: longitude,
    );
  }

  void _onMapCreated(MapboxMap map) {
    _map = map;
    _cameraReady = false;
    unawaited(_restoreCamera(map));
    unawaited(_prepareMarkerManager());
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
    final searchManager = await map.annotations.createCircleAnnotationManager();
    final checkpointManager = await map.annotations
        .createCircleAnnotationManager();
    final sosPulseManager = await map.annotations
        .createCircleAnnotationManager();
    final sosIconManager = await map.annotations.createPointAnnotationManager();
    if (!mounted || !identical(map, _map)) return;
    _searchMarkerManager = searchManager;
    _checkpointMarkerManager = checkpointManager;
    _sosPulseManager = sosPulseManager;
    _sosIconManager = sosIconManager;
    await sosIconManager.setIconAllowOverlap(true);
    await sosIconManager.setIconIgnorePlacement(true);
    _checkpointTapListener = checkpointManager.tapEvents(
      onTap: (annotation) {
        final checkpoint = _checkpointByAnnotationId[annotation.id];
        if (checkpoint != null) {
          if (_selectedCircleKey != null && mounted) {
            setState(() => _selectedCircleKey = null);
          }
          _provider?.selectCheckpoint(checkpoint);
        }
      },
    );
    await _renderCheckpoints(_provider?.checkpoints ?? const []);
    final selected = _provider?.selectedLocation;
    if (selected != null) {
      await _showLocation(selected, focus: false);
    } else if (_activeSosLocation case final active?) {
      await _showActiveSosLocation(active, focus: false);
    }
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

  Future<void> _showActiveSosLocation(
    LocationDetail location, {
    bool focus = true,
  }) async {
    final map = _map;
    final pulseManager = _sosPulseManager;
    final iconManager = _sosIconManager;
    if (map == null || pulseManager == null || iconManager == null) return;

    _stopSosPulse();
    await _clearSosMarkers();
    final point = Point(
      coordinates: Position(location.longitude, location.latitude),
    );
    _sosPulseAnnotation = await pulseManager.create(
      CircleAnnotationOptions(
        geometry: point,
        circleColor: 0xFFEF4444,
        circleOpacity: .38,
        circleRadius: 28,
        circleStrokeColor: 0xFFDC2626,
        circleStrokeOpacity: .48,
        circleStrokeWidth: 2,
      ),
    );
    await iconManager.create(
      PointAnnotationOptions(
        geometry: point,
        image: await _createSosMarkerImage(),
        iconAnchor: IconAnchor.CENTER,
        iconSize: .6,
      ),
    );
    _startSosPulse();
    if (!focus) return;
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
    _sosPulseAnnotation = null;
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
    final annotation = _sosPulseAnnotation;
    final manager = _sosPulseManager;
    final startedAt = _sosPulseStartedAt;
    if (!mounted ||
        annotation == null ||
        manager == null ||
        startedAt == null ||
        _pulseUpdatePending) {
      return;
    }
    _pulseUpdatePending = true;
    final elapsed = DateTime.now().difference(startedAt).inMilliseconds;
    final progress = (elapsed % 1500) / 1500;
    annotation
      ..circleRadius = 28 + (progress * 22)
      ..circleOpacity = .38 * (1 - progress)
      ..circleStrokeOpacity = .48 * (1 - progress);
    try {
      await manager.update(annotation);
    } catch (_) {
      if (identical(annotation, _sosPulseAnnotation)) _stopSosPulse();
    } finally {
      _pulseUpdatePending = false;
    }
  }

  Future<Uint8List> _createSosMarkerImage() async {
    final cached = _sosMarkerImage;
    if (cached != null) return cached;

    const size = 96.0;
    const center = Offset(size / 2, size / 2);
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder);
    canvas.drawCircle(
      center.translate(0, 3),
      38,
      Paint()
        ..color = const Color(0x55000000)
        ..maskFilter = const ui.MaskFilter.blur(ui.BlurStyle.normal, 5),
    );
    canvas.drawCircle(center, 37, Paint()..color = Colors.white);
    canvas.drawCircle(center, 32, Paint()..color = const Color(0xFFDC2626));
    canvas.drawCircle(
      center,
      29,
      Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 1.5
        ..color = const Color(0xFFFFA3A3),
    );
    final textPainter = TextPainter(
      text: const TextSpan(
        text: 'CỨU',
        style: TextStyle(
          color: Colors.white,
          fontSize: 19,
          fontWeight: FontWeight.w900,
          letterSpacing: .4,
        ),
      ),
      textDirection: TextDirection.ltr,
      maxLines: 1,
    )..layout();
    textPainter.paint(
      canvas,
      center - Offset(textPainter.width / 2, textPainter.height / 2),
    );
    final picture = recorder.endRecording();
    final image = await picture.toImage(size.toInt(), size.toInt());
    final bytes = await image.toByteData(format: ui.ImageByteFormat.png);
    image.dispose();
    picture.dispose();
    if (bytes == null) {
      throw StateError('Không thể tạo biểu tượng vị trí SOS.');
    }
    return _sosMarkerImage = bytes.buffer.asUint8List();
  }

  Future<void> _renderCheckpoints(List<CheckpointModel> checkpoints) async {
    final manager = _checkpointMarkerManager;
    if (manager == null) return;
    await manager.deleteAll();
    _checkpointByAnnotationId.clear();
    for (final checkpoint in checkpoints) {
      final annotation = await manager.create(
        CircleAnnotationOptions(
          geometry: Point(
            coordinates: Position(checkpoint.longitude, checkpoint.latitude),
          ),
          circleColor: _riskColor(checkpoint.riskLevel),
          circleRadius: 9,
          circleStrokeColor: 0xFFFFFFFF,
          circleStrokeWidth: 3,
        ),
      );
      _checkpointByAnnotationId[annotation.id] = checkpoint;
    }
  }

  static int _riskColor(String riskLevel) => switch (riskLevel) {
    'critical' => 0xFFB42318,
    'high' => 0xFFD92D20,
    'medium' => 0xFFF79009,
    'low' => 0xFF039855,
    _ => 0xFF667085,
  };

  Future<void> _clearSearch() async {
    _searchController.clear();
    _provider?.clearSelection();
    await _searchMarkerManager?.deleteAll();
    if (_activeSosLocation case final active?) {
      await _showActiveSosLocation(active);
      return;
    }
    await _map?.flyTo(
      CameraOptions(center: _vietnamCenter, zoom: 4.6),
      MapAnimationOptions(duration: 700),
    );
  }

  void _search([String? value]) {
    FocusScope.of(context).unfocus();
    unawaited(_provider?.search(value ?? _searchController.text));
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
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
        actions: const [NotificationBell()],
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
              final selectedCircle = circleLocations
                  .where((location) => location.key == _selectedCircleKey)
                  .firstOrNull;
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
                          avatarUrl: _avatarUrlFor(location, circles),
                          fresh: DateTime.now().isBefore(location.freshUntil),
                          edge: projected.isEdge,
                          onTap: () => _focusCircleLocation(location),
                        ),
                      ),
                  Positioned(
                    top: 12,
                    left: 12,
                    right: 12,
                    child: _buildSearch(provider),
                  ),
                  Positioned(
                    top: 82,
                    right: 12,
                    child: Card(
                      child: Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          const Padding(
                            padding: EdgeInsets.only(left: 12),
                            child: Text('Safety Circle Locations'),
                          ),
                          Switch(
                            value: provider.circleLocationsEnabled,
                            onChanged: (enabled) {
                              if (enabled) unawaited(circles.load());
                              unawaited(
                                provider.setCircleLocationsEnabled(enabled),
                              );
                            },
                          ),
                        ],
                      ),
                    ),
                  ),
                  if (provider.circleLocationsError != null)
                    Positioned(
                      top: 140,
                      left: 12,
                      right: 12,
                      child: _MessageCard(
                        message: provider.circleLocationsError!,
                        isError: true,
                      ),
                    ),
                  if (provider.suggestions.isNotEmpty)
                    Positioned(
                      top: 145,
                      left: 12,
                      right: 12,
                      child: _SearchResults(
                        suggestions: provider.suggestions,
                        onSelected: provider.selectLocation,
                      ),
                    ),
                  if (provider.searchError case final error?)
                    Positioned(
                      top: 145,
                      left: 12,
                      right: 12,
                      child: _MessageCard(message: error, isError: true),
                    )
                  else if (provider.searchStatus == MapSearchStatus.success &&
                      provider.suggestions.isEmpty &&
                      provider.selectedLocation == null)
                    const Positioned(
                      top: 145,
                      left: 12,
                      right: 12,
                      child: _MessageCard(message: 'No matching places found.'),
                    ),
                  if (provider.selectedLocation case final location?)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: _LocationPopup(
                        location: location,
                        onClose: _clearSearch,
                      ),
                    ),
                  if (provider.selectedCheckpoint case final checkpoint?)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: _CheckpointPopup(
                        checkpoint: checkpoint,
                        onClose: provider.closeCheckpointDetails,
                      ),
                    )
                  else if (selectedCircle != null)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: Card(
                        elevation: 7,
                        child: ListTile(
                          leading: const Icon(Icons.location_on),
                          title: Text(
                            selectedCircle.name.isEmpty
                                ? 'Safety Circle member'
                                : selectedCircle.name,
                          ),
                          subtitle: Text(
                            '${selectedCircle.latitude.toStringAsFixed(6)}, '
                            '${selectedCircle.longitude.toStringAsFixed(6)}\n'
                            'Updated ${selectedCircle.capturedAt.toLocal()}',
                          ),
                          isThreeLine: true,
                          trailing: IconButton(
                            tooltip: 'Close member location',
                            onPressed: () {
                              setState(() => _selectedCircleKey = null);
                              _queueLocationProjection();
                            },
                            icon: const Icon(Icons.close),
                          ),
                        ),
                      ),
                    )
                  else if (_activeSosLocation case final active?)
                    Positioned(
                      left: 12,
                      right: 12,
                      bottom: 12,
                      child: _SosLocationCard(location: active),
                    ),
                ],
              );
            },
          );
        },
      ),
      floatingActionButton: Consumer<MapProvider>(
        builder: (context, provider, _) => FloatingActionButton.extended(
          onPressed:
              provider.viewStatus == MapViewStatus.ready &&
                  !provider.isCreatingCheckpoint
              ? () => _showCreateCheckpointDialog(provider)
              : null,
          icon: provider.isCreatingCheckpoint
              ? const SizedBox.square(
                  dimension: 18,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : const Icon(Icons.add_location_alt_outlined),
          label: const Text('Add checkpoint'),
        ),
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
      onLongTapListener: (gesture) {
        if (gesture.gestureState != GestureState.ended) return;
        final coordinate = gesture.point.coordinates;
        unawaited(
          _showCreateCheckpointDialog(
            provider,
            latitude: coordinate.lat.toDouble(),
            longitude: coordinate.lng.toDouble(),
          ),
        );
      },
      onCameraChangeListener: _onCameraChanged,
      onMapIdleListener: (_) => _queueLocationProjection(),
    );
  }

  Widget _buildSearch(MapProvider provider) {
    return Material(
      elevation: 4,
      borderRadius: BorderRadius.circular(16),
      color: Colors.white,
      child: TextField(
        key: const ValueKey('map-search-field'),
        controller: _searchController,
        enabled:
            provider.viewStatus == MapViewStatus.ready && !provider.isSearching,
        textInputAction: TextInputAction.search,
        onSubmitted: _search,
        decoration: InputDecoration(
          hintText: 'Search locations in Vietnam',
          prefixIcon: const Icon(Icons.search),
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
                        icon: const Icon(Icons.close),
                      ),
                    IconButton(
                      tooltip: 'Search',
                      onPressed: _search,
                      icon: const Icon(Icons.search),
                    ),
                  ],
                ),
          border: InputBorder.none,
          contentPadding: const EdgeInsets.symmetric(vertical: 16),
        ),
        onChanged: (_) => setState(() {}),
      ),
    );
  }

  Future<void> _showCreateCheckpointDialog(
    MapProvider provider, {
    double? latitude,
    double? longitude,
  }) async {
    final nameController = TextEditingController();
    final descriptionController = TextEditingController();
    var riskLevel = 'unknown';
    final submitted = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => StatefulBuilder(
        builder: (context, setDialogState) => AlertDialog(
          title: const Text('Create checkpoint'),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Text(
                  'The selected point must be within 200 metres of your current GPS location. You will take a live photo after continuing.',
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: nameController,
                  maxLength: 150,
                  decoration: const InputDecoration(labelText: 'Name'),
                ),
                TextField(
                  controller: descriptionController,
                  maxLength: 2000,
                  maxLines: 3,
                  decoration: const InputDecoration(labelText: 'Description'),
                ),
                DropdownButtonFormField<String>(
                  initialValue: riskLevel,
                  decoration: const InputDecoration(labelText: 'Risk level'),
                  items: const [
                    DropdownMenuItem(value: 'unknown', child: Text('Unknown')),
                    DropdownMenuItem(value: 'low', child: Text('Low')),
                    DropdownMenuItem(value: 'medium', child: Text('Medium')),
                    DropdownMenuItem(value: 'high', child: Text('High')),
                    DropdownMenuItem(
                      value: 'critical',
                      child: Text('Critical'),
                    ),
                  ],
                  onChanged: (value) =>
                      setDialogState(() => riskLevel = value ?? 'unknown'),
                ),
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(dialogContext, false),
              child: const Text('Cancel'),
            ),
            FilledButton.icon(
              onPressed: () {
                if (nameController.text.trim().isEmpty) return;
                Navigator.pop(dialogContext, true);
              },
              icon: const Icon(Icons.camera_alt_outlined),
              label: const Text('Use GPS & take photo'),
            ),
          ],
        ),
      ),
    );
    if (submitted != true || !mounted) return;
    final created = await provider.createCheckpoint(
      name: nameController.text,
      description: descriptionController.text,
      riskLevel: riskLevel,
      latitude: latitude,
      longitude: longitude,
    );
    nameController.dispose();
    descriptionController.dispose();
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          created
              ? 'Checkpoint submitted and waiting for moderator approval.'
              : provider.viewError ?? 'Unable to create checkpoint.',
        ),
      ),
    );
  }
}

class _CheckpointPopup extends StatelessWidget {
  const _CheckpointPopup({required this.checkpoint, required this.onClose});

  final CheckpointModel checkpoint;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    final imageUrl = checkpoint.imageUrl;
    final resolvedImageUrl = imageUrl == null
        ? null
        : imageUrl.startsWith('http')
        ? imageUrl
        : '${ApiConfig.baseUrl}$imageUrl';
    return Card(
      elevation: 7,
      margin: EdgeInsets.zero,
      clipBehavior: Clip.antiAlias,
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxHeight: 360),
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  const Icon(Icons.health_and_safety_outlined),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      checkpoint.name,
                      style: Theme.of(context).textTheme.titleMedium?.copyWith(
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                  IconButton(onPressed: onClose, icon: const Icon(Icons.close)),
                ],
              ),
              if (resolvedImageUrl != null) ...[
                const SizedBox(height: 8),
                ClipRRect(
                  borderRadius: BorderRadius.circular(10),
                  child: Image.network(
                    resolvedImageUrl,
                    height: 130,
                    width: double.infinity,
                    fit: BoxFit.cover,
                    errorBuilder: (_, _, _) => const SizedBox.shrink(),
                  ),
                ),
              ],
              if (checkpoint.description?.isNotEmpty == true) ...[
                const SizedBox(height: 10),
                Text(checkpoint.description!),
              ],
              const SizedBox(height: 10),
              Text('Risk: ${checkpoint.riskLevel.toUpperCase()}'),
              Text(
                'Coordinates: ${checkpoint.latitude.toStringAsFixed(6)}, ${checkpoint.longitude.toStringAsFixed(6)}',
              ),
              if (checkpoint.createdBy?.isNotEmpty == true)
                Text('Created by: ${checkpoint.createdBy}'),
            ],
          ),
        ),
      ),
    );
  }
}

class _ProjectedCircleLocation {
  const _ProjectedCircleLocation(this.position, this.isEdge);

  final Offset position;
  final bool isEdge;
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
  const _LocationPopup({required this.location, required this.onClose});

  final LocationDetail location;
  final VoidCallback onClose;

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

    return Card(
      elevation: 7,
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 12, 8, 14),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Padding(
                  padding: EdgeInsets.only(top: 3, right: 10),
                  child: Icon(Icons.location_on, color: Color(0xFF8A2D1D)),
                ),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        location.name.isEmpty
                            ? 'Selected location'
                            : location.name,
                        style: Theme.of(context).textTheme.titleMedium
                            ?.copyWith(fontWeight: FontWeight.w700),
                      ),
                      if (location.display.isNotEmpty) ...[
                        const SizedBox(height: 3),
                        Text(
                          location.display,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                      ],
                    ],
                  ),
                ),
                IconButton(
                  tooltip: 'Close location details',
                  onPressed: onClose,
                  icon: const Icon(Icons.close),
                ),
              ],
            ),
            const Divider(),
            ...rows.map(
              (row) => Padding(
                padding: const EdgeInsets.only(top: 4, right: 8),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    SizedBox(
                      width: 108,
                      child: Text(
                        row.$1,
                        style: const TextStyle(fontWeight: FontWeight.w600),
                      ),
                    ),
                    Expanded(child: Text(row.$2)),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _SosLocationCard extends StatelessWidget {
  const _SosLocationCard({required this.location});

  final LocationDetail location;

  @override
  Widget build(BuildContext context) {
    return Card(
      key: const ValueKey('active-sos-location-card'),
      elevation: 7,
      margin: EdgeInsets.zero,
      color: const Color(0xFFFFF1F2),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          children: [
            Container(
              width: 44,
              height: 44,
              decoration: const BoxDecoration(
                color: Color(0xFFFEE2E2),
                shape: BoxShape.circle,
              ),
              child: const Icon(
                Icons.emergency_share_rounded,
                color: Color(0xFFDC2626),
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Đang chia sẻ vị trí SOS',
                    style: TextStyle(
                      color: Color(0xFF991B1B),
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  const SizedBox(height: 3),
                  Text(
                    '${location.latitude.toStringAsFixed(6)}, '
                    '${location.longitude.toStringAsFixed(6)}',
                    style: const TextStyle(color: Color(0xFF7F1D1D)),
                  ),
                ],
              ),
            ),
            const _LiveIndicator(),
          ],
        ),
      ),
    );
  }
}

class _LiveIndicator extends StatelessWidget {
  const _LiveIndicator();

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
      decoration: BoxDecoration(
        color: const Color(0xFFDC2626),
        borderRadius: BorderRadius.circular(20),
      ),
      child: const Text(
        'LIVE',
        style: TextStyle(
          color: Colors.white,
          fontSize: 10,
          fontWeight: FontWeight.w900,
          letterSpacing: .7,
        ),
      ),
    );
  }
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
