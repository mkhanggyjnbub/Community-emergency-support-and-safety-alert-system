import 'package:geolocator/geolocator.dart';

class PermissionService {
  Future<LocationPermission> requestLocationPermission() =>
      Geolocator.requestPermission();
}
