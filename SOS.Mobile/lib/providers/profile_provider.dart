import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/painting.dart';
import 'package:geolocator/geolocator.dart';
import '../data/repositories/profile_repository.dart';
import '../models/user_model.dart';
import '../models/sos_user_profile.dart';
import '../models/app_failure.dart';
import '../models/province_address_option.dart';
import 'session_provider.dart';
import '../services/location_service.dart';
import '../services/signalr_service.dart';

class ProfileLocalSyncException implements Exception {
  const ProfileLocalSyncException();

  @override
  String toString() =>
      'Your profile was saved on the server, but could not be saved on this device. The latest details are shown for this session. Retry Save to synchronize local storage.';
}

class ProfileProvider extends ChangeNotifier {
  ProfileProvider(
    this._repository,
    this._sessionProvider, {
    LocationService? locationService,
    SignalRService? realtime,
  }) : _locationService = locationService ?? LocationService() {
    _observedVersion = _sessionProvider.sessionVersion;
    _sessionProvider.addListener(_onSessionChanged);
    if (realtime != null) {
      _realtimeSubscriptions.add(
        realtime.onCredibilityChanged((_) => _refreshProfileFromRealtime()),
      );
      _realtimeSubscriptions.add(
        realtime.onSupportPointsChanged((_) => _refreshProfileFromRealtime()),
      );
      _realtimeSubscriptions.add(
        realtime.onSupporterLifecycleChanged(
          (_) => _refreshProfileFromRealtime(),
        ),
      );
      _realtimeSubscriptions.add(
        realtime.onDomainReconnected(_refreshProfileFromRealtime),
      );
    }
    _syncSupportLocationTimer();
  }
  final ProfileRepository _repository;
  final LocationService _locationService;
  static const supportLocationInterval = Duration(minutes: 3);
  StreamSubscription<Position>? _supportLocationSubscription;
  DateTime? _lastSupportLocationSentAt;
  Future<List<ProvinceAddressOption>>? _addressOptions;
  Future<List<ProvinceAddressOption>> getAddressOptions() async {
    final pending = _addressOptions ??= _repository.getAddressOptions();
    try {
      return await pending;
    } finally {
      if (identical(_addressOptions, pending)) _addressOptions = null;
    }
  }

  Future<SosUserProfile> getSosUser(String sosId, String? notificationId) =>
      _getMiniProfile(() => _repository.getSosUser(sosId, notificationId));

  Future<SosUserProfile> getMapCreator(String type, String id) =>
      _getMiniProfile(() => _repository.getMapCreator(type, id));

  Future<SosUserProfile> _getMiniProfile(
    Future<SosUserProfile> Function() load,
  ) async {
    final version = _sessionProvider.sessionVersion;
    final result = await load();
    if (_disposed || version != _sessionProvider.sessionVersion) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Session changed. Please try again.',
      );
    }
    return result;
  }

  final SessionProvider _sessionProvider;
  final List<RealtimeSubscription> _realtimeSubscriptions = [];
  bool _isLoading = false;
  bool _saving = false;
  Future<void>? _fetch;
  DateTime? _fetchedAt;
  bool _disposed = false;
  int _request = 0;
  late int _observedVersion;
  String? _error;
  bool get isLoading => _isLoading;
  bool get isSaving => _saving;
  String? get error => _error;
  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _onSessionChanged() {
    _syncSupportLocationTimer();
    if (_sessionProvider.sessionVersion == _observedVersion) return;
    _observedVersion = _sessionProvider.sessionVersion;
    _request++;
    _fetch = null;
    _fetchedAt = null;
    _saving = false;
    _isLoading = false;
    _error = null;
    _notify();
  }

  void _refreshProfileFromRealtime() {
    if (_disposed || !_sessionProvider.canUseRemoteServices) return;
    unawaited(fetchProfile(force: true));
  }

  Future<void> fetchProfile({bool force = false}) {
    if (_fetch != null) return _fetch!;
    if (_saving ||
        !_sessionProvider.canUseRemoteServices ||
        (!force && ProfileCachePolicy.isFresh(_fetchedAt))) {
      return Future.value();
    }
    final pending = _run(() => _repository.getProfile(), false);
    _fetch = pending;
    return pending.whenComplete(() {
      if (identical(_fetch, pending)) _fetch = null;
    });
  }

  Future<void> updateProfile({
    required Map<String, String> data,
    String? avatarPath,
  }) =>
      _run(() => _repository.updateProfile(data, avatarPath: avatarPath), true);

  Future<bool> openLocationPermissionSettings() =>
      _locationService.openAppSettings();

  Future<void> updateSupportAvailability(bool isAvailable) async {
    if (isAvailable) {
      await _locationService.ensureSharingPermission();
      final position = await _locationService.getCurrentPositionOrNull(
        timeout: const Duration(seconds: 15),
        requestIfDenied: true,
      );
      if (position == null) {
        throw StateError(
          'Location permission and an active GPS signal are required to receive nearby SOS requests.',
        );
      }
      await _run(() => _repository.updateSupportAvailability(true), true);
      try {
        await _repository.updateSupportLocation(
          latitude: position.latitude,
          longitude: position.longitude,
          capturedAt: position.timestamp,
        );
        _lastSupportLocationSentAt = DateTime.now();
      } catch (_) {
        await _run(() => _repository.updateSupportAvailability(false), true);
        rethrow;
      }
      _syncSupportLocationTimer();
      return;
    }

    await _run(() => _repository.updateSupportAvailability(false), true);
    _syncSupportLocationTimer();
  }

  void _syncSupportLocationTimer() {
    final user = _sessionProvider.currentUser;
    final shouldRun =
        !_disposed &&
        _sessionProvider.canUseRemoteServices &&
        user?.userType.toLowerCase() == 'supporter' &&
        user?.isAvailableForSupport == true;
    if (!shouldRun) {
      unawaited(_supportLocationSubscription?.cancel());
      _supportLocationSubscription = null;
      _lastSupportLocationSentAt = null;
      return;
    }
    _supportLocationSubscription ??= _locationService
        .watchSupportAvailabilityPosition()
        .listen(
          (position) => unawaited(_refreshSupportLocation(position)),
          onError: (_) {
            if (!_disposed) {
              _error =
                  'Support location could not be refreshed. The app will retry.';
              _notify();
            }
          },
        );
  }

  Future<void> _refreshSupportLocation(Position streamedPosition) async {
    final now = DateTime.now();
    final lastSentAt = _lastSupportLocationSentAt;
    if (lastSentAt != null &&
        now.difference(lastSentAt) < supportLocationInterval) {
      return;
    }
    _lastSupportLocationSentAt = now;
    await _uploadSupportLocation(streamedPosition);
  }

  Future<void> _uploadSupportLocation(Position position) async {
    final version = _sessionProvider.sessionVersion;
    final owner = _sessionProvider.currentUser?.id;
    if (_disposed || owner == null) return;
    if (_disposed ||
        version != _sessionProvider.sessionVersion ||
        owner != _sessionProvider.currentUser?.id ||
        _sessionProvider.currentUser?.isAvailableForSupport != true) {
      return;
    }
    try {
      await _repository.updateSupportLocation(
        latitude: position.latitude,
        longitude: position.longitude,
        capturedAt: position.timestamp,
      );
    } catch (_) {
      _lastSupportLocationSentAt = null;
      if (!_disposed && version == _sessionProvider.sessionVersion) {
        _error = 'Support location could not be refreshed. The app will retry.';
        _notify();
      }
    }
  }

  Future<void> _run(Future<UserModel> Function() action, bool propagate) async {
    final owner = _sessionProvider.currentUser?.id;
    if (_disposed ||
        owner == null ||
        _saving ||
        !_sessionProvider.canUseRemoteServices) {
      if (propagate) {
        throw StateError(
          'Profile is unavailable or another request is in progress.',
        );
      }
      return;
    }
    final version = _sessionProvider.sessionVersion;
    final request = ++_request;
    if (propagate) {
      _saving = true;
      _fetch = null;
    }
    bool current() =>
        !_disposed &&
        request == _request &&
        version == _sessionProvider.sessionVersion &&
        owner == _sessionProvider.currentUser?.id;
    _isLoading = true;
    _error = null;
    _notify();
    try {
      final profile = await action();
      if (!current()) {
        if (propagate) throw StateError('Session changed. Please try again.');
        return;
      }
      if (profile.id != owner) {
        throw StateError('Profile does not belong to the signed-in user.');
      }
      final user = _sessionProvider.currentUser!;
      // Evict only the uploaded avatar URL, including providers with the same URL.
      // A full application image-cache reset would affect unrelated screens.
      if (propagate && profile.avatarUrl?.isNotEmpty == true) {
        await NetworkImage(profile.avatarUrl!).evict();
        if (!current()) throw StateError('Session changed. Please try again.');
      }
      try {
        await _sessionProvider.updateUserLocally(
          profile.copyWith(
            contentTemplate: user.contentTemplate,
            countdownSeconds: user.countdownSeconds,
            autoRecordEvidence: user.autoRecordEvidence,
            notifyContacts: user.notifyContacts,
            notifySafetyCircle: user.notifySafetyCircle,
            useContactSettings: user.useContactSettings,
            sosSettingsUpdatedAt: user.sosSettingsUpdatedAt,
            isAvailableForSupport: profile.isAvailableForSupport,
          ),
          expectedSessionVersion: version,
          shouldApply: current,
          publishOnPersistenceFailure: propagate,
        );
      } catch (_) {
        if (propagate && current()) {
          _fetchedAt = null;
          throw const ProfileLocalSyncException();
        }
        rethrow;
      }
      if (current()) _fetchedAt = DateTime.now();
      if (!current() && propagate) {
        throw StateError('Session changed. Please try again.');
      }
    } on BackgroundReadDeferred {
      if (propagate) rethrow;
      // SOS/session changes pause display refresh without discarding data.
    } catch (error) {
      if (current()) _error = error.toString();
      if (propagate) rethrow;
    } finally {
      if (current()) {
        _isLoading = false;
        _saving = false;
        _notify();
      }
    }
  }

  @override
  void dispose() {
    _disposed = true;
    _request++;
    unawaited(_supportLocationSubscription?.cancel());
    _sessionProvider.removeListener(_onSessionChanged);
    for (final unsubscribe in _realtimeSubscriptions) {
      unsubscribe();
    }
    _realtimeSubscriptions.clear();
    super.dispose();
  }
}
