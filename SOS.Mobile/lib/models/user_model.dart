class UserModel {
  const UserModel({
    required this.id,
    required this.fullName,
    required this.email,
    this.phoneNumber,
    this.avatarUrl,
    this.userType = 'Customer',
    this.credibilityScore = 0,
    this.supporterStatus,
    this.contentTemplate = '',
    this.countdownSeconds = 5,
    this.autoRecordEvidence = false,
    this.notifyContacts = true,
    this.shareLiveLocation = true,
    this.sosSettingsUpdatedAt,
    this.updatedAt,
    this.cacheFetchedAt,
  });

  final String id;
  final String fullName;
  final String email;
  final String? phoneNumber;
  final String? avatarUrl;
  final String userType;
  final int credibilityScore;
  final String? supporterStatus;
  final String contentTemplate;
  final int countdownSeconds;
  final bool autoRecordEvidence;
  final bool notifyContacts;
  final bool shareLiveLocation;
  final DateTime? sosSettingsUpdatedAt;
  final DateTime? updatedAt;
  final DateTime? cacheFetchedAt;

  UserModel copyWith({
    String? contentTemplate,
    int? countdownSeconds,
    bool? autoRecordEvidence,
    bool? notifyContacts,
    bool? shareLiveLocation,
    DateTime? sosSettingsUpdatedAt,
  }) {
    return UserModel(
      id: id,
      fullName: fullName,
      email: email,
      phoneNumber: phoneNumber,
      avatarUrl: avatarUrl,
      userType: userType,
      credibilityScore: credibilityScore,
      supporterStatus: supporterStatus,
      contentTemplate: contentTemplate ?? this.contentTemplate,
      countdownSeconds: countdownSeconds ?? this.countdownSeconds,
      autoRecordEvidence: autoRecordEvidence ?? this.autoRecordEvidence,
      notifyContacts: notifyContacts ?? this.notifyContacts,
      shareLiveLocation: shareLiveLocation ?? this.shareLiveLocation,
      sosSettingsUpdatedAt: sosSettingsUpdatedAt ?? this.sosSettingsUpdatedAt,
      updatedAt: updatedAt,
      cacheFetchedAt: cacheFetchedAt,
    );
  }
}
