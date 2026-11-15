import 'dart:async';

import '../../models/evidence_draft.dart';
import '../../models/evidence_model.dart';

abstract interface class EvidenceRepository {
  Future<EvidenceAccessStatus> getAccess(String userId);
  Future<EvidenceAccessStatus> createPin(
    String userId,
    String pin,
    String confirmation,
  );
  Future<void> changePin(
    String userId,
    String currentPin,
    String newPin,
    String confirmation,
  );
  Future<int> requestPinRecovery(String userId);
  Future<String> verifyPinRecoveryOtp(String userId, String otp);
  Future<EvidenceAccessStatus> resetPin(
    String userId,
    String recoveryToken,
    String newPin,
    String confirmation,
  );
  Future<void> setAccess(String userId, bool enabled, {String? pin});
  Future<void> verifyPin(String userId, String pin);
  Future<List<EvidenceModel>> getAll(String userId);
  Future<List<EvidenceModel>> getCached(String userId);
  Future<EvidenceDetailModel> getDetail(
    String userId,
    String groupId,
    String pin,
  );
  Future<EvidenceModel> save(String userId, EvidenceDraft draft);
  Future<int> synchronizePending(
    String userId,
    String pin, {
    bool force = false,
    FutureOr<void> Function()? onProgress,
  });
  Future<void> delete(String userId, String groupId, String pin);
  Future<void> discardLocal(String userId, String localEvidenceId);
  Future<List<int>> downloadFile(String fileUrl, String pin);
}
