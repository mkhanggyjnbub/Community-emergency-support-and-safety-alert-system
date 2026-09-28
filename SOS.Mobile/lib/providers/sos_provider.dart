import 'dart:async';

import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';

import '../constants/storage_constants.dart';
import '../data/repositories/sos_repository.dart';
import '../models/sos_model.dart';
import '../services/location_service.dart';
import '../services/sos_evidence_recorder.dart';
import '../services/storage_service.dart';
import '../utils/uuid_v7.dart';

enum SosTriggerState { idle, countingDown, saving, saved, error }

enum SosSyncState { idle, pending, syncing, success, retryPending }

class SosProvider extends ChangeNotifier {
  SosProvider(
    this._repository,
    this._storageService,
    this._locationService, [
    Connectivity? connectivity,
    SosEvidenceRecorder? evidenceRecorder,
  ]) : _evidenceRecorder = evidenceRecorder {
    _connectivitySubscription = connectivity?.onConnectivityChanged.listen(
      _handleConnectivityChanged,
    );
  }

  static const defaultCountdownSeconds = 5;

  final SosRepository _repository;
  final StorageService _storageService;
  final LocationService _locationService;
  final SosEvidenceRecorder? _evidenceRecorder;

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
  StreamSubscription<List<ConnectivityResult>>? _connectivitySubscription;

  bool get canCancel => triggerState == SosTriggerState.countingDown;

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

    final profileFuture = _storageService.readCurrentUser();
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

      if (profile.autoRecordEvidence && _evidenceRecorder != null) {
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
      isRecordingEvidence = false;
      isSosActive = false;
      isStoppingSos = false;
      _activeOwnerUserId = null;
      _notify();
    }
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
      syncState = count > 0 ? SosSyncState.success : SosSyncState.retryPending;
      if (count == 0 && lastSosId != null) {
        syncErrorMessage = await _repository.getLastSyncError(lastSosId!);
      } else {
        syncErrorMessage = null;
      }
      _notify();
    } finally {
      _syncInProgress = false;
    }
  }

  Future<void> _syncSavedRequest(String sosId) async {
    syncState = SosSyncState.syncing;
    _notify();
    final success = await _repository.trySyncRequest(sosId);
    if (_disposed || lastSosId != sosId) return;
    syncErrorMessage = success
        ? null
        : await _repository.getLastSyncError(sosId);
    if (_disposed || lastSosId != sosId) return;
    syncState = success ? SosSyncState.success : SosSyncState.retryPending;
    _notify();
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
    unawaited(_connectivitySubscription?.cancel());
    if (_evidenceRecorder != null) {
      unawaited(_evidenceRecorder.dispose());
    }
    super.dispose();
  }
}
