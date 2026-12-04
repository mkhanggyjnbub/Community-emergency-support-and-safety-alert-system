import 'dart:async';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:shared_preferences/shared_preferences.dart';

class NotificationService {
  static const title = 'Community SOS Staff';
  static const body = 'You have a new notification.';
  static const _permissionAskedKey = 'staff_notification_permission_asked';
  static final _channel = AndroidNotificationChannel(
    'staff_notifications',
    'Staff notifications',
    description: 'Notifications assigned to your Community SOS staff account.',
    importance: Importance.high,
    enableVibration: true,
    vibrationPattern: Int64List.fromList([0, 220, 110, 220]),
  );

  final _local = FlutterLocalNotificationsPlugin();
  final _shownIds = <String>{};
  final _tappedIds = <String>{};
  final _subscriptions = <StreamSubscription<Object>>[];
  FirebaseMessaging? _messaging;
  Future<void> Function(String)? _registerToken;
  String? _registeredToken;
  bool _permission = false;
  bool _localReady = false;
  int _generation = 0;

  bool get _supportsSystemNotifications =>
      !kIsWeb &&
      (defaultTargetPlatform == TargetPlatform.android ||
          defaultTargetPlatform == TargetPlatform.iOS);

  AndroidFlutterLocalNotificationsPlugin? get _android => _local
      .resolvePlatformSpecificImplementation<
        AndroidFlutterLocalNotificationsPlugin
      >();

  IOSFlutterLocalNotificationsPlugin? get _apple => _local
      .resolvePlatformSpecificImplementation<
        IOSFlutterLocalNotificationsPlugin
      >();

  Future<void> requestPermissionOnce() async {
    if (!_supportsSystemNotifications) return;
    try {
      final preferences = await SharedPreferences.getInstance();
      if (preferences.getBool(_permissionAskedKey) == true) return;
      final enabled = await _notificationsEnabled();
      final recorded = await preferences.setBool(_permissionAskedKey, true);
      if (enabled || !recorded) return;
      if (defaultTargetPlatform == TargetPlatform.android) {
        await _android?.requestNotificationsPermission();
      } else {
        await _apple?.requestPermissions(alert: true, badge: true, sound: true);
      }
    } catch (_) {
      // Staff can sign in and read the inbox if permission is unavailable.
    }
  }

  Future<bool> _notificationsEnabled() async {
    if (defaultTargetPlatform == TargetPlatform.android) {
      return await _android?.areNotificationsEnabled() == true;
    }
    final settings = await _apple?.checkPermissions();
    return settings?.isEnabled == true ||
        settings?.isProvisionalEnabled == true;
  }

  Future<void> start({
    required Future<void> Function(String) registerToken,
    required VoidCallback onReceived,
    required ValueChanged<String> onOpen,
  }) async {
    if (!_supportsSystemNotifications) return;
    final generation = ++_generation;
    void open(String? id) {
      if (generation == _generation && id != null && _tappedIds.add(id)) {
        onOpen(id);
      }
    }

    try {
      await _local.initialize(
        settings: const InitializationSettings(
          android: AndroidInitializationSettings('ic_stat_notification'),
          iOS: DarwinInitializationSettings(
            requestAlertPermission: false,
            requestBadgePermission: false,
            requestSoundPermission: false,
          ),
        ),
        onDidReceiveNotificationResponse: (response) => open(response.payload),
      );
      if (generation != _generation) return;
      _localReady = true;
      await _android?.createNotificationChannel(_channel);
      final enabled = await _notificationsEnabled();
      if (generation != _generation) return;
      _permission = enabled;
      final launch = await _local.getNotificationAppLaunchDetails();
      if (launch?.didNotificationLaunchApp == true) {
        open(launch?.notificationResponse?.payload);
      }
      if (generation != _generation) return;
    } catch (_) {
      // The inbox remains usable if the platform denies notification setup.
      return;
    }

    try {
      if (Firebase.apps.isEmpty) await Firebase.initializeApp();
      final messaging = FirebaseMessaging.instance;
      await messaging.setForegroundNotificationPresentationOptions(
        alert: false,
        sound: false,
        badge: false,
      );
      if (generation != _generation) return;
      _messaging = messaging;

      Future<void> register(String token) async {
        if (generation != _generation ||
            !_permission ||
            token == _registeredToken) {
          return;
        }
        try {
          await registerToken(token);
          if (generation == _generation) _registeredToken = token;
        } catch (_) {
          debugPrint('Staff push registration could not be updated.');
        }
      }

      _registerToken = register;

      _subscriptions.add(
        FirebaseMessaging.onMessage.listen((message) {
          final id = _id(message);
          if (generation != _generation || id == null) return;
          onReceived();
          unawaited(alert(id));
        }),
      );
      _subscriptions.add(
        FirebaseMessaging.onMessageOpenedApp.listen(
          (message) => open(_id(message)),
        ),
      );
      _subscriptions.add(
        messaging.onTokenRefresh.listen((token) => unawaited(register(token))),
      );
      final initial = await messaging.getInitialMessage();
      if (initial != null) open(_id(initial));
      await refreshRegistration();
    } catch (_) {
      debugPrint(
        'Staff Firebase push is unavailable. Foreground alerts use SignalR.',
      );
    }
  }

  String? _id(RemoteMessage message) =>
      message.data['staffNotificationId'] as String?;

  Future<void> refreshRegistration() async {
    if (!_localReady) return;
    final generation = _generation;
    try {
      final enabled = await _notificationsEnabled();
      if (generation != _generation) return;
      _permission = enabled;
      final messaging = _messaging;
      final register = _registerToken;
      if (!enabled || messaging == null || register == null) return;
      if (defaultTargetPlatform == TargetPlatform.iOS &&
          await messaging.getAPNSToken() == null) {
        return;
      }
      final token = await messaging.getToken();
      if (token != null) await register(token);
    } catch (_) {
      debugPrint('Could not read the Staff push token.');
    }
  }

  Future<void> alert(String id) async {
    if (!_permission ||
        WidgetsBinding.instance.lifecycleState != AppLifecycleState.resumed ||
        !_shownIds.add(id)) {
      return;
    }
    if (_shownIds.length > 256) _shownIds.remove(_shownIds.first);
    try {
      await _local.show(
        id: id.hashCode & 0x7fffffff,
        title: title,
        body: body,
        notificationDetails: NotificationDetails(
          android: AndroidNotificationDetails(
            _channel.id,
            _channel.name,
            importance: Importance.high,
            priority: Priority.high,
            visibility: NotificationVisibility.private,
            enableVibration: true,
            vibrationPattern: _channel.vibrationPattern,
            onlyAlertOnce: true,
            tag: id,
          ),
          iOS: const DarwinNotificationDetails(
            presentAlert: true,
            presentBanner: true,
            presentList: true,
            presentSound: true,
          ),
        ),
        payload: id,
      );
    } catch (_) {
      _shownIds.remove(id);
    }
  }

  Future<void> stop({bool signOut = false}) async {
    _generation++;
    _permission = false;
    final subscriptions = _subscriptions.toList();
    _subscriptions.clear();
    final messaging = _messaging;
    _messaging = null;
    _registerToken = null;
    _registeredToken = null;
    await Future.wait(
      subscriptions.map((subscription) => subscription.cancel()),
    );
    _shownIds.clear();
    _tappedIds.clear();
    if (signOut) {
      try {
        await messaging?.deleteToken();
      } catch (_) {}
      if (_localReady) await _local.cancelAll();
    }
  }
}
