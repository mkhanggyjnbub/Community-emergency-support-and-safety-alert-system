import 'dart:async';

import 'package:flutter/foundation.dart';

<<<<<<< HEAD
import '../data/repositories/connectivity_repository.dart';
=======
>>>>>>> origin/develop
import '../data/repositories/evidence_repository.dart';
import '../models/app_failure.dart';
import '../models/evidence_draft.dart';
import '../models/evidence_model.dart';
<<<<<<< HEAD
=======
import 'connectivity_provider.dart';
>>>>>>> origin/develop

enum EvidenceLoadState { idle, loading, loaded, error }

enum EvidenceSyncState { idle, pending, syncing, success, error }

class EvidenceProvider extends ChangeNotifier {
  EvidenceProvider(this._repository, this._connectivity) {
<<<<<<< HEAD
    _connectivitySubscription = _connectivity.statusChanges.listen(
      _onConnectivityChanged,
    );
    unawaited(_initializeConnectivity());
  }

  final EvidenceRepository _repository;
  final ConnectivityRepository _connectivity;
=======
    _connectivity.addListener(_onConnectivityChanged);
  }

  final EvidenceRepository _repository;
  final ConnectivityProvider _connectivity;
>>>>>>> origin/develop

  EvidenceAccessStatus? accessStatus;
  EvidenceLoadState listState = EvidenceLoadState.idle;
  EvidenceSyncState syncState = EvidenceSyncState.idle;
  List<EvidenceModel> items = const [];
  AppFailure? failure;
  AppFailure? syncFailure;
  String? _userId;
  String? _pin;
  String? _offlineUserId;
  bool _syncing = false;
  int _listRevision = 0;
  Timer? _retryTimer;
<<<<<<< HEAD
  StreamSubscription<bool>? _connectivitySubscription;
  bool _isOnline = true;
  bool _disposed = false;

  bool get isUnlocked => _userId != null && _pin != null;
  bool get isOnline => _isOnline;

  Future<void> _initializeConnectivity() async {
    final online = await _connectivity.checkIsOnline();
    if (_disposed) return;
    _onConnectivityChanged(online);
  }
=======

  bool get isUnlocked => _userId != null && _pin != null;
  bool get isOnline => _connectivity.isOnline;
>>>>>>> origin/develop

  Future<void> loadAccess(String userId) async {
    try {
      accessStatus = await _repository.getAccess(userId);
      failure = null;
    } on AppFailure catch (error) {
      failure = error;
      rethrow;
    } finally {
      notifyListeners();
    }
  }

  Future<void> createPin(String userId, String pin, String confirmation) async {
    try {
      accessStatus = await _repository.createPin(userId, pin, confirmation);
      failure = null;
    } on AppFailure catch (error) {
      failure = error;
      rethrow;
    } finally {
      notifyListeners();
    }
  }

  Future<void> setAccess(String userId, bool enabled, {String? pin}) async {
    try {
      await _repository.setAccess(userId, enabled, pin: pin);
      accessStatus = EvidenceAccessStatus(
        isEnabled: enabled,
        hasPin: accessStatus?.hasPin ?? enabled,
        lockedUntil: accessStatus?.lockedUntil,
      );
      if (!enabled) lock();
      failure = null;
    } on AppFailure catch (error) {
      failure = error;
      rethrow;
    } finally {
      notifyListeners();
    }
  }

  Future<void> unlock(String userId, String pin) async {
    listState = EvidenceLoadState.loading;
    failure = null;
    notifyListeners();
    try {
      await unlockForDetail(userId, pin);
      items = await _repository.getAll(userId);
      listState = EvidenceLoadState.loaded;
      unawaited(_synchronizeInBackground(force: true));
    } on AppFailure catch (error) {
      failure = error;
      listState = EvidenceLoadState.error;
      rethrow;
    } finally {
      notifyListeners();
    }
  }

  Future<void> unlockForDetail(String userId, String pin) async {
    _ensureOnline();
    await _repository.verifyPin(userId, pin);
    _userId = userId;
    _pin = pin;
    _offlineUserId = userId;
    failure = null;
    notifyListeners();
    unawaited(_synchronizeInBackground(force: true));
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
      unawaited(_synchronizeInBackground(force: true));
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
    if (!isOnline && draft.initial != null) {
      throw const AppFailure(
        FailureKind.network,
        'Reconnect before editing existing evidence.',
      );
    }
    try {
      final userId = _userId ?? _offlineUserId;
      if (userId == null) throw StateError('Evidence user is unavailable.');
      final saved = await _repository.save(userId, draft);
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
        unawaited(_synchronizeInBackground(force: true));
      }
      return saved;
    } on AppFailure catch (error) {
      failure = error;
      notifyListeners();
      rethrow;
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
    final localItem = items
        .where((item) => item.evidenceGroupId == groupId && item.isPending)
        .firstOrNull;
    if (localItem != null) {
      final userId = _userId ?? _offlineUserId;
      if (userId == null || localItem.localEvidenceId == null) {
        throw StateError('Local Evidence owner is unavailable.');
      }
      await _repository.discardLocal(userId, localItem.localEvidenceId!);
    } else {
      _ensureOnline();
      await _repository.delete(_requireUserId(), groupId, _requirePin());
    }
    items = items.where((item) => item.evidenceGroupId != groupId).toList();
    notifyListeners();
  }

  Future<List<int>> downloadFile(String fileUrl) {
    _ensureOnline();
    return _repository.downloadFile(fileUrl, _requirePin());
  }

  Future<void> loadOfflinePreview(String userId) async {
    final revision = ++_listRevision;
    _offlineUserId = userId;
    final cached = await _repository.getCached(userId);
    if (revision != _listRevision) return;
    items = cached;
    listState = EvidenceLoadState.loaded;
    notifyListeners();
  }

  Future<void> loadList(String userId) async {
    _ensureOnline();
    final revision = ++_listRevision;
    _offlineUserId = userId;
    listState = EvidenceLoadState.loading;
    failure = null;
    notifyListeners();
    try {
      final loaded = await _repository.getAll(userId);
      if (revision != _listRevision) return;
      items = loaded;
      listState = EvidenceLoadState.loaded;
    } on AppFailure catch (error) {
      if (revision != _listRevision) return;
      failure = error;
      listState = EvidenceLoadState.error;
      rethrow;
    } finally {
      if (revision == _listRevision) notifyListeners();
    }
  }

  void lock() {
    _listRevision++;
    _userId = null;
    _pin = null;
    _offlineUserId = null;
    _retryTimer?.cancel();
    items = const [];
    listState = EvidenceLoadState.idle;
    syncState = EvidenceSyncState.idle;
    failure = null;
    syncFailure = null;
    notifyListeners();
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

<<<<<<< HEAD
  void _onConnectivityChanged(bool online) {
    if (_disposed || online == _isOnline) return;
    _isOnline = online;
=======
  void _onConnectivityChanged() {
>>>>>>> origin/develop
    if (isOnline && isUnlocked) {
      unawaited(_synchronizeInBackground(force: true));
    } else if (!isOnline && _offlineUserId != null) {
      unawaited(loadOfflinePreview(_offlineUserId!));
    }
    notifyListeners();
  }

  Future<void> _synchronizeInBackground({bool force = false}) async {
    if (_syncing || !isOnline || !isUnlocked) return;
    _syncing = true;
    syncState = EvidenceSyncState.syncing;
    syncFailure = null;
    notifyListeners();
    final userId = _requireUserId();
    final pin = _requirePin();
    try {
      await _repository.synchronizePending(
        userId,
        pin,
        force: force,
        onProgress: () => _refreshCachedSyncState(userId),
      );
      final refreshed = await _repository.getAll(userId);
      if (!isUnlocked || _userId != userId) return;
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
      if (isUnlocked && _userId == userId) {
        items = await _repository.getCached(userId);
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
      _syncing = false;
      if (isUnlocked && _userId == userId) {
        _schedulePendingRetry();
      }
    }
  }

  Future<void> _refreshCachedSyncState(String userId) async {
    final refreshed = await _repository.getCached(userId);
    if (!isUnlocked || _userId != userId) return;
    items = refreshed;
    notifyListeners();
  }

  void _schedulePendingRetry() {
    _retryTimer?.cancel();
    if (!isOnline || !items.any((item) => item.isRetryable)) return;
    _retryTimer = Timer(
      const Duration(seconds: 6),
      () => unawaited(_synchronizeInBackground()),
    );
  }

  @override
<<<<<<< HEAD
  void notifyListeners() {
    if (!_disposed) super.notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    unawaited(_connectivitySubscription?.cancel());
=======
  void dispose() {
    _connectivity.removeListener(_onConnectivityChanged);
>>>>>>> origin/develop
    _retryTimer?.cancel();
    super.dispose();
  }
}
