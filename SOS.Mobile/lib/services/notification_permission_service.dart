import 'dart:io';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';

class NotificationPermissionService {
  NotificationPermissionService({
    FirebaseMessaging? messaging,
    MethodChannel? settingsChannel,
    bool? isAndroid,
  }) : _messaging = messaging,
       _channel = settingsChannel ?? _settingsChannel,
       _isAndroid = isAndroid ?? Platform.isAndroid;

  static const _guideShownKey = 'notification_settings_guide_opened';
  static const _settingsChannel = MethodChannel(
    'community_emergency_sos/notification_settings',
  );

  FirebaseMessaging? _messaging;
  final MethodChannel _channel;
  final bool _isAndroid;

  Future<bool> shouldGuide() async {
    final preferences = await SharedPreferences.getInstance();
    if (_isAndroid) {
      final appEnabled =
          await _channel.invokeMethod<bool>('areAppNotificationsEnabled') ==
          true;
      final channelEnabled =
          await _channel.invokeMethod<bool>('isEmergencyChannelEnabled') ==
          true;
      return preferences.getBool(_guideShownKey) != true ||
          !appEnabled ||
          !channelEnabled;
    }
    if (Firebase.apps.isEmpty) await Firebase.initializeApp();
    final settings = await (_messaging ??= FirebaseMessaging.instance)
        .getNotificationSettings();
    return preferences.getBool(_guideShownKey) != true ||
        settings.authorizationStatus == AuthorizationStatus.denied ||
        settings.authorizationStatus == AuthorizationStatus.notDetermined;
  }

  Future<bool> requestAndOpenSettings() async {
    if (_isAndroid) {
      final appEnabled =
          await _channel.invokeMethod<bool>('areAppNotificationsEnabled') ==
          true;
      final opened =
          await _channel.invokeMethod<bool>(
            appEnabled ? 'openChannelSettings' : 'openAppSettings',
          ) ==
          true;
      if (opened) {
        final preferences = await SharedPreferences.getInstance();
        await preferences.setBool(_guideShownKey, true);
      }
      return opened;
    }
    if (Firebase.apps.isEmpty) await Firebase.initializeApp();
    await (_messaging ??= FirebaseMessaging.instance).requestPermission(
      alert: true,
      badge: true,
      sound: true,
    );
    final preferences = await SharedPreferences.getInstance();
    await preferences.setBool(_guideShownKey, true);
    return true;
  }
}
