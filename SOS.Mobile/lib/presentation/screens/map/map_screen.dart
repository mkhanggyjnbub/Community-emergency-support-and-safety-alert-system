import 'dart:async';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:mapbox_maps_flutter/mapbox_maps_flutter.dart';
import 'package:provider/provider.dart';

import '../../../models/location_model.dart';
import '../../../providers/map_provider.dart';
import '../../../providers/sos_provider.dart';
import '../../components/main_bottom_navigation.dart';

class MapScreen extends StatefulWidget {
  const MapScreen({super.key});

  @override
  State<MapScreen> createState() => _MapScreenState();
}

class _MapScreenState extends State<MapScreen> {
  static final Point _vietnamCenter = Point(
    coordinates: Position(108.2772, 14.0583),
  );

  final TextEditingController _searchController = TextEditingController();
  MapProvider? _provider;
  SosProvider? _sosProvider;
  MapboxMap? _map;
  CircleAnnotationManager? _locationMarkerManager;
  CircleAnnotationManager? _sosPulseManager;
  PointAnnotationManager? _sosIconManager;
  CircleAnnotation? _sosPulseAnnotation;
  Timer? _sosPulseTimer;
  Uint8List? _sosMarkerImage;
  DateTime? _sosPulseStartedAt;
  bool _pulseUpdatePending = false;
  LocationDetail? _renderedLocation;
  String? _configuredToken;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final provider = context.read<MapProvider>();
    if (!identical(provider, _provider)) {
      _provider?.removeListener(_onProviderChanged);
      _provider = provider..addListener(_onProviderChanged);
    }
    final sosProvider = context.read<SosProvider?>();
    if (!identical(sosProvider, _sosProvider)) {
      _sosProvider?.removeListener(_onSosProviderChanged);
      _sosProvider = sosProvider?..addListener(_onSosProviderChanged);
    }
    if (provider.viewStatus == MapViewStatus.idle) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) unawaited(provider.initialize());
      });
    }
  }

  @override
  void dispose() {
    _provider?.removeListener(_onProviderChanged);
    _sosProvider?.removeListener(_onSosProviderChanged);
    _stopSosPulse();
    _searchController.dispose();
    super.dispose();
  }

  void _onProviderChanged() {
    _renderResolvedLocation();
  }

  void _onSosProviderChanged() {
    if (mounted) setState(() {});
    _renderResolvedLocation();
  }

  void _renderResolvedLocation() {
    final selectedLocation = _provider?.selectedLocation;
    final activeSosLocation = _activeSosLocation;
    final location = selectedLocation ?? activeSosLocation;
    if (_sameLocation(location, _renderedLocation)) return;
    _renderedLocation = location;
    if (location == null) {
      _stopSosPulse();
      unawaited(_clearMarkers());
    } else {
      unawaited(_showLocation(location, isActiveSos: selectedLocation == null));
    }
  }

  bool _sameLocation(LocationDetail? first, LocationDetail? second) {
    if (first == null || second == null) return first == second;
    return first.latitude == second.latitude &&
        first.longitude == second.longitude &&
        first.name == second.name;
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
    unawaited(_prepareMarkerManagers());
  }

  Future<void> _prepareMarkerManagers() async {
    final map = _map;
    if (map == null) return;
    final locationManager = await map.annotations
        .createCircleAnnotationManager();
    final pulseManager = await map.annotations.createCircleAnnotationManager();
    final iconManager = await map.annotations.createPointAnnotationManager();
    if (!mounted || !identical(map, _map)) return;
    _locationMarkerManager = locationManager;
    _sosPulseManager = pulseManager;
    _sosIconManager = iconManager;
    await iconManager.setIconAllowOverlap(true);
    await iconManager.setIconIgnorePlacement(true);
    final selectedLocation = _provider?.selectedLocation;
    final location = selectedLocation ?? _activeSosLocation;
    if (location != null) {
      await _showLocation(location, isActiveSos: selectedLocation == null);
    }
  }

  Future<void> _showLocation(
    LocationDetail location, {
    required bool isActiveSos,
  }) async {
    final map = _map;
    final locationManager = _locationMarkerManager;
    final pulseManager = _sosPulseManager;
    final iconManager = _sosIconManager;
    if (map == null ||
        locationManager == null ||
        pulseManager == null ||
        iconManager == null) {
      return;
    }

    _stopSosPulse();
    await _clearMarkers();
    final point = Point(
      coordinates: Position(location.longitude, location.latitude),
    );
    if (isActiveSos) {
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
    } else {
      await locationManager.create(
        CircleAnnotationOptions(
          geometry: point,
          circleColor: 0xFF8A2D1D,
          circleRadius: 9,
          circleStrokeColor: 0xFFFFFFFF,
          circleStrokeWidth: 3,
        ),
      );
    }
    await map.flyTo(
      CameraOptions(
        center: point,
        zoom: 15,
        padding: MbxEdgeInsets(top: 150, left: 24, bottom: 230, right: 24),
      ),
      MapAnimationOptions(duration: 900),
    );
  }

  Future<void> _clearMarkers() async {
    await Future.wait([
      if (_locationMarkerManager case final manager?) manager.deleteAll(),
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

  Future<void> _clearSearch() async {
    _searchController.clear();
    final hasActiveSosLocation = _activeSosLocation != null;
    _provider?.clearSelection();
    if (hasActiveSosLocation) return;
    _stopSosPulse();
    await _clearMarkers();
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
      appBar: AppBar(title: const Text('Map')),
      body: Consumer<MapProvider>(
        builder: (context, provider, _) {
          final activeSosLocation = _activeSosLocation;
          return Stack(
            children: [
              Positioned.fill(child: _buildMap(provider)),
              Positioned(
                top: 12,
                left: 12,
                right: 12,
                child: _buildSearch(provider),
              ),
              if (provider.suggestions.isNotEmpty)
                Positioned(
                  top: 78,
                  left: 12,
                  right: 12,
                  child: _SearchResults(
                    suggestions: provider.suggestions,
                    onSelected: provider.selectLocation,
                  ),
                ),
              if (provider.searchError case final error?)
                Positioned(
                  top: 78,
                  left: 12,
                  right: 12,
                  child: _MessageCard(message: error, isError: true),
                )
              else if (provider.searchStatus == MapSearchStatus.success &&
                  provider.suggestions.isEmpty &&
                  provider.selectedLocation == null)
                const Positioned(
                  top: 78,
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
                )
              else if (activeSosLocation != null)
                Positioned(
                  left: 12,
                  right: 12,
                  bottom: 12,
                  child: _SosLocationCard(location: activeSosLocation),
                ),
            ],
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
      viewport: CameraViewportState(center: _vietnamCenter, zoom: 4.6),
      onMapCreated: _onMapCreated,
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
