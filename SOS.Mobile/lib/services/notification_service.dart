import 'package:firebase_messaging/firebase_messaging.dart';

class NotificationService {
  const NotificationService();

  Future<void> handleRemoteMessage(RemoteMessage message) async {
    // Notification presentation will be implemented with the UI layer.
  }

  Future<void> showLocalNotification({
    required String title,
    required String body,
  }) async {
    // Local notification presentation will be implemented later.
  }
}
