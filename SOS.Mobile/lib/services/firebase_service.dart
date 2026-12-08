import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';

import '../models/notification_model.dart';

class FirebaseService {
  FirebaseService({
    FirebaseMessaging? messaging,
    FlutterLocalNotificationsPlugin? localNotifications,
  }) : _messaging = messaging,
       _localNotifications =
           localNotifications ?? FlutterLocalNotificationsPlugin();

  static const _channelId = 'emergency_alerts';
  static const _channelName = 'Emergency alerts';
  static const _channelDescription = 'Urgent Community SOS alerts';

  FirebaseMessaging? _messaging;
  FirebaseMessaging get messaging => _messaging ??= FirebaseMessaging.instance;
  final FlutterLocalNotificationsPlugin _localNotifications;
  StreamSubscription<RemoteMessage>? _messageSubscription;
  StreamSubscription<RemoteMessage>? _openedSubscription;
  StreamSubscription<String>? _tokenSubscription;
  final Set<String> _handledTapIds = {};
  final Set<String> _shownNotificationIds = {};
  bool _localInitialized = false;
  bool _notificationsAuthorized = false;
  bool _localLaunchConsumed = false;
  int _generation = 0;

  Future<FirebaseApp> initialize() => Firebase.initializeApp();

  Future<bool> start({
    required Future<void> Function(String token) registerToken,
    required ValueChanged<NotificationModel> onNotification,
    required ValueChanged<NotificationModel> onTap,
  }) async {
    final generation = ++_generation;
    try {
      if (Firebase.apps.isEmpty) await initialize();
      await messaging.setForegroundNotificationPresentationOptions(
        // Android uses the local high-priority channel below. On iOS there is
        // no local foreground presentation, so APNs must show the banner.
        alert: !kIsWeb && Platform.isIOS,
        badge: true,
        sound: !kIsWeb && Platform.isIOS,
      );
      if (!kIsWeb && Platform.isAndroid) {
        await _initializeLocalNotifications(onTap);
      }
      var permission = await messaging.getNotificationSettings();
      if (permission.authorizationStatus == AuthorizationStatus.notDetermined) {
        permission = await messaging.requestPermission(
          alert: true,
          badge: true,
          sound: true,
        );
      }
      _notificationsAuthorized =
          permission.authorizationStatus == AuthorizationStatus.authorized ||
          permission.authorizationStatus == AuthorizationStatus.provisional;
      if (generation != _generation) return false;

      await _messageSubscription?.cancel();
      await _openedSubscription?.cancel();
      await _tokenSubscription?.cancel();
      _messageSubscription = FirebaseMessaging.onMessage.listen((message) {
        if (generation != _generation) return;
        final notification = _toNotification(message);
        if (notification == null) return;
        onNotification(notification);
        if (notification.type != 'device_login_approval') {
          showForegroundNotification(notification);
        }
      });
      _openedSubscription = FirebaseMessaging.onMessageOpenedApp.listen((
        message,
      ) {
        if (generation != _generation) return;
        final notification = _toNotification(message);
        if (notification != null) _handleTap(notification, onTap);
      });
      _tokenSubscription = messaging.onTokenRefresh.listen((token) {
        if (generation != _generation) return;
        registerToken(token).catchError((Object error) {
          debugPrint('Unable to register refreshed push token: $error');
        });
      });

      var tokenRegistered = false;
      final token = await messaging.getToken();
      if (generation != _generation) return false;
      if (token != null && token.isNotEmpty) {
        try {
          await registerToken(token);
          tokenRegistered = true;
        } catch (error) {
          debugPrint('Unable to register push token: $error');
        }
      }
      final initialMessage = await messaging.getInitialMessage();
      if (generation != _generation) return false;
      final initialNotification = initialMessage == null
          ? null
          : _toNotification(initialMessage);
      if (initialNotification != null) _handleTap(initialNotification, onTap);
      if (!_localLaunchConsumed && !kIsWeb && Platform.isAndroid) {
        _localLaunchConsumed = true;
        final launch = await _localNotifications
            .getNotificationAppLaunchDetails();
        final payload = launch?.notificationResponse?.payload;
        if (launch?.didNotificationLaunchApp == true && payload != null) {
          final notification = _fromPayload(payload);
          if (notification != null) _handleTap(notification, onTap);
        }
      }
      return tokenRegistered && _notificationsAuthorized;
    } catch (error) {
      debugPrint('Firebase messaging is unavailable: $error');
      return false;
    }
  }

  Future<void> _initializeLocalNotifications(
    ValueChanged<NotificationModel> onTap,
  ) async {
    await _localNotifications.initialize(
      settings: const InitializationSettings(
        android: AndroidInitializationSettings('ic_stat_notification'),
      ),
      onDidReceiveNotificationResponse: (response) {
        final notification = _fromPayload(response.payload);
        if (notification != null) _handleTap(notification, onTap);
      },
    );
    if (!_localInitialized) {
      await _localNotifications
          .resolvePlatformSpecificImplementation<
            AndroidFlutterLocalNotificationsPlugin
          >()
          ?.createNotificationChannel(
            const AndroidNotificationChannel(
              _channelId,
              _channelName,
              description: _channelDescription,
              importance: Importance.high,
            ),
          );
      _localInitialized = true;
    }
  }

  Future<void> _showAndroidNotification(NotificationModel notification) async {
    try {
      await _localNotifications.show(
        id: notification.id.hashCode & 0x7fffffff,
        title: notification.title,
        body: notification.summary,
        notificationDetails: const NotificationDetails(
          android: AndroidNotificationDetails(
            _channelId,
            _channelName,
            channelDescription: _channelDescription,
            importance: Importance.high,
            priority: Priority.high,
            visibility: NotificationVisibility.public,
            icon: 'ic_stat_notification',
          ),
        ),
        payload: jsonEncode(_toPayload(notification)),
      );
    } catch (error) {
      _shownNotificationIds.remove(notification.id);
      debugPrint('Unable to show Android notification: $error');
    }
  }

  /// SignalR and FCM can report the same saved notification in either order.
  bool showForegroundNotification(NotificationModel notification) {
    if (kIsWeb ||
        !Platform.isAndroid ||
        !_localInitialized ||
        !_notificationsAuthorized) {
      return false;
    }
    if (_shownNotificationIds.add(notification.id)) {
      unawaited(_showAndroidNotification(notification));
    }
    return true;
  }

  void _handleTap(
    NotificationModel notification,
    ValueChanged<NotificationModel> onTap,
  ) {
    if (_handledTapIds.add(notification.id)) onTap(notification);
  }

  NotificationModel? _toNotification(RemoteMessage message) {
    final id = message.data['notificationId'] ?? message.messageId;
    if (id == null || id.isEmpty) return null;
    return NotificationModel(
      id: id,
      title:
          message.data['title'] ?? message.notification?.title ?? 'SOS alert',
      summary: message.data['content'] ?? message.notification?.body ?? '',
      type:
          message.data['notificationType'] ?? message.data['type'] ?? 'normal',
      createdAt:
          DateTime.tryParse(message.data['createdAt'] ?? '')?.toUtc() ??
          DateTime.now().toUtc(),
      isRead: false,
      senderName: message.data['senderName'] ?? 'Community SOS',
      senderRole: message.data['senderRole'] ?? 'System',
      targetType: message.data['targetType'],
      targetId: message.data['targetId'],
    );
  }

  Map<String, String?> _toPayload(NotificationModel notification) => {
    'notificationId': notification.id,
    'notificationType': notification.type,
    'title': notification.title,
    'content': notification.summary,
    'createdAt': notification.createdAt.toUtc().toIso8601String(),
    'senderName': notification.senderName,
    'senderRole': notification.senderRole,
    'targetType': notification.targetType,
    'targetId': notification.targetId,
  };

  NotificationModel? _fromPayload(String? payload) {
    if (payload == null || payload.isEmpty) return null;
    try {
      final data = Map<String, dynamic>.from(jsonDecode(payload) as Map);
      return NotificationModel.fromJson(data);
    } catch (_) {
      return null;
    }
  }

  Future<void> refreshRegistration(
    Future<void> Function(String token) registerToken,
  ) async {
    if (_messaging == null || _messageSubscription == null) return;
    final generation = _generation;
    try {
      final permission = await messaging.getNotificationSettings();
      _notificationsAuthorized =
          permission.authorizationStatus == AuthorizationStatus.authorized ||
          permission.authorizationStatus == AuthorizationStatus.provisional;
      final token = await messaging.getToken();
      if (generation == _generation && token != null && token.isNotEmpty) {
        await registerToken(token);
      }
    } catch (error) {
      debugPrint('Unable to refresh push token registration: $error');
    }
  }

  Future<void> stop({bool deleteToken = false}) async {
    _generation++;
    await _messageSubscription?.cancel();
    await _openedSubscription?.cancel();
    await _tokenSubscription?.cancel();
    _messageSubscription = null;
    _openedSubscription = null;
    _tokenSubscription = null;
    _handledTapIds.clear();
    _shownNotificationIds.clear();
    _notificationsAuthorized = false;
    if (deleteToken && _messaging != null) {
      try {
        await _messaging!.deleteToken();
      } catch (error) {
        debugPrint('Unable to delete FCM token during sign-out: $error');
      }
    }
  }
}
