class RescueModel {
  static const supportResponseWindow = Duration(seconds: 60);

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

  bool get isWaitingForSupport =>
      !isSupporting && sosStatus.toLowerCase() == 'pending';

  int supportWaitRemainingSeconds([DateTime? now]) {
    if (!isWaitingForSupport) return 0;
    final elapsedSeconds = (now ?? DateTime.now().toUtc())
        .toUtc()
        .difference(triggeredAt.toUtc())
        .inSeconds
        .clamp(0, supportResponseWindow.inSeconds);
    return supportResponseWindow.inSeconds - elapsedSeconds;
  }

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
    this.requesterPhoneNumber,
    this.locationAccuracyM,
    this.respondedAt,
    this.completionImageUrl,
    this.completionSubmittedAt,
    this.reviewedAt,
    this.reviewNote,
    this.cancelReason,
    this.cancelledAt,
    this.additionalRescueRequestId,
  });

  final String rescueRequestId;
  final String sosRequestId;
  final String requesterUserId;
  final String requesterName;
  final String? requesterAvatarUrl;
  final String? requesterPhoneNumber;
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
  final String? completionImageUrl;
  final DateTime? completionSubmittedAt;
  final DateTime? reviewedAt;
  final String? reviewNote;
  final String? cancelReason;
  final DateTime? cancelledAt;
  final String? additionalRescueRequestId;

  factory RescueDetail.fromJson(Map<String, Object?> json) => RescueDetail(
    rescueRequestId: json['rescueRequestId']! as String,
    sosRequestId: json['sosRequestId']! as String,
    requesterUserId: json['requesterUserId']! as String,
    requesterName: json['requesterName']! as String,
    requesterAvatarUrl: json['requesterAvatarUrl'] as String?,
    requesterPhoneNumber: json['requesterPhoneNumber'] as String?,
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
    completionImageUrl: json['completionImageUrl'] as String?,
    completionSubmittedAt: _optionalUtcDate(json['completionSubmittedAt']),
    reviewedAt: _optionalUtcDate(json['reviewedAt']),
    reviewNote: json['reviewNote'] as String?,
    cancelReason: json['cancelReason'] as String?,
    cancelledAt: _optionalUtcDate(json['cancelledAt']),
    additionalRescueRequestId: json['additionalRescueRequestId'] as String?,
  );

  factory RescueDetail.fromHistory(RescueHistoryItem item) => RescueDetail(
    rescueRequestId: item.rescueRequestId,
    sosRequestId: item.sosRequestId,
    requesterUserId: item.requesterUserId,
    requesterName: item.requesterName,
    requesterAvatarUrl: item.requesterAvatarUrl,
    message: item.message,
    latitude: item.latitude,
    longitude: item.longitude,
    locationCapturedAt: item.triggeredAt,
    dangerLevel: item.dangerLevel,
    sosStatus: item.sosStatus,
    supportStatus: item.rescueStatus,
    triggeredAt: item.triggeredAt,
    assignedAt: item.assignedAt,
    respondedAt: item.respondedAt,
    completionImageUrl: item.completionImageUrl,
    completionSubmittedAt: item.completionSubmittedAt,
    reviewedAt: item.reviewedAt,
    reviewNote: item.reviewNote,
    cancelReason: item.cancelReason,
    cancelledAt: item.cancelledAt,
  );
}

class RescueCancellation {
  const RescueCancellation({
    required this.rescueRequestId,
    required this.sosRequestId,
    required this.status,
    required this.cancelReason,
    required this.cancelledAt,
  });

  final String rescueRequestId;
  final String sosRequestId;
  final String status;
  final String cancelReason;
  final DateTime cancelledAt;

  factory RescueCancellation.fromJson(Map<String, Object?> json) =>
      RescueCancellation(
        rescueRequestId: json['rescueRequestId']! as String,
        sosRequestId: json['sosRequestId']! as String,
        status: json['status']! as String,
        cancelReason: json['cancelReason']! as String,
        cancelledAt: DateTime.parse(json['cancelledAt']! as String).toUtc(),
      );
}

class RescueCompletionSubmission {
  const RescueCompletionSubmission({
    required this.rescueRequestId,
    required this.status,
    required this.completionImageUrl,
    required this.submittedAt,
  });

  final String rescueRequestId;
  final String status;
  final String completionImageUrl;
  final DateTime submittedAt;

  factory RescueCompletionSubmission.fromJson(Map<String, Object?> json) =>
      RescueCompletionSubmission(
        rescueRequestId: json['rescueRequestId']! as String,
        status: json['status']! as String,
        completionImageUrl: json['completionImageUrl']! as String,
        submittedAt: DateTime.parse(json['submittedAt']! as String).toUtc(),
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
    required this.additionalRescueRequestId,
    required this.rescueRequestId,
    required this.sosRequestId,
    required this.reason,
    required this.requestedSupporterCount,
    required this.status,
    required this.supporterRecipientCount,
    required this.dispatcherRecipientCount,
    required this.requestedAt,
  });

  final String additionalRescueRequestId;
  final String rescueRequestId;
  final String sosRequestId;
  final String reason;
  final int requestedSupporterCount;
  final String status;
  final int supporterRecipientCount;
  final int dispatcherRecipientCount;
  final DateTime requestedAt;

  int get recipientCount => supporterRecipientCount + dispatcherRecipientCount;

  factory AdditionalRescueRequestResult.fromJson(Map<String, Object?> json) =>
      AdditionalRescueRequestResult(
        additionalRescueRequestId: json['additionalRescueRequestId']! as String,
        rescueRequestId: json['rescueRequestId']! as String,
        sosRequestId: json['sosRequestId']! as String,
        reason: json['reason']! as String,
        requestedSupporterCount: json['requestedSupporterCount'] as int? ?? 1,
        status: json['status']! as String,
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
    this.cancelledAt,
    this.completionImageUrl,
    this.completionSubmittedAt,
    this.reviewedAt,
    this.reviewNote,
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
  final DateTime? cancelledAt;
  final String? completionImageUrl;
  final DateTime? completionSubmittedAt;
  final DateTime? reviewedAt;
  final String? reviewNote;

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
        cancelledAt: _optionalUtcDate(json['cancelledAt']),
        completionImageUrl: json['completionImageUrl'] as String?,
        completionSubmittedAt: _optionalUtcDate(json['completionSubmittedAt']),
        reviewedAt: _optionalUtcDate(json['reviewedAt']),
        reviewNote: json['reviewNote'] as String?,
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
