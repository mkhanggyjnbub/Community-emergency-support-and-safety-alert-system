class CheckpointModel {
  const CheckpointModel({
    required this.id,
    required this.name,
    required this.latitude,
    required this.longitude,
    required this.riskLevel,
    required this.status,
    required this.createdAt,
    this.description,
    this.imageUrl,
    this.createdBy,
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
      imageUrl: json['imageUrl'] as String?,
      createdBy: json['createdBy'] as String?,
      createdAt:
          DateTime.tryParse(json['createdAt'] as String? ?? '') ??
          DateTime.fromMillisecondsSinceEpoch(0),
    );
  }

  final String id;
  final String name;
  final String? description;
  final double latitude;
  final double longitude;
  final String riskLevel;
  final String status;
  final String? imageUrl;
  final String? createdBy;
  final DateTime createdAt;

  bool get hasValidCoordinates =>
      latitude.isFinite &&
      latitude >= -90 &&
      latitude <= 90 &&
      longitude.isFinite &&
      longitude >= -180 &&
      longitude <= 180;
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
}
