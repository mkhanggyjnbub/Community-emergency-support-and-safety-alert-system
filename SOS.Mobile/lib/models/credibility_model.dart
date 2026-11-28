class CredibilityFeatureAccessModel {
  const CredibilityFeatureAccessModel({
    required this.featureCode,
    required this.accessMode,
    required this.isAllowed,
    required this.requiredScore,
    required this.message,
    this.maxUsage,
    this.windowMinutes,
    this.remainingUsage,
    this.resetAt,
    this.requiresReview = false,
  });

  final String featureCode;
  final String accessMode;
  final bool isAllowed;
  final int requiredScore;
  final String message;
  final int? maxUsage;
  final int? windowMinutes;
  final int? remainingUsage;
  final DateTime? resetAt;
  final bool requiresReview;

  factory CredibilityFeatureAccessModel.fromJson(Map<String, dynamic> json) {
    return CredibilityFeatureAccessModel(
      featureCode: (json['featureCode'] ?? json['FeatureCode'] ?? '')
          .toString(),
      accessMode: (json['accessMode'] ?? json['AccessMode'] ?? 'Deny')
          .toString(),
      isAllowed: json['isAllowed'] ?? json['IsAllowed'] ?? false,
      requiredScore:
          ((json['requiredScore'] ?? json['RequiredScore']) as num?)?.toInt() ??
          0,
      message: (json['message'] ?? json['Message'] ?? '').toString(),
      maxUsage: ((json['maxUsage'] ?? json['MaxUsage']) as num?)?.toInt(),
      windowMinutes: ((json['windowMinutes'] ?? json['WindowMinutes']) as num?)
          ?.toInt(),
      remainingUsage:
          ((json['remainingUsage'] ?? json['RemainingUsage']) as num?)?.toInt(),
      resetAt: _optionalDate(json['resetAt'] ?? json['ResetAt']),
      requiresReview: json['requiresReview'] ?? json['RequiresReview'] ?? false,
    );
  }

  static DateTime? _optionalDate(Object? value) =>
      value == null ? null : DateTime.tryParse(value.toString());
}

class CredibilityAccessStatusModel {
  const CredibilityAccessStatusModel({
    required this.score,
    required this.level,
    required this.requiredScoreForFullAccess,
    required this.features,
  });

  final int score;
  final String level;
  final int requiredScoreForFullAccess;
  final List<CredibilityFeatureAccessModel> features;

  CredibilityFeatureAccessModel? feature(String featureCode) {
    for (final feature in features) {
      if (feature.featureCode == featureCode) return feature;
    }
    return null;
  }

  factory CredibilityAccessStatusModel.fromJson(Map<String, dynamic> json) {
    final rawFeatures = json['features'] ?? json['Features'];
    return CredibilityAccessStatusModel(
      score: ((json['score'] ?? json['Score']) as num?)?.toInt() ?? 0,
      level: (json['level'] ?? json['Level'] ?? 'Critical').toString(),
      requiredScoreForFullAccess:
          ((json['requiredScoreForFullAccess'] ??
                      json['RequiredScoreForFullAccess'])
                  as num?)
              ?.toInt() ??
          90,
      features: rawFeatures is List
          ? rawFeatures
                .whereType<Map>()
                .map(
                  (item) => CredibilityFeatureAccessModel.fromJson(
                    Map<String, dynamic>.from(item),
                  ),
                )
                .toList(growable: false)
          : const <CredibilityFeatureAccessModel>[],
    );
  }
}

class CredibilityHistoryModel {
  final String historyId;
  final int pointDelta;
  final int balanceAfter;
  final String reason;
  final DateTime createdAt;
  final String? restoreRequestStatus;
  final String? penaltyAppealId;
  final int? restoredPoints;
  final String? restoreReviewNote;
  final DateTime? restoreReviewedAt;

  CredibilityHistoryModel({
    required this.historyId,
    required this.pointDelta,
    required this.balanceAfter,
    required this.reason,
    required this.createdAt,
    this.restoreRequestStatus,
    this.penaltyAppealId,
    this.restoredPoints,
    this.restoreReviewNote,
    this.restoreReviewedAt,
  });

  factory CredibilityHistoryModel.fromJson(Map<String, dynamic> json) {
    return CredibilityHistoryModel(
      historyId: json['historyId'] ?? json['HistoryId'] ?? '',
      pointDelta: json['pointDelta'] ?? json['PointDelta'] ?? 0,
      balanceAfter: json['balanceAfter'] ?? json['BalanceAfter'] ?? 0,
      reason: json['reason'] ?? json['Reason'] ?? '',
      createdAt: json['createdAt'] != null
          ? DateTime.parse(json['createdAt'])
          : (json['CreatedAt'] != null
                ? DateTime.parse(json['CreatedAt'])
                : DateTime.now()),
      penaltyAppealId: json['penaltyAppealId'] as String?,
      restoreRequestStatus:
          json['restoreRequestStatus'] ?? json['RestoreRequestStatus'],
      restoredPoints:
          ((json['restoredPoints'] ?? json['RestoredPoints']) as num?)?.toInt(),
      restoreReviewNote: json['restoreReviewNote'] ?? json['RestoreReviewNote'],
      restoreReviewedAt: _optionalDate(
        json['restoreReviewedAt'] ?? json['RestoreReviewedAt'],
      ),
    );
  }

  static DateTime? _optionalDate(Object? value) =>
      value == null ? null : DateTime.tryParse(value.toString());
}

class CredibilityHistoryPageModel {
  const CredibilityHistoryPageModel({
    required this.items,
    required this.pageNumber,
    required this.totalPages,
    required this.totalItems,
  });

  final List<CredibilityHistoryModel> items;
  final int pageNumber;
  final int totalPages;
  final int totalItems;
}

class CredibilityCheckInModel {
  const CredibilityCheckInModel({
    required this.serverDate,
    required this.checkedInToday,
    required this.currentStreak,
    required this.daysUntilReward,
    required this.nextRewardPoints,
    required this.rewardPoints,
    required this.credibilityScore,
    required this.credibilityStatus,
    this.checkedInAt,
  });

  final DateTime serverDate;
  final bool checkedInToday;
  final int currentStreak;
  final int daysUntilReward;
  final int nextRewardPoints;
  final int rewardPoints;
  final int credibilityScore;
  final String credibilityStatus;
  final DateTime? checkedInAt;

  factory CredibilityCheckInModel.fromJson(Map<String, dynamic> json) {
    final rawCheckedInAt = json['checkedInAt'] ?? json['CheckedInAt'];
    return CredibilityCheckInModel(
      serverDate: DateTime.parse(
        (json['serverDate'] ?? json['ServerDate']).toString(),
      ),
      checkedInToday: json['checkedInToday'] ?? json['CheckedInToday'] ?? false,
      currentStreak:
          ((json['currentStreak'] ?? json['CurrentStreak']) as num?)?.toInt() ??
          0,
      daysUntilReward:
          ((json['daysUntilReward'] ?? json['DaysUntilReward']) as num?)
              ?.toInt() ??
          7,
      nextRewardPoints:
          ((json['nextRewardPoints'] ?? json['NextRewardPoints']) as num?)
              ?.toInt() ??
          8,
      rewardPoints:
          ((json['rewardPoints'] ?? json['RewardPoints']) as num?)?.toInt() ??
          0,
      credibilityScore:
          ((json['credibilityScore'] ?? json['CredibilityScore']) as num?)
              ?.toInt() ??
          0,
      credibilityStatus:
          json['credibilityStatus'] ?? json['CredibilityStatus'] ?? 'Critical',
      checkedInAt: rawCheckedInAt == null
          ? null
          : DateTime.tryParse(rawCheckedInAt.toString()),
    );
  }
}

class CredibilityModel {
  final String userId;
  final String fullName;
  final String email;
  final String userType;
  final int credibilityScore;
  final String credibilityStatus;
  final int? supportPoints;
  final String? supporterStatus;
  final SupporterLifecycleModel? supporterLifecycle;
  final int? tasksDone;
  final int? tasksResolved;
  final double? avgResponseSeconds;
  final List<CredibilityHistoryModel> recentHistories;

  CredibilityModel({
    required this.userId,
    required this.fullName,
    required this.email,
    required this.userType,
    required this.credibilityScore,
    required this.credibilityStatus,
    this.supportPoints,
    this.supporterStatus,
    this.supporterLifecycle,
    this.tasksDone,
    this.tasksResolved,
    this.avgResponseSeconds,
    required this.recentHistories,
  });

  factory CredibilityModel.fromJson(Map<String, dynamic> json) {
    var rawHistories = json['recentHistories'] ?? json['RecentHistories'] ?? [];
    List<CredibilityHistoryModel> historiesList = [];
    if (rawHistories is List) {
      historiesList = rawHistories
          .map((h) => CredibilityHistoryModel.fromJson(h))
          .toList();
    }

    final rawAvg = json['avgResponseSeconds'] ?? json['AvgResponseSeconds'];
    double? avgSec;
    if (rawAvg is num) {
      avgSec = rawAvg.toDouble();
    } else if (rawAvg is String) {
      avgSec = double.tryParse(rawAvg);
    }

    return CredibilityModel(
      userId: json['userId'] ?? json['UserId'] ?? '',
      fullName: json['fullName'] ?? json['FullName'] ?? '',
      email: json['email'] ?? json['Email'] ?? '',
      userType: json['userType'] ?? json['UserType'] ?? '',
      credibilityScore:
          json['credibilityScore'] ?? json['CredibilityScore'] ?? 0,
      credibilityStatus:
          json['credibilityStatus'] ?? json['CredibilityStatus'] ?? 'Standard',
      supportPoints: json['supportPoints'] ?? json['SupportPoints'],
      supporterStatus: json['supporterStatus'] ?? json['SupporterStatus'],
      supporterLifecycle: _lifecycle(
        json['supporterLifecycle'] ?? json['SupporterLifecycle'],
      ),
      tasksDone: json['tasksDone'] ?? json['TasksDone'],
      tasksResolved: json['tasksResolved'] ?? json['TasksResolved'],
      avgResponseSeconds: avgSec,
      recentHistories: historiesList,
    );
  }

  static SupporterLifecycleModel? _lifecycle(Object? raw) => raw is Map
      ? SupporterLifecycleModel.fromJson(Map<String, dynamic>.from(raw))
      : null;
}

class SupporterLifecycleModel {
  const SupporterLifecycleModel({
    required this.statusLabel,
    required this.statusDescription,
    required this.canReceiveNewRescue,
    required this.demotionCount,
    required this.canRequestReinstatement,
    required this.events,
    this.supporterStatus,
    this.lastDemotedAt,
    this.lastDemotionReason,
    this.cooldownUntil,
  });

  final String? supporterStatus;
  final String statusLabel;
  final String statusDescription;
  final bool canReceiveNewRescue;
  final int demotionCount;
  final DateTime? lastDemotedAt;
  final String? lastDemotionReason;
  final DateTime? cooldownUntil;
  final bool canRequestReinstatement;
  final List<SupporterLifecycleEventModel> events;

  factory SupporterLifecycleModel.fromJson(Map<String, dynamic> json) {
    final rawEvents = json['events'] ?? json['Events'];
    return SupporterLifecycleModel(
      supporterStatus: (json['supporterStatus'] ?? json['SupporterStatus'])
          ?.toString(),
      statusLabel: (json['statusLabel'] ?? json['StatusLabel'] ?? 'Unknown')
          .toString(),
      statusDescription:
          (json['statusDescription'] ?? json['StatusDescription'] ?? '')
              .toString(),
      canReceiveNewRescue:
          json['canReceiveNewRescue'] ?? json['CanReceiveNewRescue'] ?? false,
      demotionCount:
          ((json['demotionCount'] ?? json['DemotionCount']) as num?)?.toInt() ??
          0,
      lastDemotedAt: _date(json['lastDemotedAt'] ?? json['LastDemotedAt']),
      lastDemotionReason:
          (json['lastDemotionReason'] ?? json['LastDemotionReason'])
              ?.toString(),
      cooldownUntil: _date(json['cooldownUntil'] ?? json['CooldownUntil']),
      canRequestReinstatement:
          json['canRequestReinstatement'] ??
          json['CanRequestReinstatement'] ??
          false,
      events: rawEvents is List
          ? rawEvents
                .whereType<Map>()
                .map(
                  (item) => SupporterLifecycleEventModel.fromJson(
                    Map<String, dynamic>.from(item),
                  ),
                )
                .toList(growable: false)
          : const [],
    );
  }

  static DateTime? _date(Object? value) =>
      value == null ? null : DateTime.tryParse(value.toString());
}

class SupporterLifecycleEventModel {
  const SupporterLifecycleEventModel({
    required this.eventType,
    required this.reason,
    required this.effectiveAt,
  });
  final String eventType;
  final String reason;
  final DateTime effectiveAt;

  factory SupporterLifecycleEventModel.fromJson(Map<String, dynamic> json) =>
      SupporterLifecycleEventModel(
        eventType: (json['eventType'] ?? json['EventType'] ?? 'status_changed')
            .toString(),
        reason: (json['reason'] ?? json['Reason'] ?? 'No reason provided')
            .toString(),
        effectiveAt:
            DateTime.tryParse(
              (json['effectiveAt'] ?? json['EffectiveAt'] ?? '').toString(),
            ) ??
            DateTime.fromMillisecondsSinceEpoch(0),
      );
}

class CredibilityRestoreRequestModel {
  const CredibilityRestoreRequestModel({
    required this.restoreRequestId,
    required this.requesterUserId,
    required this.credibilityHistoryId,
    required this.requestContent,
    required this.status,
    required this.createdAt,
  });

  final String restoreRequestId;
  final String requesterUserId;
  final String credibilityHistoryId;
  final String requestContent;
  final String status;
  final DateTime createdAt;

  factory CredibilityRestoreRequestModel.fromJson(Map<String, dynamic> json) {
    return CredibilityRestoreRequestModel(
      restoreRequestId:
          json['restoreRequestId'] ?? json['RestoreRequestId'] ?? '',
      requesterUserId: json['requesterUserId'] ?? json['RequesterUserId'] ?? '',
      credibilityHistoryId:
          json['credibilityHistoryId'] ?? json['CredibilityHistoryId'] ?? '',
      requestContent: json['requestContent'] ?? json['RequestContent'] ?? '',
      status: json['status'] ?? json['Status'] ?? 'pending',
      createdAt: DateTime.parse(
        json['createdAt'] ??
            json['CreatedAt'] ??
            DateTime.now().toIso8601String(),
      ),
    );
  }
}
