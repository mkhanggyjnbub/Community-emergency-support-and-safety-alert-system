class SosUserProfile {
  const SosUserProfile({
    required this.fullName,
    required this.role,
    required this.status,
    required this.isVerified,
    this.avatarUrl,
    this.address,
  });
  final String fullName, role, status;
  final String? avatarUrl, address;
  final bool isVerified;
  factory SosUserProfile.fromJson(Map<String, dynamic> json) => SosUserProfile(
    fullName: json['fullName'] as String,
    role: json['role'] as String,
    status: json['status'] as String,
    isVerified: json['isVerified'] == true,
    avatarUrl: json['avatarUrl'] as String?,
    address: json['address'] as String?,
  );
}
