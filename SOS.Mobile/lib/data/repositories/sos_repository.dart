import '../../models/sos_model.dart';
import '../../models/user_model.dart';

abstract interface class SosRepository {
  Future<UserModel?> getCurrentUser();
  Future<List<SosModel>> getActiveRequests();
  Future<List<ActiveSosMapItem>> getVisibleActiveRequests();
  Future<void> enqueueOfflineRequest(SosModel request);
  Future<void> enqueueClose(
    String sosId,
    DateTime closedAt, {
    String reasonCode = 'safe',
    String? reasonDetail,
  });
  Future<bool> trySyncRequest(String sosId);
  Future<bool> trySyncClose(String sosId);
  Future<String?> getLastSyncError(String sosId);
  Future<bool> hasPermanentFailure(String sosId);
  Future<bool> hasRetryablePendingRequests();
  Future<int> synchronizePendingRequests();
  Future<void> markCompletedByServer(String sosId);
}

abstract interface class SosTrackingRepository {
  Future<SosTrackingSnapshot> getTracking(String sosRequestId);
  Future<SosCompletionDecision> confirmCompletion(String sosRequestId);
  Future<SosCompletionDecision> continueSupport(
    String sosRequestId, {
    required String reason,
    String? description,
    String? imagePath,
  });
}

abstract interface class SosMapDetailRepository {
  Future<SosMapDetails> getMapDetails(String sosRequestId);
}

abstract interface class SosLocationRepository {
  Future<void> updateLocation(
    String sosRequestId, {
    required double latitude,
    required double longitude,
    required double accuracyM,
    required DateTime capturedAt,
  });
}
