import 'credibility_model.dart';

class NotificationModel {
  const NotificationModel({
    required this.id,
    required this.title,
    required this.summary,
    required this.type,
    required this.createdAt,
    required this.isRead,
    this.senderName = 'Community SOS',
    this.senderRole = 'System',
    this.targetType,
    this.targetId,
  });

  final String id;
  final String title;
  final String summary;
  final String type;
  final DateTime createdAt;
  final bool isRead;
  final String senderName;
  final String senderRole;
  final String? targetType;
  final String? targetId;

  factory NotificationModel.fromJson(Map<String, dynamic> json) =>
      NotificationModel(
        id: json['notificationId'].toString(),
        title: (json['title'] ?? '').toString(),
        summary: (json['summary'] ?? '').toString(),
        type: (json['notificationType'] ?? '').toString(),
        createdAt: DateTime.parse(json['createdAt'].toString()),
        isRead: json['isRead'] == true,
        senderName: (json['senderName'] ?? 'Community SOS').toString(),
        senderRole: (json['senderRole'] ?? 'System').toString(),
        targetType: json['targetType']?.toString(),
        targetId: json['targetId']?.toString(),
      );

  NotificationModel markRead() => NotificationModel(
    id: id,
    title: title,
    summary: summary,
    type: type,
    createdAt: createdAt,
    isRead: true,
    senderName: senderName,
    senderRole: senderRole,
    targetType: targetType,
    targetId: targetId,
  );
}

class NotificationDetail {
  const NotificationDetail({
    required this.title,
    required this.content,
    required this.createdAt,
    required this.type,
    required this.isExpired,
    this.targetId,
    this.targetType,
<<<<<<< HEAD
    this.restorationHistory,
=======
    this.senderActorId,
>>>>>>> 77c0679f6cc994bd475b0d5eb49a4ea9badcab19
    this.safetyCircleRequest,
    this.safetyCircleRemoval,
    this.senderName = 'Community SOS',
    this.senderRole = 'System',
  });

  final String title;
  final String content;
  final DateTime createdAt;
  final String type;
  final bool isExpired;
  final String? targetId, targetType;
<<<<<<< HEAD
  final CredibilityHistoryModel? restorationHistory;
=======
  final String? senderActorId;
>>>>>>> 77c0679f6cc994bd475b0d5eb49a4ea9badcab19
  final SafetyCircleJoinRequestDetail? safetyCircleRequest;
  final SafetyCircleRemovalDetail? safetyCircleRemoval;
  final String senderName;
  final String senderRole;

  factory NotificationDetail.fromJson(Map<String, dynamic> json) =>
      NotificationDetail(
        title: (json['title'] ?? '').toString(),
        content: (json['content'] ?? '').toString(),
        createdAt: DateTime.parse(json['createdAt'].toString()),
        type: (json['notificationType'] ?? '').toString(),
        isExpired: json['isExpired'] == true,
        senderName: (json['senderName'] ?? 'Community SOS').toString(),
        senderRole: (json['senderRole'] ?? 'System').toString(),
        targetId: json['targetId'] as String?,
        targetType: json['targetType'] as String?,
<<<<<<< HEAD
        restorationHistory: json['restorationHistory'] is Map
            ? CredibilityHistoryModel.fromJson(
                Map<String, dynamic>.from(json['restorationHistory'] as Map),
              )
            : null,
=======
        senderActorId: json['senderActorId']?.toString(),
>>>>>>> 77c0679f6cc994bd475b0d5eb49a4ea9badcab19
        safetyCircleRequest: json['safetyCircleRequest'] is Map
            ? SafetyCircleJoinRequestDetail.fromJson(
                Map<String, dynamic>.from(json['safetyCircleRequest'] as Map),
              )
            : null,
        safetyCircleRemoval: json['safetyCircleRemoval'] is Map
            ? SafetyCircleRemovalDetail.fromJson(
                Map<String, dynamic>.from(json['safetyCircleRemoval'] as Map),
              )
            : null,
      );
}

class SafetyCircleRemovalDetail {
  const SafetyCircleRemovalDetail({
    required this.fullName,
    required this.removedAt,
    this.gender,
    this.age,
    this.phoneNumber,
    this.avatarUrl,
  });

  final String fullName;
  final DateTime removedAt;
  final String? gender;
  final int? age;
  final String? phoneNumber;
  final String? avatarUrl;

  factory SafetyCircleRemovalDetail.fromJson(Map<String, dynamic> json) =>
      SafetyCircleRemovalDetail(
        fullName: (json['fullName'] ?? '').toString(),
        removedAt: DateTime.parse(json['removedAt'].toString()),
        gender: json['gender']?.toString(),
        age: (json['age'] as num?)?.toInt(),
        phoneNumber: json['phoneNumber']?.toString(),
        avatarUrl: json['avatarUrl']?.toString(),
      );
}

class SafetyCircleJoinRequestDetail {
  const SafetyCircleJoinRequestDetail({
    required this.circleMemberId,
    required this.fullName,
    required this.status,
    required this.canReview,
    this.gender,
    this.age,
    this.phoneNumber,
    this.avatarUrl,
  });

  final String circleMemberId;
  final String fullName;
  final String status;
  final bool canReview;
  final String? gender;
  final int? age;
  final String? phoneNumber;
  final String? avatarUrl;

  factory SafetyCircleJoinRequestDetail.fromJson(Map<String, dynamic> json) =>
      SafetyCircleJoinRequestDetail(
        circleMemberId: json['circleMemberId'].toString(),
        fullName: (json['fullName'] ?? '').toString(),
        status: (json['status'] ?? '').toString(),
        canReview: json['canReview'] == true,
        gender: json['gender']?.toString(),
        age: (json['age'] as num?)?.toInt(),
        phoneNumber: json['phoneNumber']?.toString(),
        avatarUrl: json['avatarUrl']?.toString(),
      );
}
