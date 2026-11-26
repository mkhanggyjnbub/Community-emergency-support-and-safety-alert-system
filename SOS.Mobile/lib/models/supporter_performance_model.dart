class SupporterPerformanceModel {
  const SupporterPerformanceModel({
    required this.supportPoints,
    required this.assignedTasks,
    required this.completedTasks,
    required this.cancelledTasks,
    required this.declinedTasks,
    required this.successRate,
    required this.averageResponseSeconds,
  });

  final int supportPoints;
  final int assignedTasks;
  final int completedTasks;
  final int cancelledTasks;
  final int declinedTasks;
  final double successRate;
  final double averageResponseSeconds;

  factory SupporterPerformanceModel.fromJson(Map<String, dynamic> json) =>
      SupporterPerformanceModel(
        supportPoints: (json['supportPoints'] as num?)?.toInt() ?? 0,
        assignedTasks: (json['assignedTasks'] as num?)?.toInt() ?? 0,
        completedTasks: (json['completedTasks'] as num?)?.toInt() ?? 0,
        cancelledTasks: (json['cancelledTasks'] as num?)?.toInt() ?? 0,
        declinedTasks: (json['declinedTasks'] as num?)?.toInt() ?? 0,
        successRate: (json['successRate'] as num?)?.toDouble() ?? 0,
        averageResponseSeconds:
            (json['averageResponseSeconds'] as num?)?.toDouble() ?? 0,
      );
}

class SupportPointHistoryModel {
  const SupportPointHistoryModel({
    required this.id,
    required this.pointDelta,
    required this.balanceAfter,
    required this.reason,
    required this.createdAt,
    this.restoreRequestStatus,
    this.penaltyAppealId,
  });

  final String id;
  final int pointDelta;
  final int balanceAfter;
  final String reason;
  final DateTime createdAt;
  final String? restoreRequestStatus;
  final String? penaltyAppealId;

  factory SupportPointHistoryModel.fromJson(Map<String, dynamic> json) =>
      SupportPointHistoryModel(
        id: json['supportPointHistoryId'] as String? ?? '',
        pointDelta: (json['pointDelta'] as num?)?.toInt() ?? 0,
        balanceAfter: (json['balanceAfter'] as num?)?.toInt() ?? 0,
        reason: json['reason'] as String? ?? '',
        createdAt:
            DateTime.tryParse(json['createdAt'] as String? ?? '') ??
            DateTime.fromMillisecondsSinceEpoch(0),
        penaltyAppealId: json['penaltyAppealId'] as String?,
        restoreRequestStatus: json['restoreRequestStatus'] as String?,
      );
}

class SupportPointHistoryPageModel {
  const SupportPointHistoryPageModel({
    required this.items,
    required this.pageNumber,
    required this.totalPages,
    required this.totalItems,
  });

  final List<SupportPointHistoryModel> items;
  final int pageNumber;
  final int totalPages;
  final int totalItems;
}
