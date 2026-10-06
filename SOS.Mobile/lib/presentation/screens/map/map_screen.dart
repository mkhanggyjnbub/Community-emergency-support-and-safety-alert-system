import 'dart:async';

import 'package:flutter/material.dart';
import 'package:mapbox_maps_flutter/mapbox_maps_flutter.dart';
import 'package:provider/provider.dart';

import '../../../config/api_config.dart';
import '../../../models/checkpoint_model.dart';
import '../../../models/location_model.dart';
import '../../../providers/map_provider.dart';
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
  MapboxMap? _map;
  CircleAnnotationManager? _searchMarkerManager;
  CircleAnnotationManager? _checkpointMarkerManager;
  Cancelable? _checkpointTapListener;
  final Map<String, CheckpointModel> _checkpointByAnnotationId = {};
  LocationDetail? _renderedLocation;
  List<CheckpointModel>? _renderedCheckpoints;
  String? _configuredToken;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final provider = context.read<MapProvider>();
    if (identical(provider, _provider)) return;

    _provider?.removeListener(_onProviderChanged);
    _checkpointTapListener?.cancel();
    _provider = provider..addListener(_onProviderChanged);
    if (provider.viewStatus == MapViewStatus.idle) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) unawaited(provider.initialize());
      });
    }
  }

  @override
  void dispose() {
    _provider?.removeListener(_onProviderChanged);
    _checkpointTapListener?.cancel();
    _searchController.dispose();
    super.dispose();
  }

  void _onProviderChanged() {
    final location = _provider?.selectedLocation;
    if (!identical(location, _renderedLocation)) {
      _renderedLocation = location;
      if (location == null) {
        unawaited(_searchMarkerManager?.deleteAll());
      } else {
        unawaited(_showLocation(location));
      }
    }
    final checkpoints = _provider?.checkpoints;
    if (!identical(checkpoints, _renderedCheckpoints) && checkpoints != null) {
      _renderedCheckpoints = checkpoints;
      unawaited(_renderCheckpoints(checkpoints));
    }
  }

  void _onMapCreated(MapboxMap map) {
    _map = map;
    unawaited(_prepareMarkerManager());
  }

  Future<void> _prepareMarkerManager() async {
    final map = _map;
    if (map == null) return;
    final searchManager = await map.annotations.createCircleAnnotationManager();
    final checkpointManager = await map.annotations.createCircleAnnotationManager();
    if (!mounted || !identical(map, _map)) return;
    _searchMarkerManager = searchManager;
    _checkpointMarkerManager = checkpointManager;
    _checkpointTapListener = checkpointManager.tapEvents(
      onTap: (annotation) {
        final checkpoint = _checkpointByAnnotationId[annotation.id];
        if (checkpoint != null) _provider?.selectCheckpoint(checkpoint);
      },
    );
    await _renderCheckpoints(_provider?.checkpoints ?? const []);
    final selected = _provider?.selectedLocation;
    if (selected != null) await _showLocation(selected);
  }

  Future<void> _showLocation(LocationDetail location) async {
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
                ),
            ],
          );
        },
      ),
      floatingActionButton: Consumer<MapProvider>(
        builder: (context, provider, _) => FloatingActionButton.extended(
          onPressed: provider.viewStatus == MapViewStatus.ready &&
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
      viewport: CameraViewportState(center: _vietnamCenter, zoom: 4.6),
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
                    DropdownMenuItem(value: 'critical', child: Text('Critical')),
                  ],
                  onChanged: (value) => setDialogState(
                    () => riskLevel = value ?? 'unknown',
                  ),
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
