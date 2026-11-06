class RescueModel {
  const RescueModel({
    required this.sosRequestId,
    required this.dangerLevel,
    required this.sosStatus,
    required this.triggeredAt,
    required this.distanceBand,
    this.rescueRequestId,
    this.supportStatus,
    this.detail,
  });

  final String sosRequestId;
  final String dangerLevel;
  final String sosStatus;
  final DateTime triggeredAt;
  final String distanceBand;
  final String? rescueRequestId;
  final String? supportStatus;
  final RescueDetail? detail;

  bool get isSupporting => rescueRequestId != null;

  RescueModel copyWith({
    String? rescueRequestId,
    String? supportStatus,
    RescueDetail? detail,
  }) => RescueModel(
    sosRequestId: sosRequestId,
    dangerLevel: dangerLevel,
    sosStatus: sosStatus,
    triggeredAt: triggeredAt,
    distanceBand: distanceBand,
    rescueRequestId: rescueRequestId ?? this.rescueRequestId,
    supportStatus: supportStatus ?? this.supportStatus,
    detail: detail ?? this.detail,
  );

  factory RescueModel.fromJson(Map<String, Object?> json) => RescueModel(
    sosRequestId: json['sosRequestId']! as String,
    dangerLevel: json['dangerLevel']! as String,
    sosStatus: json['sosStatus']! as String,
    triggeredAt: DateTime.parse(json['triggeredAt']! as String).toUtc(),
    distanceBand: json['distanceBand'] as String? ?? 'Nearby',
    rescueRequestId: json['rescueRequestId'] as String?,
    supportStatus: json['supportStatus'] as String?,
  );
}

class RescueDetail {
  const RescueDetail({
    required this.rescueRequestId,
    required this.sosRequestId,
    required this.requesterUserId,
    required this.requesterName,
    required this.message,
    required this.latitude,
    required this.longitude,
    required this.locationCapturedAt,
    required this.dangerLevel,
    required this.sosStatus,
    required this.supportStatus,
    required this.triggeredAt,
    required this.assignedAt,
    this.requesterAvatarUrl,
    this.locationAccuracyM,
    this.respondedAt,
  });

  final String rescueRequestId;
  final String sosRequestId;
  final String requesterUserId;
  final String requesterName;
  final String? requesterAvatarUrl;
  final String message;
  final double latitude;
  final double longitude;
  final double? locationAccuracyM;
  final DateTime locationCapturedAt;
  final String dangerLevel;
  final String sosStatus;
  final String supportStatus;
  final DateTime triggeredAt;
  final DateTime assignedAt;
  final DateTime? respondedAt;

  factory RescueDetail.fromJson(Map<String, Object?> json) => RescueDetail(
    rescueRequestId: json['rescueRequestId']! as String,
    sosRequestId: json['sosRequestId']! as String,
    requesterUserId: json['requesterUserId']! as String,
    requesterName: json['requesterName']! as String,
    requesterAvatarUrl: json['requesterAvatarUrl'] as String?,
    message: json['message'] as String? ?? '',
    latitude: (json['latitude']! as num).toDouble(),
    longitude: (json['longitude']! as num).toDouble(),
    locationAccuracyM: (json['locationAccuracyM'] as num?)?.toDouble(),
    locationCapturedAt: DateTime.parse(
      json['locationCapturedAt']! as String,
    ).toUtc(),
    dangerLevel: json['dangerLevel']! as String,
    sosStatus: json['sosStatus']! as String,
    supportStatus: json['supportStatus']! as String,
    triggeredAt: DateTime.parse(json['triggeredAt']! as String).toUtc(),
    assignedAt: DateTime.parse(json['assignedAt']! as String).toUtc(),
    respondedAt: _optionalUtcDate(json['respondedAt']),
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

class AdditionalRescueRequestResult {
  const AdditionalRescueRequestResult({
    required this.notificationId,
    required this.rescueRequestId,
    required this.sosRequestId,
    required this.audience,
    required this.supporterRecipientCount,
    required this.dispatcherRecipientCount,
    required this.requestedAt,
  });

  final String notificationId;
  final String rescueRequestId;
  final String sosRequestId;
  final String audience;
  final int supporterRecipientCount;
  final int dispatcherRecipientCount;
  final DateTime requestedAt;

  int get recipientCount => supporterRecipientCount + dispatcherRecipientCount;

  factory AdditionalRescueRequestResult.fromJson(Map<String, Object?> json) =>
      AdditionalRescueRequestResult(
        notificationId: json['notificationId']! as String,
        rescueRequestId: json['rescueRequestId']! as String,
        sosRequestId: json['sosRequestId']! as String,
        audience: json['audience']! as String,
        supporterRecipientCount: json['supporterRecipientCount'] as int? ?? 0,
        dispatcherRecipientCount: json['dispatcherRecipientCount'] as int? ?? 0,
        requestedAt: DateTime.parse(json['requestedAt']! as String).toUtc(),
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
