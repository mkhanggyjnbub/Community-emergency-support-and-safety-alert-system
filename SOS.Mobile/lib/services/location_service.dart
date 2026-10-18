import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';
import 'package:geolocator_android/geolocator_android.dart' as android;
import 'package:geolocator_apple/geolocator_apple.dart' as apple;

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
    bool requestIfDenied = true,
  }) async {
    try {
      if (!await _canReadLocation(requestIfDenied: requestIfDenied)) {
        return null;
      }
      return await Geolocator.getCurrentPosition().timeout(timeout);
    } catch (_) {
      return null;
    }
  }

  Stream<Position> watchPosition() => Geolocator.getPositionStream();

  Future<void> ensureSharingPermission() async {
    if (!await Geolocator.isLocationServiceEnabled()) {
      throw StateError(
        'Enable device location services to share your location.',
      );
    }
    var permission = await Geolocator.checkPermission();
    if (permission == LocationPermission.denied) {
      permission = await Geolocator.requestPermission();
    }
    if (permission == LocationPermission.whileInUse) {
      permission = await Geolocator.requestPermission();
    }
    if (permission != LocationPermission.always) {
      throw StateError(
        'Allow location access all the time in device settings to share in the background.',
      );
    }
  }

  Stream<Position> watchSharingPosition() {
    final LocationSettings settings;
    if (defaultTargetPlatform == TargetPlatform.android) {
      settings = android.AndroidSettings(
        accuracy: LocationAccuracy.high,
        distanceFilter: 0,
        intervalDuration: const Duration(seconds: 5),
        foregroundNotificationConfig:
            const android.ForegroundNotificationConfig(
              notificationTitle: 'Safety Circle location sharing',
              notificationText:
                  'Your live location is being shared with authorized circles.',
              enableWakeLock: true,
              setOngoing: true,
            ),
      );
    } else if (defaultTargetPlatform == TargetPlatform.iOS) {
      settings = apple.AppleSettings(
        accuracy: LocationAccuracy.high,
        distanceFilter: 0,
        pauseLocationUpdatesAutomatically: false,
        showBackgroundLocationIndicator: true,
        allowBackgroundLocationUpdates: true,
      );
    } else {
      settings = const LocationSettings(
        accuracy: LocationAccuracy.high,
        distanceFilter: 0,
      );
    }
    return Geolocator.getPositionStream(locationSettings: settings);
  }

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
