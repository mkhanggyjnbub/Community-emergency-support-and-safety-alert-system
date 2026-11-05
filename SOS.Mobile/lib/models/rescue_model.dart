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

class RescueHistoryItem {
  const RescueHistoryItem({
    required this.rescueRequestId,
    required this.sosRequestId,
    required this.requesterUserId,
    required this.requesterName,
    required this.message,
    required this.dangerLevel,
    required this.sosStatus,
    required this.rescueStatus,
    required this.latitude,
    required this.longitude,
    required this.triggeredAt,
    required this.assignedAt,
    this.requesterAvatarUrl,
    this.respondedAt,
    this.completedAt,
    this.cancelReason,
  });

  final String rescueRequestId;
  final String sosRequestId;
  final String requesterUserId;
  final String requesterName;
  final String? requesterAvatarUrl;
  final String message;
  final String dangerLevel;
  final String sosStatus;
  final String rescueStatus;
  final double latitude;
  final double longitude;
  final DateTime triggeredAt;
  final DateTime assignedAt;
  final DateTime? respondedAt;
  final DateTime? completedAt;
  final String? cancelReason;

  factory RescueHistoryItem.fromJson(Map<String, Object?> json) =>
      RescueHistoryItem(
        rescueRequestId: json['rescueRequestId']! as String,
        sosRequestId: json['sosRequestId']! as String,
        requesterUserId: json['requesterUserId']! as String,
        requesterName: json['requesterName']! as String,
        requesterAvatarUrl: json['requesterAvatarUrl'] as String?,
        message: json['message'] as String? ?? '',
        dangerLevel: json['dangerLevel']! as String,
        sosStatus: json['sosStatus']! as String,
        rescueStatus: json['rescueStatus']! as String,
        latitude: (json['latitude']! as num).toDouble(),
        longitude: (json['longitude']! as num).toDouble(),
        triggeredAt: DateTime.parse(json['triggeredAt']! as String).toUtc(),
        assignedAt: DateTime.parse(json['assignedAt']! as String).toUtc(),
        respondedAt: _optionalUtcDate(json['respondedAt']),
        completedAt: _optionalUtcDate(json['completedAt']),
        cancelReason: json['cancelReason'] as String?,
      );
}

class RescueHistoryPage {
  const RescueHistoryPage({
    required this.items,
    required this.totalCount,
    required this.page,
    required this.pageSize,
    required this.totalPages,
  });

  final List<RescueHistoryItem> items;
  final int totalCount;
  final int page;
  final int pageSize;
  final int totalPages;

  factory RescueHistoryPage.fromJson(Map<String, Object?> json) =>
      RescueHistoryPage(
        items: (json['items'] as List? ?? const [])
            .map(
              (item) => RescueHistoryItem.fromJson(
                Map<String, Object?>.from(item as Map),
              ),
            )
            .toList(growable: false),
        totalCount: json['totalCount'] as int? ?? 0,
        page: json['page'] as int? ?? 1,
        pageSize: json['pageSize'] as int? ?? 20,
        totalPages: json['totalPages'] as int? ?? 0,
      );
}

DateTime? _optionalUtcDate(Object? value) =>
    value is String ? DateTime.tryParse(value)?.toUtc() : null;
