class NotificationModel {
  const NotificationModel({
    required this.id,
    required this.title,
    required this.summary,
    required this.type,
    required this.createdAt,
    required this.isRead,
  });

  final String id;
  final String title;
  final String summary;
  final String type;
  final DateTime createdAt;
  final bool isRead;

  factory NotificationModel.fromJson(Map<String, dynamic> json) =>
      NotificationModel(
        id: json['notificationId'].toString(),
        title: (json['title'] ?? '').toString(),
        summary: (json['summary'] ?? '').toString(),
        type: (json['notificationType'] ?? '').toString(),
        createdAt: DateTime.parse(json['createdAt'].toString()),
        isRead: json['isRead'] == true,
      );

  NotificationModel markRead() => NotificationModel(
    id: id,
    title: title,
    summary: summary,
    type: type,
    createdAt: createdAt,
    isRead: true,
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
  });

  final String title;
  final String content;
  final DateTime createdAt;
  final String type;
  final bool isExpired;
  final String? targetId, targetType;

  factory NotificationDetail.fromJson(Map<String, dynamic> json) =>
      NotificationDetail(
        title: (json['title'] ?? '').toString(),
        content: (json['content'] ?? '').toString(),
        createdAt: DateTime.parse(json['createdAt'].toString()),
        type: (json['notificationType'] ?? '').toString(),
        isExpired: json['isExpired'] == true,
        targetId: json['targetId'] as String?,
        targetType: json['targetType'] as String?,
      );
}
