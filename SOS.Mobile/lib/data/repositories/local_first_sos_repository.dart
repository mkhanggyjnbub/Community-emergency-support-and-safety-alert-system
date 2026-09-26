import '../../models/sos_model.dart';
import '../../services/storage_service.dart';
import '../local/dao/sos_dao.dart';
import '../remote/sos_api.dart';
import 'sos_repository.dart';

class LocalFirstSosRepository implements SosRepository {
  const LocalFirstSosRepository(this._dao, this._api, this._storageService);

  final SosDao _dao;
  final SosApi _api;
  final StorageService _storageService;

  @override
  Future<void> enqueueOfflineRequest(SosModel request) {
    return _dao.insertSosWithSyncQueue(request);
  }

  @override
  Future<List<SosModel>> getActiveRequests() => _dao.getActiveRequests();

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
      await _dao.markSyncRetry(sosId, error);
      return false;
    }
  }

  @override
  Future<int> synchronizePendingRequests() async {
    final currentUser = await _storageService.readCurrentUser();
    if (currentUser == null) {
      return 0;
    }
    await _dao.resumeAuthPausedForOwner(currentUser.id);
    final ids = await _dao.getReadySosIds();
    var successCount = 0;
    for (final id in ids) {
      if (await trySyncRequest(id)) {
        successCount++;
      }
    }
    return successCount;
  }
}
