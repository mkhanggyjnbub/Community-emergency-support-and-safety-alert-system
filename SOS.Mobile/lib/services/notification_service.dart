import 'package:flutter/foundation.dart';

import '../data/remote/notification_api.dart';
import '../models/notification_model.dart';
import 'firebase_service.dart';

class NotificationService {
  NotificationService(this._firebase, this._api);

  final FirebaseService _firebase;
  final NotificationApi _api;

  Future<bool> start(ValueChanged<NotificationModel> onEmergency) =>
      _firebase.start(registerToken: _api.registerPushToken, onEmergency: onEmergency);

  Future<void> stop() => _firebase.stop();
}
