class PenaltyModel {
  const PenaltyModel({
    required this.penaltyId,
    required this.behaviorId,
    required this.behaviorCode,
    required this.behaviorName,
    required this.penaltyName,
    required this.credibilityDeduction,
    required this.supportPointDeduction,
    required this.suspensionMinutes,
    required this.isActive,
  });

  final String penaltyId;
  final String behaviorId;
  final String behaviorCode;
  final String behaviorName;
  final String penaltyName;
  final int credibilityDeduction;
  final int supportPointDeduction;
  final int suspensionMinutes;
  final bool isActive;

  factory PenaltyModel.fromJson(Map<String, dynamic> json) => PenaltyModel(
    penaltyId: json['penaltyId'] as String? ?? '',
    behaviorId: json['behaviorId'] as String? ?? '',
    behaviorCode: json['behaviorCode'] as String? ?? '',
    behaviorName: json['behaviorName'] as String? ?? '',
    penaltyName: json['penaltyName'] as String? ?? '',
    credibilityDeduction: json['credibilityDeduction'] as int? ?? 0,
    supportPointDeduction: json['supportPointDeduction'] as int? ?? 0,
    suspensionMinutes: json['suspensionMinutes'] as int? ?? 0,
    isActive: json['isActive'] as bool? ?? false,
  );
}

class PenaltyListModel {
  const PenaltyListModel({required this.totalItems, required this.items});

  final int totalItems;
  final List<PenaltyModel> items;

  factory PenaltyListModel.fromJson(Map<String, dynamic> json) {
    final rawItems = json['items'];
    if (rawItems is! List) throw const FormatException('Invalid penalty list.');
    return PenaltyListModel(
      totalItems: json['totalItems'] as int? ?? rawItems.length,
      items: rawItems
          .whereType<Map<String, dynamic>>()
          .map(PenaltyModel.fromJson)
          .toList(growable: false),
    );
  }
}
