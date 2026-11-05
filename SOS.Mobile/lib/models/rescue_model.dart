class RescueModel {
  const RescueModel({
    required this.sosRequestId,
    required this.requesterUserId,
    required this.requesterName,
    required this.latitude,
    required this.longitude,
    required this.locationCapturedAt,
    required this.dangerLevel,
    required this.sosStatus,
    required this.triggeredAt,
    this.locationAccuracyM,
    this.rescueRequestId,
    this.supportStatus,
  });

  final String sosRequestId;
  final String requesterUserId;
  final String requesterName;
  final double latitude;
  final double longitude;
  final double? locationAccuracyM;
  final DateTime locationCapturedAt;
  final String dangerLevel;
  final String sosStatus;
  final DateTime triggeredAt;
  final String? rescueRequestId;
  final String? supportStatus;

  bool get isSupporting => rescueRequestId != null;

  RescueModel copyWith({String? rescueRequestId, String? supportStatus}) =>
      RescueModel(
        sosRequestId: sosRequestId,
        requesterUserId: requesterUserId,
        requesterName: requesterName,
        latitude: latitude,
        longitude: longitude,
        locationAccuracyM: locationAccuracyM,
        locationCapturedAt: locationCapturedAt,
        dangerLevel: dangerLevel,
        sosStatus: sosStatus,
        triggeredAt: triggeredAt,
        rescueRequestId: rescueRequestId ?? this.rescueRequestId,
        supportStatus: supportStatus ?? this.supportStatus,
      );

  factory RescueModel.fromJson(Map<String, Object?> json) => RescueModel(
    sosRequestId: json['sosRequestId']! as String,
    requesterUserId: json['requesterUserId']! as String,
    requesterName: json['requesterName']! as String,
    latitude: (json['latitude']! as num).toDouble(),
    longitude: (json['longitude']! as num).toDouble(),
    locationAccuracyM: (json['locationAccuracyM'] as num?)?.toDouble(),
    locationCapturedAt: DateTime.parse(
      json['locationCapturedAt']! as String,
    ).toUtc(),
    dangerLevel: json['dangerLevel']! as String,
    sosStatus: json['sosStatus']! as String,
    triggeredAt: DateTime.parse(json['triggeredAt']! as String).toUtc(),
    rescueRequestId: json['rescueRequestId'] as String?,
    supportStatus: json['supportStatus'] as String?,
  );
}

class RescueAcceptance {
  const RescueAcceptance({
    required this.rescueRequestId,
    required this.sosRequestId,
    required this.status,
  });

  final String rescueRequestId;
  final String sosRequestId;
  final String status;

  factory RescueAcceptance.fromJson(Map<String, Object?> json) =>
      RescueAcceptance(
        rescueRequestId: json['rescueRequestId']! as String,
        sosRequestId: json['sosRequestId']! as String,
        status: json['status']! as String,
      );
}
