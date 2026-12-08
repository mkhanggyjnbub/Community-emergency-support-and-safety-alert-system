import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../constants/storage_constants.dart';
import 'android_login_identifier.dart';

class SecureStorageService {
  SecureStorageService({FlutterSecureStorage? storage})
    : _storage = storage ?? const FlutterSecureStorage();

  final FlutterSecureStorage _storage;

  Future<Map<String, Object?>> loginDeviceInfo() async {
    final platform = kIsWeb
        ? 'web'
        : switch (defaultTargetPlatform) {
            TargetPlatform.iOS => 'ios',
            TargetPlatform.android => 'android',
            _ => 'web',
          };
    final androidIdentifier = await readAndroidLoginIdentifier('user');
    return {
      'deviceIdentifier': androidIdentifier ?? await _installationIdentifier(),
      'deviceName': 'SOS $platform',
      'platform': platform,
    };
  }

  Future<String> _installationIdentifier() async {
    const key = 'login_device_identifier';
    var identifier = await _storage.read(key: key);
    if (identifier == null || identifier.isEmpty) {
      final random = Random.secure();
      identifier = List.generate(
        32,
        (_) => random.nextInt(256).toRadixString(16).padLeft(2, '0'),
      ).join();
      await _storage.write(key: key, value: identifier);
    }
    return identifier;
  }

  Future<String?> readAccessToken() async {
    final token = await _storage.read(key: StorageConstants.accessTokenKey);
    if (token != null && token.isNotEmpty) return token;

    // One-time migration from the legacy, unencrypted preference.
    final preferences = await SharedPreferences.getInstance();
    final legacyToken = preferences.getString(StorageConstants.accessTokenKey);
    if (legacyToken == null || legacyToken.isEmpty) return null;
    await _storage.write(
      key: StorageConstants.accessTokenKey,
      value: legacyToken,
    );
    await preferences.remove(StorageConstants.accessTokenKey);
    return legacyToken;
  }

  Future<void> writeAccessToken(String token) =>
      _storage.write(key: StorageConstants.accessTokenKey, value: token);

  Future<void> deleteAccessToken() =>
      _storage.delete(key: StorageConstants.accessTokenKey);

  Future<String?> readRefreshToken() async {
    final token = await _storage.read(key: StorageConstants.refreshTokenKey);
    if (token != null && token.isNotEmpty) return token;
    return null;
  }

  Future<void> writeRefreshToken(String token) =>
      _storage.write(key: StorageConstants.refreshTokenKey, value: token);

  Future<void> deleteRefreshToken() =>
      _storage.delete(key: StorageConstants.refreshTokenKey);
}
