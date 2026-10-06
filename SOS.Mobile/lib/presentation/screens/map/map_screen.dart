import 'dart:async';
import 'dart:math' as math;
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:mapbox_maps_flutter/mapbox_maps_flutter.dart';
import 'package:provider/provider.dart';

import '../../../models/location_model.dart';
import '../../../models/safety_circle_model.dart';
import '../../../providers/map_provider.dart';
import '../../../providers/safety_circle_provider.dart';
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
  MapboxMap? _map;
  CircleAnnotationManager? _markerManager;
  Map<String, _ProjectedCircleLocation> _projectedCircleLocations = const {};
  ui.Size _mapSize = ui.Size.zero;
  String? _selectedCircleKey;
  bool _projectingLocations = false;
  bool _projectionQueued = false;
  bool _cameraReady = false;
  Object? _renderedCircleLocations;
  LocationDetail? _renderedLocation;
  String? _configuredToken;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final provider = context.read<MapProvider>();
    if (identical(provider, _provider)) return;

    _provider?.removeListener(_onProviderChanged);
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

  @override
  void dispose() {
    _provider?.removeListener(_onProviderChanged);
    _searchController.dispose();
    super.dispose();
  }

  void _onProviderChanged() {
    final circles = _provider?.circleLocations;
    if (!identical(circles, _renderedCircleLocations)) {
      _renderedCircleLocations = circles;
      if (_selectedCircleKey != null &&
          !(circles ?? const <CircleLiveLocation>[])
              .any((item) => item.key == _selectedCircleKey)) {
        _selectedCircleKey = null;
      }
    }
    _queueLocationProjection();
    final location = _provider?.selectedLocation;
    if (identical(location, _renderedLocation)) return;
    _renderedLocation = location;
    if (location != null && _selectedCircleKey != null) {
      _selectedCircleKey = null;
    }
    if (location == null) {
      unawaited(_markerManager?.deleteAll());
    } else {
      unawaited(_showLocation(location));
    }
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
            : Point(coordinates: Position(viewport.longitude, viewport.latitude)),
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
      await map.setCamera(CameraOptions(
        center: viewport == null
            ? _vietnamCenter
            : Point(coordinates: Position(viewport.longitude, viewport.latitude)),
        zoom: viewport?.zoom ?? 4.6,
        bearing: viewport?.bearing ?? 0,
        pitch: viewport?.pitch ?? 0,
        padding: MbxEdgeInsets(
          top: viewport?.paddingTop ?? 0,
          left: viewport?.paddingLeft ?? 0,
          bottom: viewport?.paddingBottom ?? 0,
          right: viewport?.paddingRight ?? 0,
        ),
      ));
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
    _provider?.rememberViewport(MapViewport(
      latitude: camera.center.coordinates.lat.toDouble(),
      longitude: camera.center.coordinates.lng.toDouble(),
      zoom: camera.zoom,
      bearing: camera.bearing,
      pitch: camera.pitch,
      paddingTop: camera.padding.top,
      paddingLeft: camera.padding.left,
      paddingBottom: camera.padding.bottom,
      paddingRight: camera.padding.right,
    ));
    _queueLocationProjection();
  }

  Future<void> _focusCircleLocation(CircleLiveLocation location) async {
    setState(() => _selectedCircleKey = location.key);
    _provider?.clearSelection();
    await _map?.flyTo(
      CameraOptions(
        center: Point(coordinates: Position(location.longitude, location.latitude)),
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
    if (map == null || provider == null || !_cameraReady ||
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
    final bottomInset = _selectedCircleKey != null || provider.selectedLocation != null
        ? 165.0 : 55.0;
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
          origin + direction * scale, true,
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
    final manager = await map.annotations.createCircleAnnotationManager();
    if (!mounted || !identical(map, _map)) return;
    _markerManager = manager;
    final selected = _provider?.selectedLocation;
    if (selected != null) await _showLocation(selected, focus: false);
  }

  Future<void> _showLocation(LocationDetail location, {bool focus = true}) async {
    final map = _map;
    final manager = _markerManager;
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

  Future<void> _clearSearch() async {
    _searchController.clear();
    _provider?.clearSelection();
    await _markerManager?.deleteAll();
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
        leading: BackButton(onPressed: () {
          final tabs = MainTabScope.maybeOf(context);
          if (tabs != null) {
            tabs.select(0);
          } else {
            Navigator.maybePop(context);
          }
        }),
        actions: const [NotificationBell()],
      ),
      body: Consumer2<MapProvider, SafetyCircleProvider>(
        builder: (context, provider, circles, _) {
          return LayoutBuilder(builder: (context, constraints) {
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
            final selectedCircle = circleLocations.where(
              (location) => location.key == _selectedCircleKey,
            ).firstOrNull;
            return Stack(
            children: [
              Positioned.fill(child: _buildMap(provider)),
              for (final location in circleLocations)
                if (_projectedCircleLocations[location.key] case final projected?)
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
              Positioned(top: 82, right: 12,
                child: Card(child: Row(mainAxisSize: MainAxisSize.min, children: [
                  const Padding(padding: EdgeInsets.only(left: 12),
                    child: Text('Safety Circle Locations')),
                  Switch(value: provider.circleLocationsEnabled,
                    onChanged: (enabled) {
                      if (enabled) unawaited(circles.load());
                      unawaited(provider.setCircleLocationsEnabled(enabled));
                    }),
                ]))),
              if (provider.circleLocationsError != null)
                Positioned(top: 140, left: 12, right: 12,
                  child: _MessageCard(message: provider.circleLocationsError!, isError: true)),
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
              if (selectedCircle != null)
                Positioned(
                  left: 12, right: 12, bottom: 12,
                  child: Card(
                    elevation: 7,
                    child: ListTile(
                      leading: const Icon(Icons.location_on),
                      title: Text(selectedCircle.name.isEmpty
                          ? 'Safety Circle member' : selectedCircle.name),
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
                ),
            ],
          );
          });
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
    final parts = name.trim().split(RegExp(r'\s+'))
        .where((part) => part.isNotEmpty).toList();
    if (parts.isEmpty) return '?';
    String first(String part) => String.fromCharCode(part.runes.first).toUpperCase();
    return parts.length == 1
        ? first(parts.first)
        : '${first(parts.first)}${first(parts.last)}';
  }

  @override
  Widget build(BuildContext context) {
    final fallback = CircleAvatar(
      backgroundColor: const Color(0xFFD5F5EA),
      child: Text(_initials, style: const TextStyle(
        color: Color(0xFF0F766E), fontWeight: FontWeight.w700,
      )),
    );
    final url = avatarUrl?.trim();
    return Tooltip(
      message: '${edge ? 'Focus' : 'View'} ${name.isEmpty ? 'member' : name}',
      child: Material(
        color: Colors.white,
        elevation: edge ? 5 : 3,
        shape: CircleBorder(side: BorderSide(
          color: fresh ? const Color(0xFF20A879) : const Color(0xFF909A97),
          width: 2,
        )),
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
