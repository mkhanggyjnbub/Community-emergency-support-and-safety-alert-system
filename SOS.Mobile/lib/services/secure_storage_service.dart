import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../constants/storage_constants.dart';

class SecureStorageService {
  SecureStorageService({FlutterSecureStorage? storage})
    : _storage = storage ?? const FlutterSecureStorage();

  final FlutterSecureStorage _storage;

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
<<<<<<< HEAD
=======

  Future<String?> readRefreshToken() async {
    final token = await _storage.read(key: StorageConstants.refreshTokenKey);
    if (token != null && token.isNotEmpty) return token;
    return null;
  }

  Future<void> writeRefreshToken(String token) =>
      _storage.write(key: StorageConstants.refreshTokenKey, value: token);

  Future<void> deleteRefreshToken() =>
      _storage.delete(key: StorageConstants.refreshTokenKey);
>>>>>>> origin/develop
}
