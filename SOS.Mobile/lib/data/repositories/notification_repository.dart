import '../../models/notification_model.dart';

abstract interface class NotificationRepository {
  Future<List<NotificationModel>> getNotifications();
}
