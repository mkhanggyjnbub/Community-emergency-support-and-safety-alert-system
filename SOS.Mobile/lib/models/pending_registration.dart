class PendingRegistration {
  const PendingRegistration({
    required this.email,
    required this.challengeId,
    required this.expiresAt,
  });
  final String email, challengeId;
  final DateTime expiresAt;
  static const otpLifetime = Duration(minutes: 5);
  static const recoveryLifetime = Duration(hours: 24);
  DateTime get resendAt =>
      expiresAt.subtract(otpLifetime).add(const Duration(seconds: 60));
  bool get codeExpired => !DateTime.now().toUtc().isBefore(expiresAt);
  Map<String, String> toJson() => {
    'email': email,
    'challengeId': challengeId,
    'expiresAt': expiresAt.toUtc().toIso8601String(),
  };
  factory PendingRegistration.fromJson(Map<String, dynamic> json) {
    final email = (json['email'] as String).trim().toLowerCase();
    final id = json['challengeId'] as String;
    final expiry = DateTime.parse(json['expiresAt'] as String).toUtc();
    if (!email.contains('@') ||
        email.length > 254 ||
        id.isEmpty ||
        id.length > 100) {
      throw const FormatException('Invalid saved registration.');
    }
    return PendingRegistration(
      email: email,
      challengeId: id,
      expiresAt: expiry,
    );
  }
}
