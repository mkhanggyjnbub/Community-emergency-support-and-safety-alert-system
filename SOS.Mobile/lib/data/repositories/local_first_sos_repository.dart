import 'dart:async';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../models/sos_model.dart';
import '../../models/user_model.dart';
import '../../services/storage_service.dart';
import '../local/dao/sos_dao.dart';
import '../remote/api_client.dart';
import '../remote/sos_api.dart';
import 'remote_failure.dart';
import 'sos_repository.dart';

class LocalFirstSosRepository
    implements
        SosRepository,
        SosTrackingRepository,
        SosMapDetailRepository,
        SosLocationRepository {
  const LocalFirstSosRepository(this._dao, this._api, this._storageService);

  final SosDao _dao;
  final SosApi _api;
  final StorageService _storageService;

  @override
  Future<UserModel?> getCurrentUser() => _storageService.readCurrentUser();

  @override
  Future<void> enqueueOfflineRequest(SosModel request) {
    return _dao.insertSosWithSyncQueue(request);
  }

  @override
  Future<void> enqueueClose(
    String sosId,
    DateTime closedAt, {
    String reasonCode = 'safe',
    String? reasonDetail,
  }) => _dao.enqueueClose(
    sosId,
    closedAt,
    reasonCode: reasonCode,
    reasonDetail: reasonDetail,
  );

  @override
  Future<List<SosModel>> getActiveRequests() async {
    final currentUser = await _storageService.readCurrentUser();
    return currentUser == null
        ? const []
        : _dao.getActiveRequests(currentUser.id);
  }

  @override
  Future<List<ActiveSosMapItem>> getVisibleActiveRequests() => _api.getActive();

  @override
  Future<SosMapDetails> getMapDetails(String sosRequestId) =>
      _api.getMapDetails(sosRequestId);

  @override
  Future<void> updateLocation(
    String sosRequestId, {
    required double latitude,
    required double longitude,
    required double accuracyM,
    required DateTime capturedAt,
  }) async {
    final currentUser = await _storageService.readCurrentUser();
    final request = await _dao.getById(sosRequestId);
    if (currentUser == null ||
        request?.ownerUserId != currentUser.id ||
        request?.status != SosStatus.open ||
        request?.serverSosId == null) {
      throw StateError('This SOS is not available for live location updates.');
    }
    // Live samples never mutate the original create payload or its outbox ID.
    await _api.updateLocation(
      request!.serverSosId!,
      latitude: latitude,
      longitude: longitude,
      accuracyM: accuracyM,
      capturedAt: capturedAt,
    );
  }

  @override
  Future<void> markCompletedByServer(String sosId) =>
      _dao.markCompletedByServer(sosId);

  @override
  Future<SosTrackingSnapshot> getTracking(String sosRequestId) =>
      _api.getTracking(sosRequestId);

  @override
  Future<SosCompletionDecision> confirmCompletion(String sosRequestId) =>
      _api.confirmCompletion(sosRequestId);

  @override
  Future<SosCompletionDecision> continueSupport(
    String sosRequestId, {
    required String reason,
    String? description,
    String? imagePath,
  }) => _api.continueSupport(
    sosRequestId,
    reason: reason,
    description: description,
    imagePath: imagePath,
  );

  @override
  Future<bool> hasPermanentFailure(String sosId) =>
      _dao.hasPermanentFailure(sosId);

  @override
  Future<bool> hasRetryablePendingRequests() async {
    final currentUser = await _storageService.readCurrentUser();
    return currentUser != null &&
        await _dao.hasRetryablePendingRequests(currentUser.id);
  }

  @override
  Future<String?> getLastSyncError(String sosId) {
    return _dao.getLastSyncError(sosId);
  }

  @override
  Future<bool> trySyncRequest(String sosId) async {
    var sos = await _dao.getById(sosId);
    if (sos == null) {
      return false;
    }
    final currentUser = await _storageService.readCurrentUser();
    if (currentUser == null || currentUser.id != sos.ownerUserId) {
      await _dao.markAuthRequired(sosId);
      return false;
    }
    if (!await _dao.claimCreateForSync(sosId)) {
      return false;
    }

    try {
      final serverSosId = await _api.create(sos);
      await _dao.markSyncSuccess(sosId: sos.id, serverSosId: serverSosId);
      return true;
    } catch (error) {
      return _handleSyncFailure(sosId, 'CREATE', error);
    }
  }

  @override
  Future<bool> trySyncClose(String sosId) async {
    var sos = await _dao.getById(sosId);
    if (sos == null) return false;
    final currentUser = await _storageService.readCurrentUser();
    if (currentUser == null || currentUser.id != sos.ownerUserId) {
      await _dao.markAuthRequired(sosId, operation: 'UPDATE');
      return false;
    }
    if (sos.serverSosId == null) {
      if (await _dao.hasPermanentFailure(sosId)) {
        await _dao.markSyncPermanentFailure(
          sosId,
          'UPDATE',
          StateError('The SOS create request was permanently rejected.'),
        );
        return false;
      }
      if (!await trySyncRequest(sosId)) return false;
      sos = await _dao.getById(sosId);
      if (sos?.serverSosId == null) return false;
    }
    final close = (await _dao.getReadySosCloses(
      currentUser.id,
    )).where((item) => item.sosId == sosId).firstOrNull;
    if (close == null || !await _dao.claimCloseForSync(sosId)) return false;
    try {
      await _api.close(
        sos!,
        close.closedAt,
        reasonCode: close.reasonCode,
        reasonDetail: close.reasonDetail,
      );
      await _dao.markCloseSyncSuccess(sosId);
      return true;
    } catch (error) {
      return _handleSyncFailure(sosId, 'UPDATE', error);
    }
  }

  @override
  Future<int> synchronizePendingRequests() async {
    final currentUser = await _storageService.readCurrentUser();
    if (currentUser == null) {
      return 0;
    }
    await _dao.resumeAuthPausedForOwner(currentUser.id);
    final ids = await _dao.getReadySosIds(currentUser.id);
    var successCount = 0;
    for (final id in ids) {
      if (await trySyncRequest(id)) {
        successCount++;
      }
    }
    final closes = await _dao.getReadySosCloses(currentUser.id);
    for (final close in closes) {
      if (await trySyncClose(close.sosId)) successCount++;
    }
    return successCount;
  }

  Future<bool> _handleSyncFailure(
    String sosId,
    String operation,
    Object error,
  ) async {
    if (error is ApiException &&
        (error.statusCode == 401 || error.statusCode == 403)) {
      await _dao.markAuthRequired(sosId, operation: operation);
      return false;
    }
    final retryable =
        error is TimeoutException ||
        error is SocketException ||
        error is http.ClientException ||
        (error is ApiException &&
            (error.statusCode == 408 ||
                error.statusCode == 429 ||
                error.statusCode >= 500));
    if (retryable) {
      final displayError = remoteFailureMessage(error);
      if (operation == 'CREATE') {
        await _dao.markSyncRetry(sosId, displayError);
      } else {
        await _dao.markCloseSyncRetry(sosId, displayError);
      }
      return false;
    }
    if (error is ApiException || error is FormatException) {
      await _dao.markSyncPermanentFailure(sosId, operation, error);
      if (operation == 'CREATE') {
        await _dao.markSyncPermanentFailure(sosId, 'UPDATE', error);
      }
      return false;
    }
    throw error;
  }
}
