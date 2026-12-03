import 'dart:io';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';

class NotificationPermissionService {
  NotificationPermissionService({FirebaseMessaging? messaging})
    : _messaging = messaging;

  static const _guideShownKey = 'notification_settings_guide_opened';
  static const _settingsChannel = MethodChannel(
    'community_emergency_sos/notification_settings',
  );

  FirebaseMessaging? _messaging;

  Future<bool> shouldGuide() async {
    if (Firebase.apps.isEmpty) await Firebase.initializeApp();
    final settings = await (_messaging ??= FirebaseMessaging.instance)
        .getNotificationSettings();
    final preferences = await SharedPreferences.getInstance();
    return preferences.getBool(_guideShownKey) != true ||
        settings.authorizationStatus == AuthorizationStatus.denied ||
        settings.authorizationStatus == AuthorizationStatus.notDetermined;
  }

  Future<bool> requestAndOpenSettings() async {
    if (Firebase.apps.isEmpty) await Firebase.initializeApp();
    final permission = await (_messaging ??= FirebaseMessaging.instance)
        .requestPermission(alert: true, badge: true, sound: true);
    final allowed =
        permission.authorizationStatus == AuthorizationStatus.authorized ||
        permission.authorizationStatus == AuthorizationStatus.provisional;
    final opened =
        !Platform.isAndroid ||
        await _settingsChannel.invokeMethod<bool>(
              allowed ? 'openChannelSettings' : 'openAppSettings',
            ) ==
            true;
    if (opened) {
      final preferences = await SharedPreferences.getInstance();
      await preferences.setBool(_guideShownKey, true);
    }
    return opened;
  }
}
