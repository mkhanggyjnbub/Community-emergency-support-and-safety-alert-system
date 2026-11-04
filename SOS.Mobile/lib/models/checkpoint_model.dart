class CheckpointModel {
  const CheckpointModel({
    required this.id,
    required this.name,
    required this.latitude,
    required this.longitude,
    required this.riskLevel,
    required this.status,
    required this.createdAt,
    this.visibility = 'public',
    this.description,
    this.imageUrl,
    this.createdBy,
    this.isOwnedByCurrentUser = false,
    this.pendingChangeType,
    this.pendingChangeStatus,
    this.updatedAt,
    this.expiresAt,
    this.verificationEligibleAt,
  });

  factory CheckpointModel.fromJson(Map<String, Object?> json) {
    return CheckpointModel(
      id: json['checkpointId'] as String? ?? '',
      name: json['checkpointName'] as String? ?? '',
      description: json['description'] as String?,
      latitude: (json['latitude'] as num?)?.toDouble() ?? double.nan,
      longitude: (json['longitude'] as num?)?.toDouble() ?? double.nan,
      riskLevel: json['riskLevel'] as String? ?? 'unknown',
      status: json['status'] as String? ?? '',
      visibility: json['visibility'] as String? ?? 'public',
      imageUrl: json['imageUrl'] as String?,
      createdBy: json['createdBy'] as String?,
      isOwnedByCurrentUser: json['isOwnedByCurrentUser'] as bool? ?? false,
      pendingChangeType: json['pendingChangeType'] as String?,
      pendingChangeStatus: json['pendingChangeStatus'] as String?,
      createdAt:
          DateTime.tryParse(json['createdAt'] as String? ?? '') ??
          DateTime.fromMillisecondsSinceEpoch(0),
      updatedAt: DateTime.tryParse(json['updatedAt'] as String? ?? ''),
      expiresAt: DateTime.tryParse(json['expiresAt'] as String? ?? ''),
      verificationEligibleAt: DateTime.tryParse(
        json['verificationEligibleAt'] as String? ?? '',
      ),
    );
  }

  final String id;
  final String name;
  final String? description;
  final double latitude;
  final double longitude;
  final String riskLevel;
  final String status;
  final String visibility;
  final String? imageUrl;
  final String? createdBy;
  final bool isOwnedByCurrentUser;
  final String? pendingChangeType;
  final String? pendingChangeStatus;
  final DateTime createdAt;
  final DateTime? updatedAt;
  final DateTime? expiresAt;
  final DateTime? verificationEligibleAt;

  bool isSafetyVerificationDue(DateTime now) =>
      verificationEligibleAt != null &&
      !now.isBefore(verificationEligibleAt!) &&
      expiresAt != null &&
      now.isBefore(expiresAt!);

  bool get hasValidCoordinates =>
      latitude.isFinite &&
      latitude >= -90 &&
      latitude <= 90 &&
      longitude.isFinite &&
      longitude >= -180 &&
      longitude <= 180;
}

class CheckpointChangeRequestModel {
  const CheckpointChangeRequestModel({
    required this.id,
    required this.requestType,
    required this.status,
    required this.checkpoint,
  });

  factory CheckpointChangeRequestModel.fromJson(Map<String, Object?> json) =>
      CheckpointChangeRequestModel(
        id: json['changeRequestId'] as String? ?? '',
        requestType: json['requestType'] as String? ?? '',
        status: json['status'] as String? ?? '',
        checkpoint: CheckpointModel.fromJson(
          (json['checkpoint'] as Map?)?.map(
                (key, value) => MapEntry(key.toString(), value),
              ) ??
              const <String, Object?>{},
        ),
      );

  final String id;
  final String requestType;
  final String status;
  final CheckpointModel checkpoint;
}

class UpdateCheckpointInput {
  const UpdateCheckpointInput({
    required this.name,
    this.description,
    this.visibility = 'public',
    this.expiresAt,
  });

  final String name;
  final String? description;
  final String visibility;
  final DateTime? expiresAt;
}

class CreateCheckpointInput {
  const CreateCheckpointInput({
    required this.clientRequestId,
    required this.name,
    required this.latitude,
    required this.longitude,
    required this.currentLatitude,
    required this.currentLongitude,
    required this.riskLevel,
    required this.imagePath,
    this.description,
    this.visibility = 'public',
    this.expiresAt,
  });

  final String clientRequestId;
  final String name;
  final String? description;
  final double latitude;
  final double longitude;
  final double currentLatitude;
  final double currentLongitude;
  final String riskLevel;
  final String imagePath;
  final String visibility;
  final DateTime? expiresAt;
}
