import 'package:flutter/foundation.dart';

import '../data/repositories/map_repository.dart';
import '../models/app_failure.dart';
import '../models/location_model.dart';

enum MapViewStatus { idle, loading, ready, error }

enum MapSearchStatus { idle, loading, success, error }

class MapProvider extends ChangeNotifier {
  MapProvider(this._repository);

  final MapRepository _repository;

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
    super.dispose();
  }
}
