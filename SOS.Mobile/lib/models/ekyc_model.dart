class EkycConfiguration {
  const EkycConfiguration({
    required this.provider,
    required this.demoOnly,
    required this.available,
    required this.consentVersion,
    required this.notice,
    this.attemptsPerDay = 3,
    this.cooldownSeconds = 60,
  });
  final String provider, consentVersion, notice;
  final bool demoOnly, available;
  final int attemptsPerDay, cooldownSeconds;
  factory EkycConfiguration.fromJson(Map<String, dynamic> json) =>
      EkycConfiguration(
        provider: json['provider'] as String,
        demoOnly: json['demoOnly'] == true,
        available: json['available'] == true,
        consentVersion: json['consentVersion'] as String,
        notice: json['notice'] as String,
        attemptsPerDay: json['attemptsPerDay'] as int? ?? 3,
        cooldownSeconds: json['cooldownSeconds'] as int? ?? 60,
      );
}

class EkycStep {
  const EkycStep(this.name, this.status);
  final String name, status;
  factory EkycStep.fromJson(Map<String, dynamic> json) =>
      EkycStep(json['name'] as String, json['status'] as String);
}

class EkycResult {
  const EkycResult({
    required this.id,
    required this.provider,
    required this.processingState,
    required this.checkOutcome,
    required this.decisionState,
    required this.isVerified,
    required this.guidance,
    required this.steps,
    this.errorCode,
  });
  final String id,
      provider,
      processingState,
      checkOutcome,
      decisionState,
      guidance;
  final String? errorCode;
  final bool isVerified;
  final List<EkycStep> steps;
  bool get processing => processingState == 'processing';
  factory EkycResult.fromJson(Map<String, dynamic> json) => EkycResult(
    id: json['verificationId'] as String,
    provider: json['provider'] as String,
    processingState: json['processingState'] as String,
    checkOutcome: json['checkOutcome'] as String,
    decisionState: json['decisionState'] as String,
    isVerified: json['isVerified'] == true,
    errorCode: json['errorCode'] as String?,
    guidance: json['guidance'] as String,
    steps: (json['steps'] as List)
        .map((s) => EkycStep.fromJson(Map<String, dynamic>.from(s as Map)))
        .toList(),
  );
}
