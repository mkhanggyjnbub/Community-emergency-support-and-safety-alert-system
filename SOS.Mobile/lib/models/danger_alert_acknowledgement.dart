class DangerAlertAcknowledgement {
  const DangerAlertAcknowledgement({
    required this.targetType,
    required this.targetId,
    required this.riskLevel,
    required this.acknowledgedAt,
  });

  final String targetType;
  final String targetId;
  final String riskLevel;
  final DateTime acknowledgedAt;

  String get key => '$targetType:$targetId';
}
