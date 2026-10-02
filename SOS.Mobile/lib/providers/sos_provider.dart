import 'dart:async';

import 'package:flutter/foundation.dart';

import '../constants/storage_constants.dart';
import '../data/repositories/connectivity_repository.dart';
import '../data/repositories/location_repository.dart';
import '../data/repositories/sos_evidence_repository.dart';
import '../data/repositories/sos_repository.dart';
import '../models/device_location.dart';
import '../models/sos_model.dart';
<<<<<<< HEAD
=======
import '../services/location_service.dart';
import '../services/sos_evidence_recorder.dart';
>>>>>>> origin/develop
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
<<<<<<< HEAD
    this._locationRepository, [
    ConnectivityRepository? connectivityRepository,
    SosEvidenceRepository? evidenceRepository,
  ]) : _evidenceRepository = evidenceRepository {
    _connectivitySubscription = connectivityRepository?.statusChanges.listen(
=======
    this._locationService, [
    Connectivity? connectivity,
    SosEvidenceRecorder? evidenceRecorder,
  ]) : _evidenceRecorder = evidenceRecorder {
    _connectivitySubscription = connectivity?.onConnectivityChanged.listen(
>>>>>>> origin/develop
      _handleConnectivityChanged,
    );
  }

  static const defaultCountdownSeconds = 5;

  final SosRepository _repository;
<<<<<<< HEAD
  final LocationRepository _locationRepository;
  final SosEvidenceRepository? _evidenceRepository;
=======
  final LocationService _locationService;
  final SosEvidenceRecorder? _evidenceRecorder;
>>>>>>> origin/develop

  SosTriggerState triggerState = SosTriggerState.idle;
  SosSyncState syncState = SosSyncState.idle;
  int countdown = defaultCountdownSeconds;
  String? lastSosId;
  String? errorMessage;
  String? syncErrorMessage;
  String? recordingErrorMessage;
  bool isSosActive = false;
  bool isRecordingEvidence = false;
  bool isStoppingSos = false;
  String? _activeOwnerUserId;
  int _attemptSerial = 0;
  bool _disposed = false;
  bool _syncInProgress = false;
  bool _initialized = false;
  Timer? _retryTimer;
<<<<<<< HEAD
  StreamSubscription<bool>? _connectivitySubscription;
=======
  StreamSubscription<List<ConnectivityResult>>? _connectivitySubscription;
>>>>>>> origin/develop

  bool get canCancel => triggerState == SosTriggerState.countingDown;

  Future<void> initialize() async {
    if (_initialized || _disposed) return;
    _initialized = true;
    try {
      final active = await _repository.getActiveRequests();
      if (_disposed) return;
      if (active.isNotEmpty) {
        final latest = active.first;
        lastSosId = latest.id;
        _activeOwnerUserId = latest.ownerUserId;
        isSosActive = true;
        triggerState = SosTriggerState.saved;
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

  Future<bool> requestRecordingPermission() async {
<<<<<<< HEAD
    final repository = _evidenceRepository;
    return repository != null && await repository.requestPermission();
=======
    final recorder = _evidenceRecorder;
    return recorder != null && await recorder.requestPermission();
>>>>>>> origin/develop
  }

  Future<void> startTrigger({String? shortcut}) async {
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
    syncState = SosSyncState.idle;
    triggerState = SosTriggerState.countingDown;
    countdown = defaultCountdownSeconds;
    _notify();

    final profileFuture = _repository.getCurrentUser();
<<<<<<< HEAD
    final lastLocationFuture = _locationRepository.getLastKnownPositionOrNull();
=======
    final lastLocationFuture = _locationService.getLastKnownPositionOrNull();
>>>>>>> origin/develop

    try {
      final profile = await profileFuture;
      if (attempt != _attemptSerial || _disposed) return;
      if (profile == null) {
        throw StateError(
          'Không tìm thấy hồ sơ local. Vui lòng đăng nhập lại trước khi gửi SOS.',
        );
      }

      final configuredCountdown = profile.countdownSeconds.clamp(0, 30);
      countdown = configuredCountdown;
      _notify();
      final freshLocationFuture = _locationRepository.getCurrentPositionOrNull(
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

<<<<<<< HEAD
      if (profile.autoRecordEvidence && _evidenceRepository != null) {
        try {
          isRecordingEvidence = await _evidenceRepository.start();
=======
      if (profile.autoRecordEvidence && _evidenceRecorder != null) {
        try {
          isRecordingEvidence = await _evidenceRecorder.start();
>>>>>>> origin/develop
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
        'autoRecordEvidence': profile.autoRecordEvidence,
        'notifyContacts': profile.notifyContacts,
        'shareLiveLocation': profile.shareLiveLocation,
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
      _notify();
      unawaited(_syncSavedRequest(sos.id));
    } catch (error) {
      if (attempt != _attemptSerial || _disposed) return;
      if (isRecordingEvidence) {
        try {
<<<<<<< HEAD
          await _evidenceRepository?.cancel();
=======
          await _evidenceRecorder?.cancel();
>>>>>>> origin/develop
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

  Future<void> stopActiveSos() async {
    if (!isSosActive || isStoppingSos) return;
    final sosId = lastSosId;
    final ownerUserId = _activeOwnerUserId;
    isStoppingSos = true;
    _notify();
    try {
      if (isRecordingEvidence && sosId != null && ownerUserId != null) {
<<<<<<< HEAD
        await _evidenceRepository?.stopAndSave(
=======
        await _evidenceRecorder?.stopAndSave(
>>>>>>> origin/develop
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
<<<<<<< HEAD
=======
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
>>>>>>> origin/develop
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

  DeviceLocation? _preferPosition(
    DeviceLocation? fresh,
    DeviceLocation? lastKnown,
  ) {
    return fresh ?? lastKnown;
  }

  void _handleConnectivityChanged(bool online) {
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
<<<<<<< HEAD
    if (_evidenceRepository != null) {
      unawaited(_evidenceRepository.dispose());
=======
    if (_evidenceRecorder != null) {
      unawaited(_evidenceRecorder.dispose());
>>>>>>> origin/develop
    }
    super.dispose();
  }
}
