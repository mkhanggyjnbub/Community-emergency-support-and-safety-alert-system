enum SafetyVerificationAnswer { dangerous, safe, unknown }

class SafetyVerificationTarget {
  const SafetyVerificationTarget({
    required this.targetType,
    required this.targetId,
  });

  factory SafetyVerificationTarget.fromJson(Map<String, Object?> json) =>
      SafetyVerificationTarget(
        targetType: json['targetType'] as String? ?? '',
        targetId: json['targetId'] as String? ?? '',
      );

  final String targetType;
  final String targetId;

  String get key => '$targetType:$targetId';
}

class SafetyVerificationResult {
  const SafetyVerificationResult({
    required this.id,
    required this.targetType,
    required this.targetId,
    required this.answer,
    required this.dangerousCount,
    required this.safeCount,
    required this.unknownCount,
    required this.assessment,
    required this.targetArchived,
    this.targetExtended = false,
    this.extendedUntil,
  });

  factory SafetyVerificationResult.fromJson(Map<String, Object?> json) =>
      SafetyVerificationResult(
        id: json['verificationId'] as String? ?? '',
        targetType: json['targetType'] as String? ?? '',
        targetId: json['targetId'] as String? ?? '',
        answer: json['response'] as String? ?? 'unknown',
        dangerousCount: (json['dangerousCount'] as num?)?.toInt() ?? 0,
        safeCount: (json['safeCount'] as num?)?.toInt() ?? 0,
        unknownCount: (json['unknownCount'] as num?)?.toInt() ?? 0,
        assessment: json['assessment'] as String? ?? 'inconclusive',
        targetArchived: json['targetArchived'] as bool? ?? false,
        targetExtended: json['targetExtended'] as bool? ?? false,
        extendedUntil: DateTime.tryParse(json['extendedUntil'] as String? ?? ''),
      );

  final String id;
  final String targetType;
  final String targetId;
  final String answer;
  final int dangerousCount;
  final int safeCount;
  final int unknownCount;
  final String assessment;
  final bool targetArchived;
  final bool targetExtended;
  final DateTime? extendedUntil;
}
