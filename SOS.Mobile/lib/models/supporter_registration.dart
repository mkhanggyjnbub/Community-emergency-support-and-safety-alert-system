class SupporterRegistrationState {
  const SupporterRegistrationState({
    required this.verified,
    required this.canApply,
    required this.role,
    this.status,
    this.reason,
    this.rejectionReason,
    this.submittedAt,
    this.reviewedAt,
  });
  final bool verified, canApply;
  final String role;
  final String? status, reason, rejectionReason;
  final DateTime? submittedAt, reviewedAt;
  factory SupporterRegistrationState.fromJson(Map<String, dynamic> json) {
    final latest = json['latest'] as Map<String, dynamic>?;
    return SupporterRegistrationState(
      verified: json['isEkycVerified'] == true,
      canApply: json['canApply'] == true,
      role: json['role'] as String,
      status: latest?['status'] as String?,
      submittedAt: DateTime.tryParse(latest?['submittedAt'] as String? ?? ''),
      reviewedAt: DateTime.tryParse(latest?['reviewedAt'] as String? ?? ''),
      reason: latest?['reason'] as String?,
      rejectionReason: latest?['rejectionReason'] as String?,
    );
  }
}
