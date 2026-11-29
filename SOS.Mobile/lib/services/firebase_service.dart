import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';

import '../models/notification_model.dart';

class FirebaseService {
  FirebaseService({FirebaseMessaging? messaging}) : _messaging = messaging;

  FirebaseMessaging? _messaging;
  FirebaseMessaging get messaging => _messaging ??= FirebaseMessaging.instance;

  StreamSubscription<RemoteMessage>? _messageSubscription;
  StreamSubscription<String>? _tokenSubscription;

  Future<FirebaseApp> initialize() => Firebase.initializeApp();

  Future<bool> start({
    required Future<void> Function(String token) registerToken,
    required ValueChanged<NotificationModel> onEmergency,
  }) async {
    try {
      if (Firebase.apps.isEmpty) await initialize();
      final permission = await messaging.requestPermission(
        alert: true,
        badge: true,
        sound: true,
      );
      if (permission.authorizationStatus == AuthorizationStatus.denied) {
        return false;
      }
      await messaging.setForegroundNotificationPresentationOptions(
        alert: false,
        badge: true,
        sound: false,
      );
      final token = await messaging.getToken();
      if (token != null && token.isNotEmpty) await registerToken(token);
      await _messageSubscription?.cancel();
      await _tokenSubscription?.cancel();
      _messageSubscription = FirebaseMessaging.onMessage.listen((message) {
        final notification = _toEmergency(message);
        if (notification != null) onEmergency(notification);
      });
      _tokenSubscription = messaging.onTokenRefresh.listen((token) {
        registerToken(token).catchError((Object error) {
          debugPrint('Unable to register refreshed push token: $error');
        });
      });
      return true;
    } catch (error) {
      // Native Firebase config is deployment-specific; REST/SignalR continue to work.
      debugPrint('Firebase messaging is unavailable: $error');
      return false;
    }
  }

  NotificationModel? _toEmergency(RemoteMessage message) {
    final type = message.data['notificationType'] ?? message.data['type'];
    if (!const {'emergency', 'sos_alert'}.contains(type)) return null;
    final id = message.data['notificationId'] ?? message.messageId;
    if (id == null || id.isEmpty) return null;
    return NotificationModel(
      id: id,
      title:
          message.data['title'] ??
          message.notification?.title ??
          'Emergency alert',
      summary: message.data['content'] ?? message.notification?.body ?? '',
      type: type!,
      createdAt:
          DateTime.tryParse(message.data['createdAt'] ?? '')?.toUtc() ??
          DateTime.now().toUtc(),
      isRead: false,
      senderName: message.data['senderName'] ?? 'Community SOS',
      senderRole: message.data['senderRole'] ?? 'Dispatcher',
    );
  }

  Future<void> stop() async {
    await _messageSubscription?.cancel();
    await _tokenSubscription?.cancel();
    _messageSubscription = null;
    _tokenSubscription = null;
  }
}
