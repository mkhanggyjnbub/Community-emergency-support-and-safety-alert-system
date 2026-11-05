class UserModel {
  const UserModel({
    required this.id,
    required this.fullName,
    required this.email,
    this.phoneNumber,
    this.isEkycVerified,
    this.avatarUrl,
    this.userType = 'Customer',
    this.credibilityScore = 0,
    this.supportPoints,
    this.connectionCode,
    this.gender,
    this.dateOfBirth,
    this.address,
    this.createdAt,
    this.supporterStatus,
    this.isAvailableForSupport = false,
    this.contentTemplate = '',
    this.countdownSeconds = 5,
    this.autoRecordEvidence = false,
    this.notifyContacts = false,
    this.notifySafetyCircle = false,
    this.useContactSettings = true,
    this.sosSettingsUpdatedAt,
    this.updatedAt,
    this.cacheFetchedAt,
  });

  final String id;
  final String fullName;
  final String email;
  final bool? isEkycVerified;
  final String? phoneNumber;
  final String? avatarUrl;
  final String userType;
  final int credibilityScore;
  final int? supportPoints;
  final String? connectionCode;
  final String? gender;
  final String? dateOfBirth;
  final String? address;
  final DateTime? createdAt;
  final String? supporterStatus;
  final bool isAvailableForSupport;
  final String contentTemplate;
  final int countdownSeconds;
  final bool autoRecordEvidence;
  final bool notifyContacts;
  final bool notifySafetyCircle;
  final bool useContactSettings;
  final DateTime? sosSettingsUpdatedAt;
  final DateTime? updatedAt;
  final DateTime? cacheFetchedAt;

  UserModel copyWith({
    String? fullName,
    String? email,
    String? phoneNumber,
    bool? isEkycVerified,
    String? avatarUrl,
    String? userType,
    int? credibilityScore,
    int? supportPoints,
    String? connectionCode,
    String? gender,
    String? dateOfBirth,
    String? address,
    DateTime? createdAt,
    String? supporterStatus,
    bool? isAvailableForSupport,
    String? contentTemplate,
    int? countdownSeconds,
    bool? autoRecordEvidence,
    bool? notifyContacts,
    bool? notifySafetyCircle,
    bool? useContactSettings,
    DateTime? sosSettingsUpdatedAt,
  }) {
    return UserModel(
      id: id,
      fullName: fullName ?? this.fullName,
      email: email ?? this.email,
      phoneNumber: phoneNumber ?? this.phoneNumber,
      isEkycVerified: isEkycVerified ?? this.isEkycVerified,
      avatarUrl: avatarUrl ?? this.avatarUrl,
      userType: userType ?? this.userType,
      credibilityScore: credibilityScore ?? this.credibilityScore,
      supportPoints: supportPoints ?? this.supportPoints,
      connectionCode: connectionCode ?? this.connectionCode,
      gender: gender ?? this.gender,
      dateOfBirth: dateOfBirth ?? this.dateOfBirth,
      address: address ?? this.address,
      createdAt: createdAt ?? this.createdAt,
      supporterStatus: supporterStatus ?? this.supporterStatus,
      isAvailableForSupport:
          isAvailableForSupport ?? this.isAvailableForSupport,
      contentTemplate: contentTemplate ?? this.contentTemplate,
      countdownSeconds: countdownSeconds ?? this.countdownSeconds,
      autoRecordEvidence: autoRecordEvidence ?? this.autoRecordEvidence,
      notifyContacts: notifyContacts ?? this.notifyContacts,
      notifySafetyCircle: notifySafetyCircle ?? this.notifySafetyCircle,
      useContactSettings: useContactSettings ?? this.useContactSettings,
      sosSettingsUpdatedAt: sosSettingsUpdatedAt ?? this.sosSettingsUpdatedAt,
      updatedAt: updatedAt,
      cacheFetchedAt: cacheFetchedAt,
    );
  }
}
