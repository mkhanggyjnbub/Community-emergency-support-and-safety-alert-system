import 'dart:math' as math;

import 'package:flutter/foundation.dart';

import '../data/repositories/location_repository.dart';
import '../data/repositories/map_repository.dart';
import '../models/app_failure.dart';
import '../models/checkpoint_model.dart';
import '../models/location_model.dart';
import '../services/checkpoint_photo_service.dart';
import '../utils/uuid_v7.dart';

enum MapViewStatus { idle, loading, ready, error }

enum MapSearchStatus { idle, loading, success, error }

class MapProvider extends ChangeNotifier {
  MapProvider(
    this._repository, {
    LocationRepository? locationRepository,
    CheckpointPhotoService? photoService,
  }) : _locationRepository = locationRepository ?? DeviceLocationRepository(),
       _photoService = photoService ?? CheckpointPhotoService();

  final MapRepository _repository;
  final LocationRepository _locationRepository;
  final CheckpointPhotoService _photoService;

  MapViewStatus _viewStatus = MapViewStatus.idle;
  MapSearchStatus _searchStatus = MapSearchStatus.idle;
  MapConfiguration? _configuration;
  List<LocationSuggestion> _suggestions = const [];
  LocationDetail? _selectedLocation;
  List<CheckpointModel> _checkpoints = const [];
  CheckpointModel? _selectedCheckpoint;
  bool _isCreatingCheckpoint = false;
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
  List<CheckpointModel> get checkpoints => _checkpoints;
  CheckpointModel? get selectedCheckpoint => _selectedCheckpoint;
  bool get isCreatingCheckpoint => _isCreatingCheckpoint;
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
      final results = await Future.wait<Object>([
        _repository.getConfiguration(),
        _repository.getCheckpoints(),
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
      _checkpoints = results[1] as List<CheckpointModel>;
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
    _selectedCheckpoint = null;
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
    _selectedCheckpoint = null;
    _searchError = null;
    _searchStatus = MapSearchStatus.idle;
    _notify();
  }

  void selectCheckpoint(CheckpointModel checkpoint) {
    _selectedLocation = null;
    _selectedCheckpoint = checkpoint;
    _notify();
  }

  void closeCheckpointDetails() {
    _selectedCheckpoint = null;
    _notify();
  }

  Future<bool> createCheckpoint({
    required String name,
    required String description,
    required String riskLevel,
    double? latitude,
    double? longitude,
  }) async {
    if (_isCreatingCheckpoint) return false;
    _isCreatingCheckpoint = true;
    _viewError = null;
    _notify();
    try {
      final current = await _locationRepository.getCurrentPositionOrNull(
        timeout: const Duration(seconds: 10),
      );
      if (current == null) {
        throw const AppFailure(
          FailureKind.validation,
          'Turn on location and grant location permission to create a checkpoint.',
        );
      }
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
        ),
      );
      if (_disposed) return false;
      // User submissions stay pending and are intentionally not rendered until approved.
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
    final a = (math.pow(math.sin(latitudeDelta / 2), 2) +
            math.cos(firstLatitudeRadians) *
                math.cos(secondLatitudeRadians) *
                math.pow(math.sin(longitudeDelta / 2), 2))
        .toDouble();
    return earthRadiusMeters *
        2 *
        math.atan2(math.sqrt(a), math.sqrt(1 - a));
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
