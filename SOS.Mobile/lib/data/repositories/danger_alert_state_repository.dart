import '../../models/danger_alert_acknowledgement.dart';

abstract interface class DangerAlertStateRepository {
  Future<List<DangerAlertAcknowledgement>> getAcknowledgements(
    String ownerUserId,
  );

  Future<void> saveAcknowledgement(
    String ownerUserId,
    DangerAlertAcknowledgement acknowledgement,
  );

  Future<void> removeAcknowledgement(String ownerUserId, String targetKey);
}
