import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/evidence_repository.dart';
import '../models/app_failure.dart';
import '../models/evidence_draft.dart';
import '../models/evidence_model.dart';
import '../services/sync_service.dart';
import 'connectivity_provider.dart';

enum EvidenceLoadState { idle, loading, loaded, error }

enum EvidenceSyncState { idle, pending, syncing, success, error }

class EvidenceProvider extends ChangeNotifier {
  EvidenceProvider(
    this._repository,
    this._connectivity, {
    SyncService? syncService,
  }) : _syncService = syncService ?? SyncService() {
    _connectivity.addListener(_onConnectivityChanged);
    _syncService.start(
      operation: _synchronizeInBackground,
      shouldSynchronize: () => isOnline && isUnlocked,
    );
  }

  final EvidenceRepository _repository;
  final ConnectivityProvider _connectivity;
  final SyncService _syncService;

  EvidenceAccessStatus? accessStatus;
  EvidenceLoadState listState = EvidenceLoadState.idle;
  EvidenceSyncState syncState = EvidenceSyncState.idle;
  List<EvidenceModel> items = const [];
  AppFailure? failure;
  AppFailure? syncFailure;
  String? _userId;
  String? _pin;
  String? _offlineUserId;
  String? _sessionUserId;
  int _sessionRevision = 0;
  bool _sessionBound = false;
  bool _disposed = false;
  int _listRevision = 0;

  bool get isUnlocked => _userId != null && _pin != null;
  bool get isOnline => _connectivity.isOnline;

  void bindSession(String? userId) {
    if (_sessionBound && _sessionUserId == userId) return;
    _sessionBound = true;
    _sessionUserId = userId;
    _sessionRevision++;
    _syncService.invalidate();
    _resetSensitiveState();
    _notify();
  }

  Future<void> loadAccess(String userId) async {
    final revision = _captureSession(userId);
    try {
      final loaded = await _repository.getAccess(userId);
      if (!_isCurrentSession(userId, revision)) return;
      accessStatus = loaded;
      failure = null;
    } on AppFailure catch (error) {
      if (!_isCurrentSession(userId, revision)) return;
      failure = error;
      rethrow;
    } finally {
      if (_isCurrentSession(userId, revision)) _notify();
    }
  }

  Future<void> createPin(String userId, String pin, String confirmation) async {
    final revision = _captureSession(userId);
    try {
      final created = await _repository.createPin(userId, pin, confirmation);
      if (!_isCurrentSession(userId, revision)) return;
      accessStatus = created;
      failure = null;
    } on AppFailure catch (error) {
      if (!_isCurrentSession(userId, revision)) return;
      failure = error;
      rethrow;
    } finally {
      if (_isCurrentSession(userId, revision)) _notify();
    }
  }

  Future<void> changePin(
    String userId,
    String currentPin,
    String newPin,
    String confirmation,
  ) async {
    final revision = _captureSession(userId);
    try {
      _ensureOnline();
      await _repository.changePin(userId, currentPin, newPin, confirmation);
      if (!_isCurrentSession(userId, revision)) return;
      lock();
      failure = null;
    } on AppFailure catch (error) {
      if (!_isCurrentSession(userId, revision)) return;
      failure = error;
      rethrow;
    } finally {
      if (_isCurrentSession(userId, revision)) _notify();
    }
  }

  Future<int> requestPinRecovery(String userId) async {
    final revision = _captureSession(userId);
    _ensureOnline();
    final expiresInSeconds = await _repository.requestPinRecovery(userId);
    if (!_isCurrentSession(userId, revision)) {
      throw StateError('Session changed.');
    }
    failure = null;
    return expiresInSeconds;
  }

  Future<String> verifyPinRecoveryOtp(String userId, String otp) async {
    final revision = _captureSession(userId);
    _ensureOnline();
    final token = await _repository.verifyPinRecoveryOtp(userId, otp);
    if (!_isCurrentSession(userId, revision)) {
      throw StateError('Session changed.');
    }
    failure = null;
    return token;
  }

  Future<void> resetPin(
    String userId,
    String recoveryToken,
    String newPin,
    String confirmation,
  ) async {
    final revision = _captureSession(userId);
    _ensureOnline();
    final status = await _repository.resetPin(
      userId,
      recoveryToken,
      newPin,
      confirmation,
    );
    if (!_isCurrentSession(userId, revision)) return;
    lock();
    accessStatus = status;
    failure = null;
    _notify();
  }

  Future<void> setAccess(String userId, bool enabled, {String? pin}) async {
    final revision = _captureSession(userId);
    try {
      await _repository.setAccess(userId, enabled, pin: pin);
      if (!_isCurrentSession(userId, revision)) return;
      accessStatus = EvidenceAccessStatus(
        isEnabled: enabled,
        hasPin: accessStatus?.hasPin ?? enabled,
        lockedUntil: accessStatus?.lockedUntil,
      );
      if (!enabled) lock();
      failure = null;
    } on AppFailure catch (error) {
      if (!_isCurrentSession(userId, revision)) return;
      failure = error;
      rethrow;
    } finally {
      if (_isCurrentSession(userId, revision)) _notify();
    }
  }

  Future<void> unlock(String userId, String pin) async {
    final revision = _captureSession(userId);
    listState = EvidenceLoadState.loading;
    failure = null;
    notifyListeners();
    try {
      await unlockForDetail(userId, pin);
      if (!_isCurrentSession(userId, revision)) return;
      final loaded = await _repository.getAll(userId);
      if (!_isCurrentSession(userId, revision)) return;
      items = loaded;
      listState = EvidenceLoadState.loaded;
      unawaited(_requestSynchronization(force: true));
    } on AppFailure catch (error) {
      if (!_isCurrentSession(userId, revision)) return;
      failure = error;
      listState = EvidenceLoadState.error;
      rethrow;
    } finally {
      if (_isCurrentSession(userId, revision)) _notify();
    }
  }

  Future<void> unlockForDetail(String userId, String pin) async {
    final revision = _captureSession(userId);
    _ensureOnline();
    await _repository.verifyPin(userId, pin);
    if (!_isCurrentSession(userId, revision)) return;
    _userId = userId;
    _pin = pin;
    _offlineUserId = userId;
    failure = null;
    _notify();
    unawaited(_requestSynchronization(force: true));
  }

  Future<void> reload() async {
    _ensureOnline();
    final userId = _userId ?? _offlineUserId;
    if (userId == null) throw StateError('Evidence user is unavailable.');
    final revision = ++_listRevision;
    listState = EvidenceLoadState.loading;
    notifyListeners();
    try {
      final refreshed = await _repository.getAll(userId);
      if (revision != _listRevision) return;
      items = refreshed;
      failure = null;
      listState = EvidenceLoadState.loaded;
      unawaited(_requestSynchronization(force: true));
    } on AppFailure catch (error) {
      if (revision != _listRevision) return;
      failure = error;
      listState = EvidenceLoadState.error;
      rethrow;
    } finally {
      if (revision == _listRevision) notifyListeners();
    }
  }

  Future<EvidenceModel> save(EvidenceDraft draft) async {
    _ensureSosAttachmentsUnchanged(draft);
    if (!isOnline && draft.initial != null) {
      throw const AppFailure(
        FailureKind.network,
        'Reconnect before editing existing evidence.',
      );
    }
    try {
      final userId = _userId ?? _offlineUserId;
      if (userId == null) throw StateError('Evidence user is unavailable.');
      final revision = _captureSession(userId);
      final saved = await _repository.save(userId, draft);
      if (!_isCurrentSession(userId, revision)) {
        throw StateError('Session changed.');
      }
      _listRevision++;
      items = [
        saved,
        ...items.where((item) => item.evidenceGroupId != saved.evidenceGroupId),
      ];
      failure = null;
      listState = EvidenceLoadState.loaded;
      syncState = saved.isPending
          ? EvidenceSyncState.pending
          : EvidenceSyncState.success;
      notifyListeners();
      if (isOnline && isUnlocked) {
        unawaited(_requestSynchronization(force: true));
      }
      return saved;
    } on AppFailure catch (error) {
      failure = error;
      notifyListeners();
      rethrow;
    }
  }

  void _ensureSosAttachmentsUnchanged(EvidenceDraft draft) {
    final initial = draft.initial;
    if (initial == null || initial.sourceType.toUpperCase() != 'SOS') return;
    final expected = initial.attachments;
    final retained = draft.retainedAttachments;
    final unchanged =
        draft.localFilePaths.isEmpty &&
        expected.length == retained.length &&
        List.generate(expected.length, (index) => index).every((index) {
          final before = expected[index];
          final after = retained[index];
          return before.evidenceAttachmentId == after.evidenceAttachmentId &&
              before.mediaType == after.mediaType &&
              before.fileUrl == after.fileUrl &&
              before.fileSizeBytes == after.fileSizeBytes &&
              before.capturedAt == after.capturedAt &&
              before.sortOrder == after.sortOrder;
        });
    if (!unchanged) {
      throw const AppFailure(
        FailureKind.validation,
        'Files captured for SOS evidence cannot be changed or removed.',
      );
    }
  }

  Future<EvidenceDetailModel> getDetail(String groupId) {
    for (final item in items) {
      if (item.evidenceGroupId == groupId && item.isPending) {
        return Future.value(
          EvidenceDetailModel(activeVersion: item, versionHistory: [item]),
        );
      }
    }
    _ensureOnline();
    return _repository.getDetail(_requireUserId(), groupId, _requirePin());
  }

  Future<void> delete(String groupId) async {
    final userId = _userId ?? _offlineUserId;
    if (userId == null) throw StateError('Evidence user is unavailable.');
    final revision = _captureSession(userId);
    final localItem = items
        .where((item) => item.evidenceGroupId == groupId && item.isPending)
        .firstOrNull;
    if (localItem != null) {
      if (localItem.localEvidenceId == null) {
        throw StateError('Local Evidence owner is unavailable.');
      }
      await _repository.discardLocal(userId, localItem.localEvidenceId!);
    } else {
      _ensureOnline();
      await _repository.delete(_requireUserId(), groupId, _requirePin());
    }
    if (!_isCurrentSession(userId, revision)) return;
    items = items.where((item) => item.evidenceGroupId != groupId).toList();
    notifyListeners();
  }

  Future<List<int>> downloadFile(String fileUrl) {
    _ensureOnline();
    return _repository.downloadFile(fileUrl, _requirePin());
  }

  Future<void> loadOfflinePreview(String userId) async {
    final sessionRevision = _captureSession(userId);
    final revision = ++_listRevision;
    _offlineUserId = userId;
    final cached = await _repository.getCached(userId);
    if (revision != _listRevision ||
        !_isCurrentSession(userId, sessionRevision)) {
      return;
    }
    items = cached;
    listState = EvidenceLoadState.loaded;
    notifyListeners();
  }

  Future<void> loadList(String userId) async {
    final sessionRevision = _captureSession(userId);
    _ensureOnline();
    final revision = ++_listRevision;
    _offlineUserId = userId;
    listState = EvidenceLoadState.loading;
    failure = null;
    notifyListeners();
    try {
      final loaded = await _repository.getAll(userId);
      if (revision != _listRevision ||
          !_isCurrentSession(userId, sessionRevision)) {
        return;
      }
      items = loaded;
      listState = EvidenceLoadState.loaded;
    } on AppFailure catch (error) {
      if (revision != _listRevision ||
          !_isCurrentSession(userId, sessionRevision)) {
        return;
      }
      failure = error;
      listState = EvidenceLoadState.error;
      rethrow;
    } finally {
      if (revision == _listRevision &&
          _isCurrentSession(userId, sessionRevision)) {
        _notify();
      }
    }
  }

  void lock() {
    _syncService.invalidate();
    _resetSensitiveState();
    _notify();
  }

  void _resetSensitiveState() {
    _listRevision++;
    _forceNextSync = false;
    _userId = null;
    _pin = null;
    _offlineUserId = null;
    items = const [];
    accessStatus = null;
    listState = EvidenceLoadState.idle;
    syncState = EvidenceSyncState.idle;
    failure = null;
    syncFailure = null;
  }

  String _requireUserId() => _userId ?? (throw StateError('Evidence locked.'));
  String _requirePin() => _pin ?? (throw StateError('Evidence locked.'));

  void _ensureOnline() {
    if (!isOnline) {
      throw const AppFailure(
        FailureKind.network,
        'Evidence actions are unavailable while offline.',
      );
    }
  }

  void _onConnectivityChanged() {
    if (!isOnline && _offlineUserId != null) {
      unawaited(loadOfflinePreview(_offlineUserId!));
    }
    _notify();
  }

  Future<void> _requestSynchronization({bool force = false}) {
    _forceNextSync = _forceNextSync || force;
    return _syncService.synchronize();
  }

  bool _forceNextSync = false;

  Future<void> _synchronizeInBackground() async {
    if (!isOnline || !isUnlocked) return;
    final force = _forceNextSync;
    _forceNextSync = false;
    syncState = EvidenceSyncState.syncing;
    syncFailure = null;
    notifyListeners();
    final userId = _requireUserId();
    final pin = _requirePin();
    final sessionRevision = _captureSession(userId);
    try {
      await _repository.synchronizePending(
        userId,
        pin,
        force: force,
        onProgress: () => _refreshCachedSyncState(userId),
      );
      final refreshed = await _repository.getAll(userId);
      if (!isUnlocked ||
          _userId != userId ||
          !_isCurrentSession(userId, sessionRevision)) {
        return;
      }
      items = refreshed;
      failure = null;
      listState = EvidenceLoadState.loaded;
      syncState = items.any((item) => item.hasSyncFailed)
          ? EvidenceSyncState.error
          : items.any((item) => item.isRetryable)
          ? EvidenceSyncState.pending
          : EvidenceSyncState.success;
      if (syncState == EvidenceSyncState.error) {
        syncFailure = const AppFailure(
          FailureKind.validation,
          'Some Evidence items require your attention before they can sync.',
        );
      }
      notifyListeners();
    } catch (error) {
      if (isUnlocked &&
          _userId == userId &&
          _isCurrentSession(userId, sessionRevision)) {
        final cached = await _repository.getCached(userId);
        if (!isUnlocked ||
            _userId != userId ||
            !_isCurrentSession(userId, sessionRevision)) {
          return;
        }
        items = cached;
        syncFailure = error is AppFailure
            ? error
            : const AppFailure(
                FailureKind.server,
                'Evidence synchronization failed unexpectedly.',
              );
        syncState = EvidenceSyncState.error;
        notifyListeners();
      }
    } finally {
      if (isUnlocked &&
          _userId == userId &&
          _isCurrentSession(userId, sessionRevision)) {
        _schedulePendingRetry();
      }
    }
  }

  Future<void> _refreshCachedSyncState(String userId) async {
    final revision = _sessionRevision;
    final refreshed = await _repository.getCached(userId);
    if (!isUnlocked ||
        _userId != userId ||
        !_isCurrentSession(userId, revision)) {
      return;
    }
    items = refreshed;
    notifyListeners();
  }

  void _schedulePendingRetry() {
    _syncService.cancelRetry();
    if (!isOnline || !items.any((item) => item.isRetryable)) return;
    _syncService.scheduleRetry();
  }

  int _captureSession(String userId) {
    if (_sessionBound && _sessionUserId != userId) {
      throw StateError('Evidence does not belong to the active session.');
    }
    return _sessionRevision;
  }

  bool _isCurrentSession(String userId, int revision) =>
      !_disposed &&
      revision == _sessionRevision &&
      (!_sessionBound || _sessionUserId == userId);

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    _connectivity.removeListener(_onConnectivityChanged);
    _syncService.dispose();
    super.dispose();
  }
}
