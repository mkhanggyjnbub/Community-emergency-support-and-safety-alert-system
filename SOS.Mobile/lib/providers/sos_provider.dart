import 'dart:async';

import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';

import '../constants/storage_constants.dart';
import '../data/repositories/sos_repository.dart';
import '../models/sos_model.dart';
import '../services/location_service.dart';
import '../services/emergency_contact_dispatcher.dart';
import '../services/sos_evidence_recorder.dart';
import '../utils/uuid_v7.dart';

enum SosTriggerState { idle, countingDown, saving, saved, error }

enum SosSyncState {
  idle,
  pending,
  syncing,
  success,
  retryPending,
  permanentFailure,
}

class SosProvider extends ChangeNotifier {
  SosProvider(
    this._repository,
    this._locationService, [
    Connectivity? connectivity,
    SosEvidenceRecorder? evidenceRecorder,
    EmergencyContactDispatcher? emergencyContactDispatcher,
  ]) : _evidenceRecorder = evidenceRecorder,
       _emergencyContactDispatcher = emergencyContactDispatcher {
    _connectivitySubscription = connectivity?.onConnectivityChanged.listen(
      _handleConnectivityChanged,
    );
  }

  static const defaultCountdownSeconds = 5;

  final SosRepository _repository;
  final LocationService _locationService;
  final SosEvidenceRecorder? _evidenceRecorder;
  final EmergencyContactDispatcher? _emergencyContactDispatcher;

  SosTriggerState triggerState = SosTriggerState.idle;
  SosSyncState syncState = SosSyncState.idle;
  int countdown = defaultCountdownSeconds;
  String? lastSosId;
  String? errorMessage;
  String? syncErrorMessage;
  String? recordingErrorMessage;
  String? emergencyContactMessage;
  bool isSosActive = false;
  bool isRecordingEvidence = false;
  bool isSharingLiveLocation = false;
  bool isStoppingSos = false;
  double? activeLatitude;
  double? activeLongitude;
  String? _activeOwnerUserId;
  int _attemptSerial = 0;
  bool _disposed = false;
  bool _syncInProgress = false;
  String? _initializedOwnerUserId;
  Timer? _retryTimer;
  StreamSubscription<List<ConnectivityResult>>? _connectivitySubscription;
  StreamSubscription<Position>? _liveLocationSubscription;

  bool get canCancel => triggerState == SosTriggerState.countingDown;

  Future<void> initialize() async {
    if (_disposed) return;
    try {
      final currentUser = await _repository.getCurrentUser();
      if (_disposed) return;
      if (currentUser == null) {
        clearSession();
        return;
      }
      final ownerUserId = currentUser.id;
      if (_initializedOwnerUserId == ownerUserId) return;
      _resetSessionState(ownerUserId);
      final active = await _repository.getActiveRequests();
      if (_disposed || _initializedOwnerUserId != ownerUserId) return;
      if (active.isNotEmpty) {
        final latest = active.first;
        lastSosId = latest.id;
        _activeOwnerUserId = latest.ownerUserId;
        isSosActive = true;
        triggerState = SosTriggerState.saved;
        if (latest.settingsSnapshot['shareLiveLocation'] == true) {
          _startLiveLocationSharing(
            latitude: latest.latitude,
            longitude: latest.longitude,
          );
        }
      }
      _notify();
      await synchronizePendingRequests();
    } catch (error) {
      if (_disposed) return;
      syncState = SosSyncState.retryPending;
      syncErrorMessage = _message(error);
      _notify();
    }
  }

  void clearSession() {
    if (_disposed || _initializedOwnerUserId == null) return;
    _resetSessionState(null);
    unawaited(_evidenceRecorder?.cancel());
    _notify();
  }

  void _resetSessionState(String? ownerUserId) {
    _initializedOwnerUserId = ownerUserId;
    _attemptSerial++;
    _retryTimer?.cancel();
    triggerState = SosTriggerState.idle;
    syncState = SosSyncState.idle;
    countdown = defaultCountdownSeconds;
    lastSosId = null;
    errorMessage = null;
    syncErrorMessage = null;
    recordingErrorMessage = null;
    emergencyContactMessage = null;
    isSosActive = false;
    isRecordingEvidence = false;
    isSharingLiveLocation = false;
    isStoppingSos = false;
    activeLatitude = null;
    activeLongitude = null;
    _activeOwnerUserId = null;
    unawaited(_liveLocationSubscription?.cancel());
    _liveLocationSubscription = null;
  }

  Future<bool> requestRecordingPermission() async {
    final recorder = _evidenceRecorder;
    return recorder != null && await recorder.requestPermission();
  }

  Future<void> startTrigger({
    String? shortcut,
    bool? notifyContacts,
    bool? useContactSettings,
    bool? autoRecordEvidence,
    bool? shareLiveLocation,
  }) async {
    if (triggerState == SosTriggerState.countingDown ||
        triggerState == SosTriggerState.saving ||
        isSosActive) {
      return;
    }

    final attempt = ++_attemptSerial;
    final attemptId = UuidV7.generate();
    errorMessage = null;
    syncErrorMessage = null;
    recordingErrorMessage = null;
    emergencyContactMessage = null;
    syncState = SosSyncState.idle;
    triggerState = SosTriggerState.countingDown;
    countdown = defaultCountdownSeconds;
    _notify();

    final profileFuture = _repository.getCurrentUser();
    final lastLocationFuture = _locationService.getLastKnownPositionOrNull();

    try {
      final profile = await profileFuture;
      if (attempt != _attemptSerial || _disposed) return;
      if (profile == null) {
        throw StateError(
          'Không tìm thấy hồ sơ local. Vui lòng đăng nhập lại trước khi gửi SOS.',
        );
      }

      final configuredCountdown = profile.countdownSeconds.clamp(0, 30);
      final shouldRecordEvidence =
          autoRecordEvidence ?? profile.autoRecordEvidence;
      final shouldNotifyContacts = notifyContacts ?? profile.notifyContacts;
      final shouldUseContactSettings =
          useContactSettings ?? profile.useContactSettings;
      final shouldShareLiveLocation =
          shareLiveLocation ?? profile.shareLiveLocation;
      countdown = configuredCountdown;
      _notify();
      final freshLocationFuture = _locationService.getCurrentPositionOrNull(
        timeout: Duration(
          seconds: configuredCountdown > 0
              ? configuredCountdown
              : defaultCountdownSeconds,
        ),
      );

      for (var remaining = configuredCountdown; remaining > 0; remaining--) {
        countdown = remaining;
        _notify();
        await Future<void>.delayed(const Duration(seconds: 1));
        if (attempt != _attemptSerial || _disposed) return;
      }

      countdown = 0;
      triggerState = SosTriggerState.saving;
      _notify();

      if (shouldRecordEvidence && _evidenceRecorder != null) {
        try {
          isRecordingEvidence = await _evidenceRecorder.start();
          if (!isRecordingEvidence) {
            recordingErrorMessage =
                'Không có quyền microphone nên SOS vẫn chạy nhưng không ghi âm.';
          }
        } catch (_) {
          isRecordingEvidence = false;
          recordingErrorMessage =
              'Không thể bắt đầu ghi âm. SOS vẫn tiếp tục hoạt động.';
        }
        _notify();
      }

      final lastLocation = await lastLocationFuture;
      final freshLocation = await freshLocationFuture;
      if (attempt != _attemptSerial || _disposed) return;

      final position = _preferPosition(freshLocation, lastLocation);
      if (position == null) {
        throw StateError(
          'Không lấy được vị trí để tạo SOS. Vui lòng bật quyền vị trí.',
        );
      }
      final now = DateTime.now().toUtc();
      final settingsSnapshot = <String, Object?>{
        'snapshotVersion': 1,
        'countdownSeconds': configuredCountdown,
        'autoRecordEvidence': shouldRecordEvidence,
        'notifyContacts': shouldNotifyContacts,
        'useContactSettings': shouldUseContactSettings,
        'shareLiveLocation': shouldShareLiveLocation,
      };
      if (shortcut != null) {
        settingsSnapshot['shortcut'] = shortcut;
      }
      final sos = SosModel(
        id: attemptId,
        ownerUserId: profile.id,
        status: SosStatus.open,
        messageSnapshot: profile.contentTemplate.trim().isEmpty
            ? StorageConstants.defaultSosMessage
            : profile.contentTemplate.trim(),
        settingsSnapshot: settingsSnapshot,
        latitude: position.latitude,
        longitude: position.longitude,
        locationAccuracyM: position.accuracy,
        locationCapturedAt: position.timestamp,
        dangerLevel: 'high',
        createdAt: now,
      );

      await _repository.enqueueOfflineRequest(sos);
      if (attempt != _attemptSerial || _disposed) return;

      lastSosId = sos.id;
      _activeOwnerUserId = profile.id;
      isSosActive = true;
      triggerState = SosTriggerState.saved;
      syncState = SosSyncState.pending;
      if (shouldShareLiveLocation) {
        _startLiveLocationSharing(
          latitude: position.latitude,
          longitude: position.longitude,
        );
      }
      _notify();
      unawaited(_syncSavedRequest(sos.id));
      if (shouldUseContactSettings) {
        unawaited(
          _dispatchEmergencyContacts(
            ownerUserId: profile.id,
            message: sos.messageSnapshot,
            latitude: sos.latitude,
            longitude: sos.longitude,
            sosId: sos.id,
          ),
        );
      }
    } catch (error) {
      if (attempt != _attemptSerial || _disposed) return;
      if (isRecordingEvidence) {
        try {
          await _evidenceRecorder?.cancel();
        } catch (_) {
          // Preserve the SOS creation error as the primary failure.
        }
        isRecordingEvidence = false;
      }
      triggerState = SosTriggerState.error;
      errorMessage = error.toString().replaceFirst('Bad state: ', '');
      _notify();
    }
  }

  Future<void> _dispatchEmergencyContacts({
    required String ownerUserId,
    required String message,
    required double latitude,
    required double longitude,
    required String sosId,
  }) async {
    final dispatcher = _emergencyContactDispatcher;
    if (dispatcher == null) return;
    try {
      final result = await dispatcher.dispatch(
        ownerUserId: ownerUserId,
        message: message,
        latitude: latitude,
        longitude: longitude,
      );
      if (_disposed || lastSosId != sosId) return;
      emergencyContactMessage = result.userMessage;
    } catch (_) {
      if (_disposed || lastSosId != sosId) return;
      emergencyContactMessage =
          'Không thể tự động gửi SMS hoặc bắt đầu cuộc gọi.';
    }
    _notify();
  }

  void _startLiveLocationSharing({
    required double latitude,
    required double longitude,
  }) {
    unawaited(_liveLocationSubscription?.cancel());
    isSharingLiveLocation = true;
    activeLatitude = latitude;
    activeLongitude = longitude;
    try {
      _liveLocationSubscription = _locationService.watchPosition().listen(
        (position) {
          if (_disposed || !isSosActive || !isSharingLiveLocation) return;
          activeLatitude = position.latitude;
          activeLongitude = position.longitude;
          _notify();
        },
        onError: (_) {
          // Keep the last valid location visible when a live update fails.
        },
      );
    } catch (_) {
      _liveLocationSubscription = null;
    }
  }

  void _stopLiveLocationSharing() {
    unawaited(_liveLocationSubscription?.cancel());
    _liveLocationSubscription = null;
    isSharingLiveLocation = false;
    activeLatitude = null;
    activeLongitude = null;
  }

  Future<void> stopActiveSos() async {
    if (!isSosActive || isStoppingSos) return;
    final sosId = lastSosId;
    final ownerUserId = _activeOwnerUserId;
    isStoppingSos = true;
    _notify();
    try {
      if (isRecordingEvidence && sosId != null && ownerUserId != null) {
        await _evidenceRecorder?.stopAndSave(
          ownerUserId: ownerUserId,
          sosRequestId: sosId,
        );
      }
      recordingErrorMessage = null;
    } catch (error) {
      recordingErrorMessage =
          'SOS đã dừng nhưng không thể lưu bản ghi âm: ${error.toString().replaceFirst('Bad state: ', '')}';
    } finally {
      try {
        if (sosId != null) {
          await _repository.enqueueClose(sosId, DateTime.now().toUtc());
        }
        syncState = SosSyncState.pending;
        syncErrorMessage = null;
      } catch (error) {
        syncState = SosSyncState.retryPending;
        syncErrorMessage = _message(error);
      }
      isRecordingEvidence = false;
      isSosActive = false;
      _stopLiveLocationSharing();
      isStoppingSos = false;
      _activeOwnerUserId = null;
      _notify();
    }
    if (sosId != null) unawaited(synchronizePendingRequests());
  }

  void cancelCountdown() {
    if (!canCancel) return;
    _attemptSerial++;
    countdown = defaultCountdownSeconds;
    triggerState = SosTriggerState.idle;
    syncState = SosSyncState.idle;
    errorMessage = null;
    _notify();
  }

  Future<void> synchronizePendingRequests() async {
    if (_syncInProgress) return;
    _syncInProgress = true;
    syncState = SosSyncState.syncing;
    _notify();
    try {
      final count = await _repository.synchronizePendingRequests();
      final lastError = lastSosId == null
          ? null
          : await _repository.getLastSyncError(lastSosId!);
      if (count > 0) {
        syncState = SosSyncState.success;
        syncErrorMessage = null;
      } else if (lastError != null) {
        syncState =
            lastSosId != null &&
                await _repository.hasPermanentFailure(lastSosId!)
            ? SosSyncState.permanentFailure
            : SosSyncState.retryPending;
        syncErrorMessage = lastError;
      } else {
        syncState = SosSyncState.idle;
        syncErrorMessage = null;
      }
      _notify();
    } catch (error) {
      syncState = SosSyncState.retryPending;
      syncErrorMessage = _message(error);
      _notify();
    } finally {
      _syncInProgress = false;
      unawaited(_scheduleRetryIfNeeded());
    }
  }

  Future<void> _syncSavedRequest(String sosId) async {
    syncState = SosSyncState.syncing;
    _notify();
    bool success;
    try {
      success = await _repository.trySyncRequest(sosId);
    } catch (error) {
      if (_disposed || lastSosId != sosId) return;
      syncState = SosSyncState.retryPending;
      syncErrorMessage = _message(error);
      _notify();
      unawaited(_scheduleRetryIfNeeded());
      return;
    }
    if (_disposed || lastSosId != sosId) return;
    syncErrorMessage = success
        ? null
        : await _repository.getLastSyncError(sosId);
    if (_disposed || lastSosId != sosId) return;
    syncState = success
        ? SosSyncState.success
        : await _repository.hasPermanentFailure(sosId)
        ? SosSyncState.permanentFailure
        : SosSyncState.retryPending;
    _notify();
    if (success) {
      unawaited(synchronizePendingRequests());
    } else {
      unawaited(_scheduleRetryIfNeeded());
    }
  }

  String _message(Object error) =>
      error.toString().replaceFirst('Bad state: ', '');

  Future<void> _scheduleRetryIfNeeded() async {
    _retryTimer?.cancel();
    if (_disposed || syncState != SosSyncState.retryPending) return;
    if (!await _repository.hasRetryablePendingRequests() || _disposed) return;
    _retryTimer = Timer(
      const Duration(seconds: 6),
      () => unawaited(synchronizePendingRequests()),
    );
  }

  Position? _preferPosition(Position? fresh, Position? lastKnown) {
    return fresh ?? lastKnown;
  }

  void _handleConnectivityChanged(List<ConnectivityResult> results) {
    final online = results.any((result) => result != ConnectivityResult.none);
    final waitingToSync =
        syncState == SosSyncState.pending ||
        syncState == SosSyncState.retryPending;
    if (online && waitingToSync) {
      unawaited(synchronizePendingRequests());
    }
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    _attemptSerial++;
    _retryTimer?.cancel();
    unawaited(_connectivitySubscription?.cancel());
    unawaited(_liveLocationSubscription?.cancel());
    if (_evidenceRecorder != null) {
      unawaited(_evidenceRecorder.dispose());
    }
    super.dispose();
  }
}
