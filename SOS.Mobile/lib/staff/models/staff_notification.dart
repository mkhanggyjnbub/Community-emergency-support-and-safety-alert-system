class StaffNotification {
  StaffNotification.fromJson(Map<String, dynamic> json)
    : id = json['notificationId'] as String,
      title = json['title'] as String,
      body = (json['content'] ?? json['summary'] ?? '').toString(),
      sender = (json['senderName'] ?? 'Community SOS').toString(),
      receivedAt = DateTime.parse(
        (json['receivedAt'] ?? json['createdAt']) as String,
      ).toLocal(),
      isRead = json['isRead'] == true;

  final String id;
  final String title;
  final String body;
  final String sender;
  final DateTime receivedAt;
  final bool isRead;
}
