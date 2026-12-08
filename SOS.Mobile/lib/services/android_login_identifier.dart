import 'dart:convert';

import 'package:crypto/crypto.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

const _authDeviceChannel = MethodChannel('community_sos/auth_device');
final _androidIdFormat = RegExp(r'^[0-9a-f]{1,16}$');

Future<String?> readAndroidLoginIdentifier(String appScope) async {
  if (kIsWeb || defaultTargetPlatform != TargetPlatform.android) return null;

  try {
    final rawId = await _authDeviceChannel.invokeMethod<String>('getAndroidId');
    final id = rawId?.trim().toLowerCase();
    if (id == null || !_androidIdFormat.hasMatch(id)) return null;
    final normalizedId = id.padLeft(16, '0');
    if (normalizedId == '0000000000000000') return null;

    final digest = sha256.convert(
      utf8.encode('community-sos:$appScope:android-id:v1:$normalizedId'),
    );
    return 'android-id:v1:$digest';
  } on MissingPluginException {
    return null;
  } on PlatformException {
    return null;
  }
}
