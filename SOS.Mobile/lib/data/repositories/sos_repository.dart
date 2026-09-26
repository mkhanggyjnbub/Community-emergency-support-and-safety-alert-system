import '../../models/sos_model.dart';

abstract interface class SosRepository {
  Future<List<SosModel>> getActiveRequests();
  Future<void> enqueueOfflineRequest(SosModel request);
  Future<bool> trySyncRequest(String sosId);
  Future<String?> getLastSyncError(String sosId);
  Future<int> synchronizePendingRequests();
}
