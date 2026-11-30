import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';

import '../constants/storage_constants.dart';
import '../data/repositories/sos_repository.dart';
import '../data/repositories/sos_countdown_timer_repository.dart';
import '../data/repositories/sos_shortcut_repository.dart';
import '../data/repositories/remote_failure.dart';
import '../data/remote/api_client.dart';
import '../models/sos_shortcut_model.dart';
import '../models/sos_model.dart';
import '../services/location_service.dart';
import '../services/emergency_contact_dispatcher.dart';
import '../services/sos_evidence_recorder.dart';
import '../services/sync_service.dart';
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
    SyncService? syncService,
    SosEvidenceRecorder? evidenceRecorder,
    EmergencyContactDispatcher? emergencyContactDispatcher,
    SosShortcutRepository? shortcutRepository,
    this.onCriticalChanged,
    SosCountdownTimerRepository? countdownTimerRepository,
    DateTime Function()? locationNow,
  ]) : _syncService = syncService ?? SyncService(),
       _evidenceRecorder = evidenceRecorder,
       _emergencyContactDispatcher = emergencyContactDispatcher,
       _shortcutRepository = shortcutRepository,
       _countdownTimerRepository = countdownTimerRepository,
       _locationNow = locationNow ?? DateTime.now {
    _syncService.start(
      operation: _synchronizePendingRequests,
      shouldSynchronize: () => !_disposed && _initializedOwnerUserId != null,
    );
  }

  final void Function(bool)? onCriticalChanged;
  bool readyForPrefetch = false;
  bool get isCritical =>
      triggerState == SosTriggerState.countingDown ||
      triggerState == SosTriggerState.saving ||
      syncState == SosSyncState.pending ||
      syncState == SosSyncState.syncing;

  static const defaultCountdownSeconds = 5;

  final SosRepository _repository;
  final LocationService _locationService;
  final SyncService _syncService;
  final SosEvidenceRecorder? _evidenceRecorder;
  final EmergencyContactDispatcher? _emergencyContactDispatcher;
  final SosShortcutRepository? _shortcutRepository;
  final SosCountdownTimerRepository? _countdownTimerRepository;

  SosTriggerState triggerState = SosTriggerState.idle;
  SosSyncState syncState = SosSyncState.idle;
  int countdown = defaultCountdownSeconds;
  String? lastSosId;
  String? errorMessage;
  String? syncErrorMessage;
  String? recordingErrorMessage;
  String? emergencyContactMessage;
  List<SosShortcutItem?> shortcuts = SosShortcutItem.defaults();
  bool shortcutsLoading = false;
  String? shortcutErrorMessage;
  int? savedCountdownTimerSeconds;
  bool countdownTimerLoaded = false;
  String? countdownTimerErrorMessage;
  bool isSosActive = false;
  bool isRecordingEvidence = false;
  bool isStoppingSos = false;
  double? activeLatitude;
  double? activeLongitude;
  SosModel? activeSos;
  bool activeSosAccepted = false;
  int activeSupporterCount = 0;
  String? latestSupporterName;
  List<SosTrackingSupporter> activeSupporters = const [];
  List<SosTrackingAdditionalRescueRequest> activeAdditionalRescueRequests =
      const [];
  bool supportTrackingBusy = false;
  String? supportTrackingError;
  SosCompletionConfirmation? completionConfirmation;
  bool completionDecisionBusy = false;
  String? completionDecisionError;
  final Set<String> _acceptedNotificationIds = <String>{};
  int _activationSerial = 0;
  int get activationSerial => _activationSerial;
  String? _activeOwnerUserId;
  int _attemptSerial = 0;
  int _shortcutRevision = 0;
  bool _disposed = false;
  String? _initializedOwnerUserId;

  final DateTime Function() _locationNow;

  static const sosLocationInterval = Duration(seconds: 5);
  StreamSubscription<Position>? _sosLocationSubscription;
  Timer? _sosLocationTimer;
  Position? _pendingSosLocation;
  DateTime? _lastSosLocationAttemptAt;
  DateTime? activeLocationCapturedAt;
  String? locationUpdateError;
  int _sosLocationGeneration = 0;
  bool _sosLocationBusy = false;
  bool _sosLocationRejected = false;

  bool get canCancel => triggerState == SosTriggerState.countingDown;
  String? get initializedOwnerUserId => _initializedOwnerUserId;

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
      await _loadCountdownTimer(ownerUserId);
      if (_disposed || _initializedOwnerUserId != ownerUserId) return;
      await _loadShortcuts(ownerUserId);
      if (_disposed || _initializedOwnerUserId != ownerUserId) return;
      final active = await _repository.getActiveRequests();
      if (_disposed || _initializedOwnerUserId != ownerUserId) return;
      if (active.isNotEmpty) {
        final latest = active.first;
        activeSos = latest;
        activeSosAccepted = false;
        activeSupporterCount = 0;
        activeSupporters = const [];
        activeAdditionalRescueRequests = const [];
        lastSosId = latest.id;
        _activeOwnerUserId = latest.ownerUserId;
        isSosActive = true;
        triggerState = SosTriggerState.saved;
        activeLatitude = latest.latitude;
        activeLongitude = latest.longitude;
      }
      readyForPrefetch = true;
      _notify();
      await synchronizePendingRequests();
      await refreshSupportStatus();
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
    _stopSosLocationTracking();
    _initializedOwnerUserId = ownerUserId;
    readyForPrefetch = false;
    _attemptSerial++;
    _shortcutRevision++;
    _syncService.invalidate();
    triggerState = SosTriggerState.idle;
    syncState = SosSyncState.idle;
    countdown = defaultCountdownSeconds;
    lastSosId = null;
    errorMessage = null;
    syncErrorMessage = null;
    recordingErrorMessage = null;
    emergencyContactMessage = null;
    shortcuts = SosShortcutItem.defaults();
    shortcutsLoading = false;
    shortcutErrorMessage = null;
    savedCountdownTimerSeconds = null;
    countdownTimerLoaded = false;
    countdownTimerErrorMessage = null;
    isSosActive = false;
    isRecordingEvidence = false;
    isStoppingSos = false;
    activeLatitude = null;
    activeLongitude = null;
    activeSos = null;
    activeSosAccepted = false;
    activeSupporterCount = 0;
    latestSupporterName = null;
    activeSupporters = const [];
    activeAdditionalRescueRequests = const [];
    supportTrackingBusy = false;
    supportTrackingError = null;
    completionConfirmation = null;
    completionDecisionBusy = false;
    completionDecisionError = null;
    _acceptedNotificationIds.clear();
    _activeOwnerUserId = null;
  }

  Future<void> _loadCountdownTimer(String ownerUserId) async {
    try {
      savedCountdownTimerSeconds = await _countdownTimerRepository
          ?.getDurationSeconds(ownerUserId);
      countdownTimerErrorMessage = null;
    } catch (error) {
      savedCountdownTimerSeconds = null;
      countdownTimerErrorMessage = _message(error);
    } finally {
      if (!_disposed && _initializedOwnerUserId == ownerUserId) {
        countdownTimerLoaded = true;
        _notify();
      }
    }
  }

  Future<void> saveCountdownTimerDuration(int seconds) async {
    if (seconds < 1 || seconds > 24 * 60 * 60) {
      throw ArgumentError.value(
        seconds,
        'seconds',
        'Countdown duration must be between 1 second and 24 hours.',
      );
    }
    final ownerUserId = _initializedOwnerUserId;
    if (ownerUserId == null) {
      throw StateError('No signed-in user is available for this timer.');
    }

    await _countdownTimerRepository?.saveDurationSeconds(ownerUserId, seconds);
    if (_disposed || _initializedOwnerUserId != ownerUserId) return;
    savedCountdownTimerSeconds = seconds;
    countdownTimerLoaded = true;
    countdownTimerErrorMessage = null;
    _notify();
  }

  Future<void> deleteCountdownTimer() async {
    final ownerUserId = _initializedOwnerUserId;
    if (ownerUserId == null) {
      throw StateError('No signed-in user is available for this timer.');
    }

    await _countdownTimerRepository?.deleteDuration(ownerUserId);
    if (_disposed || _initializedOwnerUserId != ownerUserId) return;
    savedCountdownTimerSeconds = null;
    countdownTimerLoaded = true;
    countdownTimerErrorMessage = null;
    _notify();
  }

  Future<void> _loadShortcuts(String ownerUserId) async {
    final repository = _shortcutRepository;
    if (repository == null) return;
    final revision = _shortcutRevision;
    shortcutsLoading = true;
    shortcutErrorMessage = null;
    _notify();
    try {
      final saved = await repository.getByOwner(ownerUserId);
      if (_disposed ||
          _initializedOwnerUserId != ownerUserId ||
          revision != _shortcutRevision) {
        return;
      }
      shortcuts = List<SosShortcutItem?>.unmodifiable(
        saved ?? SosShortcutItem.defaults(),
      );
    } catch (error) {
      if (_disposed ||
          _initializedOwnerUserId != ownerUserId ||
          revision != _shortcutRevision) {
        return;
      }
      shortcutErrorMessage = _message(error);
    } finally {
      if (!_disposed &&
          _initializedOwnerUserId == ownerUserId &&
          revision == _shortcutRevision) {
        shortcutsLoading = false;
        _notify();
      }
    }
  }

  Future<void> saveShortcuts(List<SosShortcutItem?> nextShortcuts) async {
    _shortcutRevision++;
    shortcutsLoading = false;
    final normalized = List<SosShortcutItem?>.generate(
      4,
      (index) => index < nextShortcuts.length ? nextShortcuts[index] : null,
    );
    final repository = _shortcutRepository;
    if (repository == null) {
      shortcuts = List.unmodifiable(normalized);
      _notify();
      return;
    }

    final currentUser = await _repository.getCurrentUser();
    if (currentUser == null) {
      // Unauthenticated preview/test shells have no owner to persist against.
      shortcuts = List.unmodifiable(normalized);
      _notify();
      return;
    }
    if (_initializedOwnerUserId == null) {
      _initializedOwnerUserId = currentUser.id;
    } else if (_initializedOwnerUserId != currentUser.id) {
      throw StateError(
        'Your sign-in session has changed. Please sign in again.',
      );
    }
    shortcutErrorMessage = null;
    try {
      await repository.saveForOwner(currentUser, normalized);
    } catch (error) {
      shortcutErrorMessage = _message(error);
      _notify();
      rethrow;
    }
    if (_disposed || _initializedOwnerUserId != currentUser.id) return;
    shortcuts = List.unmodifiable(normalized);
    _notify();
  }

  Future<bool> requestRecordingPermission() async {
    final recorder = _evidenceRecorder;
    return recorder != null && await recorder.requestPermission();
  }

  Future<void> startTrigger({
    String? shortcut,
    bool? notifyContacts,
    bool? notifySafetyCircle,
    bool? useContactSettings,
    bool? autoRecordEvidence,
    int? countdownSecondsOverride,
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
          'No profile was found on this device. Please sign in again before sending an SOS.',
        );
      }

      final configuredCountdown =
          (countdownSecondsOverride ?? profile.countdownSeconds).clamp(0, 30);
      final shouldRecordEvidence =
          autoRecordEvidence ?? profile.autoRecordEvidence;
      final shouldNotifyContacts = notifyContacts ?? profile.notifyContacts;
      final shouldNotifySafetyCircle =
          notifySafetyCircle ?? profile.notifySafetyCircle;
      final shouldUseContactSettings =
          useContactSettings ?? profile.useContactSettings;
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
                'Microphone permission was denied. SOS remains active without audio recording.';
          }
        } catch (_) {
          isRecordingEvidence = false;
          recordingErrorMessage =
              'Unable to start recording. SOS remains active.';
        }
        _notify();
      }

      final lastLocation = await lastLocationFuture;
      final freshLocation = await freshLocationFuture;
      if (attempt != _attemptSerial || _disposed) return;

      final position = _preferPosition(freshLocation, lastLocation);
      if (position == null) {
        throw StateError(
          'Unable to determine your location for SOS. Please enable location permission.',
        );
      }
      final now = DateTime.now().toUtc();
      final settingsSnapshot = <String, Object?>{
        'snapshotVersion': 1,
        'countdownSeconds': configuredCountdown,
        'autoRecordEvidence': shouldRecordEvidence,
        'notifyContacts': shouldNotifyContacts,
        'notifySafetyCircle': shouldNotifySafetyCircle,
        'useContactSettings': shouldUseContactSettings,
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
      activeSos = sos;
      activeSosAccepted = false;
      activeSupporterCount = 0;
      latestSupporterName = null;
      activeSupporters = const [];
      activeAdditionalRescueRequests = const [];
      supportTrackingBusy = false;
      supportTrackingError = null;
      _acceptedNotificationIds.clear();
      _activationSerial++;
      _activeOwnerUserId = profile.id;
      isSosActive = true;
      activeLatitude = position.latitude;
      activeLongitude = position.longitude;
      triggerState = SosTriggerState.saved;
      syncState = SosSyncState.pending;
      _notify();
      unawaited(synchronizePendingRequests());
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
          'Unable to send SMS messages or start a call automatically.';
    }
    _notify();
  }

  Future<void> stopActiveSos({
    String reasonCode = 'safe',
    String? reasonDetail,
  }) async {
    if (!isSosActive || isStoppingSos) return;
    final sosId = lastSosId;
    final ownerUserId = _activeOwnerUserId;
    isStoppingSos = true;
    _stopSosLocationTracking();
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
          'SOS stopped, but the audio recording could not be saved: ${error.toString().replaceFirst('Bad state: ', '')}';
    } finally {
      try {
        if (sosId != null) {
          await _repository.enqueueClose(
            sosId,
            DateTime.now().toUtc(),
            reasonCode: reasonCode,
            reasonDetail: reasonDetail,
          );
        }
        syncState = SosSyncState.pending;
        syncErrorMessage = null;
      } catch (error) {
        syncState = SosSyncState.retryPending;
        syncErrorMessage = _message(error);
      }
      isRecordingEvidence = false;
      isSosActive = false;
      activeLatitude = null;
      activeLongitude = null;
      activeSos = null;
      activeSosAccepted = false;
      activeSupporterCount = 0;
      latestSupporterName = null;
      activeSupporters = const [];
      activeAdditionalRescueRequests = const [];
      supportTrackingBusy = false;
      supportTrackingError = null;
      _acceptedNotificationIds.clear();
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

  Future<void> synchronizePendingRequests() => _syncService.synchronize();

  void receiveSupporterAccepted({
    required String notificationId,
    String? sosRequestId,
    String? supporterName,
  }) {
    if (!isSosActive || lastSosId == null) return;
    if (sosRequestId != null && !_matchesActiveSos(sosRequestId)) return;
    if (!_acceptedNotificationIds.add(notificationId)) return;
    if (activeSupporterCount == 0) activeSupporterCount = 1;
    activeSosAccepted = true;
    final normalizedName = supporterName?.trim();
    if (normalizedName != null && normalizedName.isNotEmpty) {
      latestSupporterName = normalizedName;
    }
    _notify();
    unawaited(refreshSupportStatus());
  }

  void receiveRescueStatusChanged(String sosRequestId) {
    if (!isSosActive || !_matchesActiveSos(sosRequestId)) return;
    unawaited(refreshSupportStatus());
  }

  bool _matchesActiveSos(String sosRequestId) =>
      lastSosId == sosRequestId || activeSos?.serverSosId == sosRequestId;

  Future<SosCompletionConfirmation?> loadCompletionConfirmation(
    String sosRequestId,
  ) async {
    final trackingRepository = _repository is SosTrackingRepository
        ? _repository as SosTrackingRepository
        : null;
    if (trackingRepository == null) return null;
    final tracking = await trackingRepository.getTracking(sosRequestId);
    if (_disposed) return null;
    completionConfirmation = tracking.completionConfirmation;
    _notify();
    return completionConfirmation;
  }

  Future<SosCompletionDecision> confirmCompletion(String sosRequestId) async {
    final trackingRepository = _repository is SosTrackingRepository
        ? _repository as SosTrackingRepository
        : throw UnsupportedError('SOS completion confirmation is unavailable.');
    completionDecisionBusy = true;
    completionDecisionError = null;
    _notify();
    try {
      final decision = await trackingRepository.confirmCompletion(sosRequestId);
      await _finishServerCompletedSos(sosRequestId);
      return decision;
    } catch (error) {
      completionDecisionError = _message(error);
      rethrow;
    } finally {
      completionDecisionBusy = false;
      _notify();
    }
  }

  Future<SosCompletionDecision> continueSupport(
    String sosRequestId, {
    required String reason,
    String? description,
    String? imagePath,
  }) async {
    final trackingRepository = _repository is SosTrackingRepository
        ? _repository as SosTrackingRepository
        : throw UnsupportedError('SOS completion confirmation is unavailable.');
    completionDecisionBusy = true;
    completionDecisionError = null;
    _notify();
    try {
      final decision = await trackingRepository.continueSupport(
        sosRequestId,
        reason: reason,
        description: description,
        imagePath: imagePath,
      );
      if (decision.sosStatus == 'resolved') {
        await _finishServerCompletedSos(sosRequestId);
      } else {
        completionConfirmation = null;
        await refreshSupportStatus();
      }
      return decision;
    } catch (error) {
      completionDecisionError = _message(error);
      rethrow;
    } finally {
      completionDecisionBusy = false;
      _notify();
    }
  }

  Future<void> _finishServerCompletedSos(String sosRequestId) async {
    await _repository.markCompletedByServer(sosRequestId);
    if (!_matchesActiveSos(sosRequestId)) return;
    isSosActive = false;
    activeLatitude = null;
    activeLongitude = null;
    activeSos = null;
    activeSosAccepted = false;
    activeSupporterCount = 0;
    latestSupporterName = null;
    activeSupporters = const [];
    activeAdditionalRescueRequests = const [];
    completionConfirmation = null;
    supportTrackingBusy = false;
    supportTrackingError = null;
    _activeOwnerUserId = null;
    lastSosId = null;
    _notify();
  }

  Future<void> receiveCompletionClosed(String sosRequestId) async {
    if (!_matchesActiveSos(sosRequestId)) return;
    await _finishServerCompletedSos(sosRequestId);
  }

  Future<void> refreshSupportStatus() async {
    if (!isSosActive || lastSosId == null || _disposed || supportTrackingBusy) {
      return;
    }
    final sosId = lastSosId!;
    supportTrackingBusy = true;
    _notify();
    try {
      final trackingRepository = _repository is SosTrackingRepository
          ? _repository as SosTrackingRepository
          : null;
      if (trackingRepository == null) {
        throw UnsupportedError('SOS tracking is unavailable.');
      }
      final serverSosId = activeSos?.serverSosId;
      // Track only after this SOS has a persisted server acknowledgement.
      if (serverSosId == null) {
        supportTrackingBusy = false;
        _notify();
        return;
      }
      final tracking = await trackingRepository.getTracking(serverSosId);
      if (_disposed || !isSosActive || lastSosId != sosId) {
        supportTrackingBusy = false;
        return;
      }
      activeSupporters = tracking.supporters
          .where(
            (supporter) => [
              'accepted',
              'en_route',
              'arrived',
              'reserved',
              'pending_review',
            ].contains(supporter.status.toLowerCase()),
          )
          .toList(growable: false);
      activeAdditionalRescueRequests = tracking.additionalRescueRequests;
      completionConfirmation = tracking.completionConfirmation;
      supportTrackingError = null;
      activeSupporterCount = tracking.acceptedSupporterCount > 0
          ? tracking.acceptedSupporterCount
          : activeSupporters.length;
      activeSosAccepted = activeSupporterCount > 0;
      latestSupporterName = activeSupporters.isEmpty
          ? null
          : activeSupporters.last.supporterName;
      supportTrackingBusy = false;
      _notify();
      return;
    } catch (error) {
      if (_disposed || !isSosActive || lastSosId != sosId) {
        supportTrackingBusy = false;
        return;
      }
      final status = error is ApiException ? error.statusCode : null;
      supportTrackingError = switch (status) {
        401 => 'Your session expired. Sign in again to refresh SOS tracking.',
        403 => 'This account cannot access tracking for this SOS (HTTP 403).',
        404 => 'The server could not find this SOS for tracking (HTTP 404).',
        429 => 'Too many tracking requests. Please wait before retrying.',
        int code when code >= 500 =>
          'The server could not load SOS tracking. Please retry.',
        _ =>
          error is FormatException || error is TypeError
              ? 'The server returned invalid SOS tracking data. Please retry.'
              : 'Supporter information could not be refreshed. Please check your connection and retry.',
      };
      debugPrint('SOS tracking refresh failed: ${error.runtimeType}');
      // Fall back to the map summary for compatibility during API upgrades.
    }
    try {
      final visibleRequests = await _repository.getVisibleActiveRequests();
      if (_disposed || !isSosActive || lastSosId != sosId) return;
      ActiveSosMapItem? matching;
      for (final request in visibleRequests) {
        if (request.id == sosId || request.id == activeSos?.serverSosId) {
          matching = request;
          break;
        }
      }
      if (matching == null) return;
      activeSupporterCount = matching.acceptedSupporterCount;
      activeSosAccepted = activeSupporterCount > 0;
      if (!activeSosAccepted) {
        latestSupporterName = null;
        activeSupporters = const [];
        activeAdditionalRescueRequests = const [];
        completionConfirmation = null;
      }
      _notify();
    } catch (error) {
      debugPrint('SOS tracking fallback failed: ${error.runtimeType}');
      // The realtime notification still updates the screen while this refresh
      // remains best-effort for reconnect and app restart recovery.
    } finally {
      supportTrackingBusy = false;
      _notify();
    }
  }

  Future<void> _synchronizePendingRequests() async {
    final ownerUserId = _initializedOwnerUserId;
    if (ownerUserId == null) return;
    syncState = SosSyncState.syncing;
    _notify();
    try {
      final count = await _repository.synchronizePendingRequests();
      if (!_isCurrentOwner(ownerUserId)) return;
      final activeId = lastSosId;
      if (isSosActive && activeId != null) {
        final requests = await _repository.getActiveRequests();
        if (!_isCurrentOwner(ownerUserId)) return;
        if (isSosActive && lastSosId == activeId) {
          for (final request in requests) {
            if (request.id == activeId) {
              activeSos = request;
              break;
            }
          }
        }
      }
      final lastError = lastSosId == null
          ? null
          : await _repository.getLastSyncError(lastSosId!);
      if (!_isCurrentOwner(ownerUserId)) return;
      if (count > 0) {
        syncState = SosSyncState.success;
        syncErrorMessage = null;
        unawaited(refreshSupportStatus());
      } else if (lastError != null) {
        final permanentlyFailed =
            lastSosId != null &&
            await _repository.hasPermanentFailure(lastSosId!);
        if (!_isCurrentOwner(ownerUserId)) return;
        syncState = permanentlyFailed
            ? SosSyncState.permanentFailure
            : SosSyncState.retryPending;
        syncErrorMessage = lastError;
      } else {
        syncState = SosSyncState.idle;
        syncErrorMessage = null;
      }
      _notify();
    } catch (error) {
      if (!_isCurrentOwner(ownerUserId)) return;
      syncState = SosSyncState.retryPending;
      syncErrorMessage = _message(error);
      _notify();
    } finally {
      if (_isCurrentOwner(ownerUserId)) {
        unawaited(_scheduleRetryIfNeeded(ownerUserId));
      }
    }
  }

  String _message(Object error) => remoteFailureMessage(error);

  Future<void> _scheduleRetryIfNeeded(String ownerUserId) async {
    _syncService.cancelRetry();
    if (!_isCurrentOwner(ownerUserId) ||
        syncState != SosSyncState.retryPending) {
      return;
    }
    if (!await _repository.hasRetryablePendingRequests() ||
        !_isCurrentOwner(ownerUserId)) {
      return;
    }
    _syncService.scheduleRetry();
  }

  bool _isCurrentOwner(String ownerUserId) =>
      !_disposed && _initializedOwnerUserId == ownerUserId;

  Position? _preferPosition(Position? fresh, Position? lastKnown) {
    return fresh ?? lastKnown;
  }

  void _syncSosLocationTracking() {
    if (_disposed || !isSosActive || isStoppingSos) {
      _stopSosLocationTracking();
      return;
    }
    if (_repository is! SosLocationRepository || _sosLocationRejected) return;
    if (_sosLocationTimer != null) {
      unawaited(_sendPendingSosLocation());
      return;
    }
    activeLocationCapturedAt = activeSos?.locationCapturedAt;
    final generation = _sosLocationGeneration;
    _sosLocationTimer = Timer.periodic(sosLocationInterval, (_) {
      if (_sosLocationSubscription == null) _listenToSosLocation(generation);
      unawaited(_sendPendingSosLocation());
    });
    _listenToSosLocation(generation);
  }

  void _listenToSosLocation(int generation) {
    try {
      _sosLocationSubscription = _locationService.watchSosPosition().listen(
        (position) {
          if (_disposed ||
              generation != _sosLocationGeneration ||
              !isSosActive) {
            return;
          }
          final now = _locationNow();
          if (!position.latitude.isFinite ||
              !position.longitude.isFinite ||
              position.latitude < -90 ||
              position.latitude > 90 ||
              position.longitude < -180 ||
              position.longitude > 180 ||
              !position.accuracy.isFinite ||
              position.accuracy < 0 ||
              now.difference(position.timestamp) > const Duration(minutes: 5) ||
              position.timestamp.difference(now) > const Duration(minutes: 1) ||
              (activeLocationCapturedAt != null &&
                  !position.timestamp.isAfter(activeLocationCapturedAt!))) {
            return;
          }
          _pendingSosLocation = position;
          activeLatitude = position.latitude;
          activeLongitude = position.longitude;
          activeLocationCapturedAt = position.timestamp;
          _notify();
        },
        onError: (Object error) {
          if (_disposed || generation != _sosLocationGeneration) return;
          locationUpdateError =
              'Unable to read your SOS location. Check GPS and location permission.';
          unawaited(_sosLocationSubscription?.cancel());
          _sosLocationSubscription = null;
          _notify();
        },
        onDone: () {
          if (generation == _sosLocationGeneration) {
            _sosLocationSubscription = null;
          }
        },
      );
    } catch (_) {
      locationUpdateError =
          'Unable to read your SOS location. Check GPS and location permission.';
    }
  }

  Future<void> _sendPendingSosLocation() async {
    final position = _pendingSosLocation;
    final sos = activeSos;
    final repository = _repository;
    if (_disposed ||
        !isSosActive ||
        isStoppingSos ||
        _sosLocationBusy ||
        _sosLocationRejected ||
        position == null ||
        sos?.serverSosId == null ||
        repository is! SosLocationRepository) {
      return;
    }
    final now = _locationNow();
    if (now.difference(position.timestamp) > const Duration(minutes: 5)) return;
    if (_lastSosLocationAttemptAt != null &&
        now.difference(_lastSosLocationAttemptAt!) < sosLocationInterval) {
      return;
    }
    final generation = _sosLocationGeneration;
    _lastSosLocationAttemptAt = now;
    _sosLocationBusy = true;
    try {
      await (repository as SosLocationRepository).updateLocation(
        sos!.id,
        latitude: position.latitude,
        longitude: position.longitude,
        accuracyM: position.accuracy,
        capturedAt: position.timestamp,
      );
      if (_disposed || generation != _sosLocationGeneration) return;
      if (identical(position, _pendingSosLocation)) _pendingSosLocation = null;
      locationUpdateError = null;
    } catch (error) {
      if (_disposed || generation != _sosLocationGeneration) return;
      // Keep the newest sample for the next attempt after a transport failure.
      locationUpdateError =
          'Your SOS location could not be sent. Check your connection; the app will retry.';
      if (error is ApiException &&
          const [400, 403, 404, 409].contains(error.statusCode)) {
        _stopSosLocationTracking();
        _sosLocationRejected = true;
        locationUpdateError =
            'Live SOS location updates were rejected. Refresh the SOS status.';
        _notify();
      }
    } finally {
      if (!_disposed && generation == _sosLocationGeneration) {
        _sosLocationBusy = false;
        _notify();
      }
    }
  }

  void _stopSosLocationTracking() {
    _sosLocationGeneration++;
    unawaited(_sosLocationSubscription?.cancel());
    _sosLocationSubscription = null;
    _sosLocationTimer?.cancel();
    _sosLocationTimer = null;
    _pendingSosLocation = null;
    _lastSosLocationAttemptAt = null;
    activeLocationCapturedAt = null;
    locationUpdateError = null;
    _sosLocationBusy = false;
    _sosLocationRejected = false;
  }

  void _notify() {
    if (!_disposed) {
      _syncSosLocationTracking();
      onCriticalChanged?.call(isCritical);
      notifyListeners();
    }
  }

  @override
  void dispose() {
    _stopSosLocationTracking();
    _disposed = true;
    _attemptSerial++;
    _syncService.dispose();
    if (_evidenceRecorder != null) {
      unawaited(_evidenceRecorder.dispose());
    }
    super.dispose();
  }
}
