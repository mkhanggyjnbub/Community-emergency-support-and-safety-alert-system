import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:geolocator/geolocator.dart';
import 'package:geolocator_android/geolocator_android.dart' as android;
import 'package:geolocator_apple/geolocator_apple.dart' as apple;

class LocationPermissionSettingsRequired implements Exception {
  const LocationPermissionSettingsRequired(this.message);

  final String message;

  @override
  String toString() => message;
}

class LocationService {
  Future<String?> reverseGeocode(double latitude, double longitude) async {
    try {
      return await const MethodChannel('community_emergency_sos/live_location')
          .invokeMethod<String>('reverseGeocode', {
            'latitude': latitude,
            'longitude': longitude,
          })
          .timeout(const Duration(seconds: 8));
    } on MissingPluginException {
      return null; // No OS geocoder on this platform.
    } on PlatformException {
      return null; // Provider unavailable, including offline devices.
    } on TimeoutException {
      return null;
    }
  }

  static const double maximumSharingAccuracyMeters = 100;

  Future<Position> getCurrentPosition() => Geolocator.getCurrentPosition();

  Future<Position> getCurrentSharingPosition() async {
    final settings = _initialSharingSettings();
    final first = await Geolocator.getCurrentPosition(
      locationSettings: settings,
    ).timeout(const Duration(seconds: 15));
    validateSharingPosition(first, requireAccuracy: false);
    if (isSharingPositionAccurate(first)) return first;

    var best = first;
    try {
      await for (final position in Geolocator.getPositionStream(
        locationSettings: settings,
      ).timeout(const Duration(seconds: 15))) {
        validateSharingPosition(position, requireAccuracy: false);
        if (position.accuracy < best.accuracy) best = position;
        if (isSharingPositionAccurate(position)) return position;
      }
    } on TimeoutException {
      // Report the best sample below so the user knows why sharing did not start.
    }
    throw StateError(
      'Precise location is unavailable '
      '(accuracy ±${best.accuracy.round()} m). '
      'Enable precise location and wait for a GPS signal before sharing.',
    );
  }

  bool isSharingPositionAccurate(Position position) =>
      position.accuracy.isFinite &&
      position.accuracy >= 0 &&
      position.accuracy <= maximumSharingAccuracyMeters;

  void validateSharingPosition(
    Position position, {
    bool requireAccuracy = true,
  }) {
    if (position.isMocked) {
      throw StateError(
        'Mock location is enabled. Disable it before sharing your location.',
      );
    }
    if (!position.accuracy.isFinite || position.accuracy < 0) {
      throw StateError('The device returned an invalid location accuracy.');
    }
    if (requireAccuracy && !isSharingPositionAccurate(position)) {
      throw StateError(
        'Waiting for a precise GPS position '
        '(current accuracy ±${position.accuracy.round()} m).',
      );
    }
  }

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

    if (permission == LocationPermission.deniedForever) {
      throw const LocationPermissionSettingsRequired(
        'Location permission is blocked. Open app settings and allow location access.',
      );
    }

    if (permission == LocationPermission.denied) {
      throw const LocationPermissionSettingsRequired(
        'Location access was denied. Open app settings and allow location access.',
      );
    }

    if (permission == LocationPermission.whileInUse &&
        defaultTargetPlatform == TargetPlatform.android) {
      throw const LocationPermissionSettingsRequired(
        'To receive nearby SOS requests while the app is in the background, '
        'open app settings and set Location to "Allow all the time".',
      );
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

  Future<bool> openAppSettings() => Geolocator.openAppSettings();

  Stream<Position> watchSharingPosition() {
    return Geolocator.getPositionStream(locationSettings: _sharingSettings());
  }

  Stream<Position> watchSosPosition() => Geolocator.getPositionStream(
    locationSettings: _sharingSettings(sos: true),
  );

  Stream<Position> watchSupportAvailabilityPosition() {
    if (defaultTargetPlatform == TargetPlatform.android) {
      return Geolocator.getPositionStream(
        locationSettings: android.AndroidSettings(
          accuracy: LocationAccuracy.high,
          distanceFilter: 0,
          intervalDuration: const Duration(minutes: 3),
          foregroundNotificationConfig: const android.ForegroundNotificationConfig(
            notificationTitle: 'Ready to support nearby SOS requests',
            notificationText:
                'Your location is updated every 3 minutes while support availability is on.',
            enableWakeLock: true,
            setOngoing: true,
          ),
        ),
      );
    }
    if (defaultTargetPlatform == TargetPlatform.iOS) {
      return Geolocator.getPositionStream(
        locationSettings: apple.AppleSettings(
          accuracy: LocationAccuracy.high,
          distanceFilter: 0,
          pauseLocationUpdatesAutomatically: false,
          showBackgroundLocationIndicator: true,
          allowBackgroundLocationUpdates: true,
        ),
      );
    }
    return Geolocator.getPositionStream(
      locationSettings: const LocationSettings(
        accuracy: LocationAccuracy.high,
        distanceFilter: 0,
      ),
    );
  }

  LocationSettings _initialSharingSettings() {
    if (defaultTargetPlatform == TargetPlatform.android) {
      return android.AndroidSettings(
        accuracy: LocationAccuracy.bestForNavigation,
        distanceFilter: 0,
        intervalDuration: const Duration(seconds: 5),
        forceLocationManager: true,
      );
    }
    if (defaultTargetPlatform == TargetPlatform.iOS) {
      return apple.AppleSettings(
        accuracy: LocationAccuracy.bestForNavigation,
        distanceFilter: 0,
        pauseLocationUpdatesAutomatically: false,
      );
    }
    return const LocationSettings(
      accuracy: LocationAccuracy.bestForNavigation,
      distanceFilter: 0,
    );
  }

  LocationSettings _sharingSettings({bool sos = false}) {
    if (defaultTargetPlatform == TargetPlatform.android) {
      return android.AndroidSettings(
        accuracy: LocationAccuracy.bestForNavigation,
        distanceFilter: 0,
        intervalDuration: const Duration(seconds: 5),
        forceLocationManager: true,
        foregroundNotificationConfig: android.ForegroundNotificationConfig(
          notificationTitle: sos
              ? 'SOS location sharing'
              : 'Safety Circle location sharing',
          notificationText: sos
              ? 'Your location is being updated while SOS is active.'
              : 'Your live location is being shared with authorized circles.',
          enableWakeLock: true,
          setOngoing: true,
        ),
      );
    }
    if (defaultTargetPlatform == TargetPlatform.iOS) {
      return apple.AppleSettings(
        accuracy: LocationAccuracy.bestForNavigation,
        distanceFilter: 0,
        pauseLocationUpdatesAutomatically: false,
        showBackgroundLocationIndicator: true,
        allowBackgroundLocationUpdates: true,
      );
    }
    return const LocationSettings(
      accuracy: LocationAccuracy.bestForNavigation,
      distanceFilter: 0,
    );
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
