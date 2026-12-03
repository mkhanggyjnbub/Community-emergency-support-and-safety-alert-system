import 'package:flutter/foundation.dart';

import '../data/remote/notification_api.dart';
import '../models/notification_model.dart';
import 'firebase_service.dart';

class NotificationService {
  NotificationService(this._firebase, this._api);

  final FirebaseService _firebase;
  final NotificationApi _api;

  Future<bool> start(
    ValueChanged<NotificationModel> onNotification, {
    required ValueChanged<NotificationModel> onTap,
  }) => _firebase.start(
    registerToken: _api.registerPushToken,
    onNotification: onNotification,
    onTap: onTap,
  );

  Future<void> stop() => _firebase.stop();

  Future<void> refreshRegistration() =>
      _firebase.refreshRegistration(_api.registerPushToken);

  bool showForegroundNotification(NotificationModel notification) =>
      _firebase.showForegroundNotification(notification);

  Future<void> signOut() async {
    try {
      await _api.unregisterPushToken();
    } finally {
      await _firebase.stop(deleteToken: true);
    }
  }
}
