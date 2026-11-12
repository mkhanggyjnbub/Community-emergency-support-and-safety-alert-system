import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../data/repositories/safety_circle_repository.dart';
import '../models/app_failure.dart';
import '../models/safety_circle_model.dart';
import 'location_service.dart';
import 'live_device_status_service.dart';

class LiveLocationSharingService extends ChangeNotifier {
  LiveLocationSharingService(this._repository, this._location);

  final SafetyCircleRepository _repository;
  final LocationService _location;
  final LiveDeviceStatusService _deviceStatus = LiveDeviceStatusService();
  bool shareWifiSsid = false;

  // Consent is scoped to this account and changes only between sharing sessions.
  Future<void> setShareWifiSsid(bool value) async {
    final userId = _userId;
    if (userId == null || busy || status.active) return;
    final preferences = await SharedPreferences.getInstance();
    if (_userId != userId) return;
    await preferences.setBool('safety_circle_wifi_ssid_$userId', value);
    if (_userId != userId) return;
    shareWifiSsid = value;
    _deviceStatus.clear();
    notifyListeners();
  }

  static const _intentKey = 'safety_circle_live_location_user';
  StreamSubscription<Position>? _subscription;
  Timer? _expiryTimer;
  String? _userId;
  bool _sending = false;
  int _generation = 0;
  bool busy = false;
  String? error;
  LiveLocationStatus status = const LiveLocationStatus(active: false);

  Future<void> restore(String userId) async {
    if (_userId == userId) return;
    await clearLocal();
    _userId = userId;
    shareWifiSsid = false;
    _deviceStatus.clear();
    error = null;
    var resumingHere = false;
    try {
      final restored = await _repository.getStatus();
      if (_userId != userId) return;
      status = restored;
      notifyListeners();
      final preferences = await SharedPreferences.getInstance();
      if (_userId != userId) return;
      shareWifiSsid =
          preferences.getBool('safety_circle_wifi_ssid_$userId') ?? false;
      notifyListeners();
      if (status.active && preferences.getString(_intentKey) == userId) {
        resumingHere = true;
        await _location.ensureSharingPermission();
        if (_userId != userId) return;
        final current = await _location.getCurrentSharingPosition();
        if (_userId != userId) return;
        final device = await _deviceStatus.capture(
          shareWifiSsid: shareWifiSsid,
        );
        if (_userId != userId) return;
        status = await _repository.update(current, device: device);
        _startStream();
        _scheduleExpiry();
      } else if (!status.active) {
        await preferences.remove(_intentKey);
      }
    } catch (failure) {
      if (_userId != userId) return;
      if (resumingHere) await stop();
      error = _failureMessage(failure);
      notifyListeners();
    }
  }

  Future<void> start(String duration) async {
    final userId = _userId;
    if (userId == null || busy || status.active || _subscription != null) {
      return;
    }
    busy = true;
    error = null;
    notifyListeners();
    var startedOnServer = false;
    try {
      await _location.ensureSharingPermission();
      final first = await _location.getCurrentSharingPosition();
      if (_userId != userId) return;
      final device = await _deviceStatus.capture(shareWifiSsid: shareWifiSsid);
      if (_userId != userId) return;
      status = await _repository.start(first, duration, device: device);
      startedOnServer = true;
      if (_userId != userId) {
        await _repository.stop();
        status = const LiveLocationStatus(active: false);
        return;
      }
      final preferences = await SharedPreferences.getInstance();
      await preferences.setString(_intentKey, userId);
      _startStream();
      _scheduleExpiry();
    } catch (failure) {
      error = _failureMessage(failure);
      if (startedOnServer) {
        try {
          await _repository.stop();
        } catch (stopFailure) {
          error =
              '$error Could not confirm stop: ${_failureMessage(stopFailure)}';
        }
      }
      status = const LiveLocationStatus(active: false);
    } finally {
      busy = false;
      notifyListeners();
    }
  }

  void _startStream() {
    if (_subscription != null) return;
    final generation = _generation;
    _subscription = _location.watchSharingPosition().listen(
      (position) async {
        if (_sending || !status.active || generation != _generation) return;
        try {
          _location.validateSharingPosition(position);
          if (!_location.isSharingPositionAccurate(position)) return;
        } catch (failure) {
          error = _failureMessage(failure);
          notifyListeners();
          return;
        }
        _sending = true;
        try {
          final device = await _deviceStatus.capture(
            shareWifiSsid: shareWifiSsid,
          );
          if (generation != _generation) return;
          final updated = await _repository.update(position, device: device);
          if (generation != _generation) return;
          status = updated;
          error = null;
          _scheduleExpiry();
          notifyListeners();
        } catch (failure) {
          if (generation != _generation) return;
          error = _failureMessage(failure);
          if (failure is AppFailure &&
              [401, 403, 404, 409].contains(failure.statusCode)) {
            await clearLocal();
            status = const LiveLocationStatus(active: false);
          }
          notifyListeners();
        } finally {
          _sending = false;
        }
      },
      onError: (Object failure) async {
        error = _failureMessage(failure);
        await stop();
      },
    );
  }

  void _scheduleExpiry() {
    _expiryTimer?.cancel();
    final expiresAt = status.expiresAt;
    if (expiresAt == null) return;
    final remaining = expiresAt.difference(DateTime.now());
    _expiryTimer = Timer(remaining.isNegative ? Duration.zero : remaining, () {
      unawaited(stop());
    });
  }

  Future<void> stop({Duration? requestTimeout}) async {
    await clearLocal();
    final preferences = await SharedPreferences.getInstance();
    await preferences.remove(_intentKey);
    try {
      final request = _repository.stop();
      if (requestTimeout == null) {
        await request;
      } else {
        await request.timeout(requestTimeout);
      }
      status = const LiveLocationStatus(active: false);
      error = null;
    } catch (failure) {
      error = failure is TimeoutException
          ? 'Could not confirm that live location sharing stopped on the server.'
          : _failureMessage(failure);
    }
    notifyListeners();
  }

  Future<void> clearLocal() async {
    _generation++;
    _deviceStatus.clear();
    _expiryTimer?.cancel();
    _expiryTimer = null;
    final subscription = _subscription;
    _subscription = null;
    await subscription?.cancel();
  }

  Future<void> clearSession() async {
    _userId = null;
    shareWifiSsid = false;
    await clearLocal();
    final preferences = await SharedPreferences.getInstance();
    await preferences.remove(_intentKey);
    status = const LiveLocationStatus(active: false);
    notifyListeners();
  }

  String _failureMessage(Object failure) {
    if (failure is StateError) return failure.message.toString();
    if (failure is TimeoutException) {
      return 'Unable to get a precise GPS position. '
          'Enable precise location and try again in an open area.';
    }
    if (failure is AppFailure) return failure.message;
    return 'Unable to update live location. Please try again.';
  }

  @override
  void dispose() {
    _expiryTimer?.cancel();
    final subscription = _subscription;
    if (subscription != null) unawaited(subscription.cancel());
    super.dispose();
  }
}
