import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/map_repository.dart';
import '../data/repositories/safety_circle_repository.dart';
import '../models/app_failure.dart';
import '../models/location_model.dart';
import '../models/safety_circle_model.dart';
import '../services/signalr_service.dart';

enum MapViewStatus { idle, loading, ready, error }

enum MapSearchStatus { idle, loading, success, error }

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
  MapProvider(this._repository, {SafetyCircleRepository? safetyCircles,
    SignalRService? realtime}) : _safetyCircles = safetyCircles, _realtime = realtime;

  final MapRepository _repository;
  final SafetyCircleRepository? _safetyCircles;
  final SignalRService? _realtime;
  MapViewport? lastViewport;

  void rememberViewport(MapViewport viewport) => lastViewport = viewport;

  void clearViewport() => lastViewport = null;

  Timer? _circleRefresh;
  bool _circleRefreshInFlight = false;
  int _circleRefreshRevision = 0;
  bool _circleHandlersAdded = false;
  bool circleLocationsEnabled = false;
  String? circleLocationsError;
  List<CircleLiveLocation> circleLocations = const [];

  Future<void> setCircleLocationsEnabled(bool enabled) async {
    if (circleLocationsEnabled != enabled) _circleRefreshRevision++;
    circleLocationsEnabled = enabled;
    circleLocationsError = null;
    if (!enabled) {
      _circleRefresh?.cancel();
      circleLocations = const [];
      _notify();
      await _realtime?.disconnect();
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
      try { await realtime.connect(); }
      catch (_) { circleLocationsError = 'Live updates are unavailable; refreshing locations periodically.'; _notify(); }
      if (!circleLocationsEnabled || _disposed) {
        await realtime.disconnect();
        return;
      }
    }
    _circleRefresh?.cancel();
    _circleRefresh = Timer.periodic(const Duration(seconds: 30), (_) {
      unawaited(refreshCircleLocations());
    });
  }

  Future<void> refreshCircleLocations() async {
    if (!circleLocationsEnabled || _safetyCircles == null ||
        _circleRefreshInFlight) return;
    _circleRefreshInFlight = true;
    final revision = _circleRefreshRevision;
    try {
      final locations = await _safetyCircles.getLiveLocations();
      if (!circleLocationsEnabled || _disposed ||
          revision != _circleRefreshRevision) return;
      circleLocations = locations;
      circleLocationsError = null;
      _notify();
    } catch (_) {
      if (!circleLocationsEnabled || _disposed ||
          revision != _circleRefreshRevision) return;
      circleLocationsError = 'Unable to update shared locations.';
      _notify();
    } finally {
      _circleRefreshInFlight = false;
    }
  }

  void _upsertCircleLocation(List<Object?>? arguments) {
    if (!circleLocationsEnabled || arguments == null || arguments.isEmpty) return;
    try {
      final location = CircleLiveLocation.fromJson(
        Map<String, dynamic>.from(arguments.first as Map));
      circleLocations = [
        ...circleLocations.where((item) => item.key != location.key), location,
      ];
      _notify();
    } catch (_) { unawaited(refreshCircleLocations()); }
  }

  void _removeCircleLocation(List<Object?>? arguments) {
    if (!circleLocationsEnabled || arguments == null || arguments.isEmpty) return;
    final value = Map<String, dynamic>.from(arguments.first as Map);
    final key = '${value['circleId']}:${value['userId']}';
    circleLocations = circleLocations.where((item) => item.key != key).toList();
    _notify();
  }

  void _removeCircleAccess(List<Object?>? arguments) {
    if (!circleLocationsEnabled || arguments == null || arguments.isEmpty) return;
    final value = Map<String, dynamic>.from(arguments.first as Map);
    circleLocations = circleLocations.where((item) => item.circleId != value['circleId']).toList();
    _notify();
  }

  MapViewStatus _viewStatus = MapViewStatus.idle;
  MapSearchStatus _searchStatus = MapSearchStatus.idle;
  MapConfiguration? _configuration;
  List<LocationSuggestion> _suggestions = const [];
  LocationDetail? _selectedLocation;
  String? _viewError;
  String? _searchError;
  int _searchRequestId = 0;
  int _detailRequestId = 0;
  bool _disposed = false;

  MapViewStatus get viewStatus => _viewStatus;
  MapSearchStatus get searchStatus => _searchStatus;
  MapConfiguration? get configuration => _configuration;
  List<LocationSuggestion> get suggestions => _suggestions;
  LocationDetail? get selectedLocation => _selectedLocation;
  String? get viewError => _viewError;
  String? get searchError => _searchError;
  bool get isSearching => _searchStatus == MapSearchStatus.loading;

  Future<void> initialize() async {
    if (_viewStatus == MapViewStatus.loading ||
        _viewStatus == MapViewStatus.ready) {
      return;
    }

    _viewStatus = MapViewStatus.loading;
    _viewError = null;
    _notify();
    try {
      final configuration = await _repository.getConfiguration();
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
      _viewStatus = MapViewStatus.ready;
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

  Future<void> search(String query) async {
    if (_searchStatus == MapSearchStatus.loading) return;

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
      _suggestions = const [];
      _searchStatus = MapSearchStatus.success;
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
    _searchRequestId++;
    _detailRequestId++;
    _suggestions = const [];
    _selectedLocation = null;
    _searchError = null;
    _searchStatus = MapSearchStatus.idle;
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    _circleRefresh?.cancel();
    unawaited(_realtime?.disconnect() ?? Future<void>.value());
    super.dispose();
  }
}
