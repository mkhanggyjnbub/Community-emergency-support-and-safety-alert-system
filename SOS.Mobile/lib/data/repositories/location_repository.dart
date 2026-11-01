import 'package:geolocator/geolocator.dart';

import '../../models/device_location.dart';
import '../../services/location_service.dart';

abstract interface class LocationRepository {
  Future<DeviceLocation> getCurrentPosition();

  Future<DeviceLocation?> getLastKnownPositionOrNull();

  Future<DeviceLocation?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  });

  Future<DeviceLocation?> getCurrentPositionIfAuthorized({
    Duration timeout = const Duration(seconds: 3),
  });

  Stream<DeviceLocation> watchPosition();
}

class DeviceLocationRepository implements LocationRepository {
  DeviceLocationRepository({LocationService? service})
    : _service = service ?? LocationService();

  final LocationService _service;

  @override
  Future<DeviceLocation> getCurrentPosition() async =>
      _fromPosition(await _service.getCurrentPosition());

  @override
  Future<DeviceLocation?> getLastKnownPositionOrNull() async {
    final position = await _service.getLastKnownPositionOrNull();
    return position == null ? null : _fromPosition(position);
  }

  @override
  Future<DeviceLocation?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  }) async {
    final position = await _service.getCurrentPositionOrNull(timeout: timeout);
    return position == null ? null : _fromPosition(position);
  }

  @override
  Future<DeviceLocation?> getCurrentPositionIfAuthorized({
    Duration timeout = const Duration(seconds: 3),
  }) async {
    final position = await _service.getCurrentPositionOrNull(
      timeout: timeout,
      requestIfDenied: false,
    );
    return position == null ? null : _fromPosition(position);
  }

  @override
  Stream<DeviceLocation> watchPosition() =>
      _service.watchPosition().map(_fromPosition);

  static DeviceLocation _fromPosition(Position position) => DeviceLocation(
    latitude: position.latitude,
    longitude: position.longitude,
    accuracy: position.accuracy,
    timestamp: position.timestamp,
  );
}
