class ViolationBehaviorModel {
  const ViolationBehaviorModel({
    required this.behaviorId,
    required this.behaviorCode,
    required this.behaviorName,
    required this.description,
    required this.severity,
    required this.isActive,
  });

  final String behaviorId;
  final String behaviorCode;
  final String behaviorName;
  final String description;
  final String severity;
  final bool isActive;

  factory ViolationBehaviorModel.fromJson(Map<String, dynamic> json) {
    return ViolationBehaviorModel(
      behaviorId: json['behaviorId'] as String? ?? '',
      behaviorCode: json['behaviorCode'] as String? ?? '',
      behaviorName: json['behaviorName'] as String? ?? '',
      description: json['description'] as String? ?? '',
      severity: json['severity'] as String? ?? '',
      isActive: json['isActive'] as bool? ?? false,
    );
  }
}

class ViolationBehaviorListModel {
  const ViolationBehaviorListModel({
    required this.totalItems,
    required this.items,
  });

  final int totalItems;
  final List<ViolationBehaviorModel> items;

  factory ViolationBehaviorListModel.fromJson(Map<String, dynamic> json) {
    final rawItems = json['items'];
    if (rawItems is! List) {
      throw const FormatException('Invalid violation behavior list.');
    }
    return ViolationBehaviorListModel(
      totalItems: json['totalItems'] as int? ?? rawItems.length,
      items: rawItems
          .whereType<Map<String, dynamic>>()
          .map(ViolationBehaviorModel.fromJson)
          .toList(growable: false),
    );
  }
}
