import 'package:shared_preferences/shared_preferences.dart';

import '../constants/storage_constants.dart';
import '../data/local/dao/app_user_cache_dao.dart';
import '../data/local/database.dart';
import '../models/user_model.dart';

class StorageService {
  StorageService([AppUserCacheDao? userDao])
    : _userDao = userDao ?? AppUserCacheDao(LocalDatabase.shared);

  final AppUserCacheDao _userDao;

  Future<String?> readString(String key) async {
    final preferences = await SharedPreferences.getInstance();
    return preferences.getString(key);
  }

  Future<void> writeString(String key, String value) async {
    final preferences = await SharedPreferences.getInstance();
    await preferences.setString(key, value);
  }

  Future<void> updateCurrentUserSosMessage(String message) async {
    final normalizedMessage = message.trim();
    if (normalizedMessage.isEmpty) {
      throw ArgumentError.value(
        message,
        'message',
        'Nội dung không được trống',
      );
    }

    final currentUser = await readCurrentUser();
    if (currentUser == null) {
      throw StateError('Không tìm thấy hồ sơ local.');
    }
    await writeCurrentUser(
      currentUser.copyWith(
        contentTemplate: normalizedMessage,
        sosSettingsUpdatedAt: DateTime.now().toUtc(),
      ),
    );
  }

  Future<UserModel?> readCurrentUser() async {
    final preferences = await SharedPreferences.getInstance();
    final id = preferences.getString(StorageConstants.currentUserIdKey);
    if (id == null || id.isEmpty) {
      return null;
    }

    final cachedUser = await _userDao.getById(id);
    if (cachedUser != null) return cachedUser;

    final fullName = preferences.getString(
      StorageConstants.currentUserFullNameKey,
    );
    if (fullName == null || fullName.trim().isEmpty) return null;

    final legacyMessage = preferences.getString(StorageConstants.sosMessageKey);
    final storedMessage = preferences.getString(
      StorageConstants.currentUserSosContentTemplateKey,
    );
    final user = UserModel(
      id: id,
      fullName: fullName,
      email:
          preferences.getString(StorageConstants.currentUserEmailKey) ??
          'offline-${id.substring(0, 8)}@local.invalid',
      phoneNumber: preferences.getString(StorageConstants.currentUserPhoneKey),
      contentTemplate: _normalizeMessage(storedMessage ?? legacyMessage),
      countdownSeconds:
          preferences.getInt(
            StorageConstants.currentUserSosCountdownSecondsKey,
          ) ??
          5,
      autoRecordEvidence:
          preferences.getBool(
            StorageConstants.currentUserSosAutoRecordEvidenceKey,
          ) ??
          false,
      notifyContacts:
          preferences.getBool(
            StorageConstants.currentUserSosNotifyContactsKey,
          ) ??
          true,
      shareLiveLocation:
          preferences.getBool(
            StorageConstants.currentUserSosShareLiveLocationKey,
          ) ??
          true,
      sosSettingsUpdatedAt: DateTime.tryParse(
        preferences.getString(
              StorageConstants.currentUserSosSettingsUpdatedAtKey,
            ) ??
            '',
      ),
    );
    await _userDao.upsert(user);
    await _clearLegacyProfilePreferences(preferences);
    return user;
  }

  Future<void> writeCurrentUser(UserModel user) async {
    final preferences = await SharedPreferences.getInstance();
    await _userDao.upsert(user);
    await preferences.setString(StorageConstants.currentUserIdKey, user.id);
    await _clearLegacyProfilePreferences(preferences);
  }

  Future<void> _clearLegacyProfilePreferences(
    SharedPreferences preferences,
  ) async {
    for (final key in _legacyProfileKeys) {
      await preferences.remove(key);
    }
  }

  static const _legacyProfileKeys = <String>[
    StorageConstants.currentUserFullNameKey,
    StorageConstants.currentUserEmailKey,
    StorageConstants.currentUserPhoneKey,
    StorageConstants.currentUserSosContentTemplateKey,
    StorageConstants.currentUserSosCountdownSecondsKey,
    StorageConstants.currentUserSosAutoRecordEvidenceKey,
    StorageConstants.currentUserSosNotifyContactsKey,
    StorageConstants.currentUserSosShareLiveLocationKey,
    StorageConstants.currentUserSosSettingsUpdatedAtKey,
    StorageConstants.sosMessageKey,
  ];

  String _normalizeMessage(String? message) {
    final normalized = message?.trim();
    return normalized == null || normalized.isEmpty
        ? StorageConstants.defaultSosMessage
        : normalized;
  }
}
