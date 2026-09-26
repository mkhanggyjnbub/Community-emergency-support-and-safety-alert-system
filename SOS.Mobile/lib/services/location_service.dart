import 'package:geolocator/geolocator.dart';

class LocationService {
  Future<Position> getCurrentPosition() => Geolocator.getCurrentPosition();

  Future<Position?> getLastKnownPositionOrNull() async {
    try {
      if (!await _canReadLocation()) return null;
      return await Geolocator.getLastKnownPosition();
    } catch (_) {
      return null;
    }
  }

  Future<Position?> getCurrentPositionOrNull({
    Duration timeout = const Duration(seconds: 3),
  }) async {
    try {
      if (!await _canReadLocation(requestIfDenied: true)) return null;
      return await Geolocator.getCurrentPosition().timeout(timeout);
    } catch (_) {
      return null;
    }
  }

  Stream<Position> watchPosition() => Geolocator.getPositionStream();

  Future<bool> _canReadLocation({bool requestIfDenied = false}) async {
    if (!await Geolocator.isLocationServiceEnabled()) return false;
    var permission = await Geolocator.checkPermission();
    if (requestIfDenied && permission == LocationPermission.denied) {
      permission = await Geolocator.requestPermission();
    }
    return permission == LocationPermission.always ||
        permission == LocationPermission.whileInUse;
  }
}
