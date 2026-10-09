import 'package:shared_preferences/shared_preferences.dart';

import '../constants/storage_constants.dart';
import '../data/local/dao/app_user_cache_dao.dart';
import '../data/local/database.dart';
import '../models/user_model.dart';

class StorageService {
  StorageService([AppUserCacheDao? userDao])
    : _userDao = userDao ?? AppUserCacheDao(LocalDatabase.shared);

  final AppUserCacheDao _userDao;

  Future<void> updateCurrentUserSosMessage(String message) async {
    final currentUser = await readCurrentUser();
    await updateCurrentUserSosSettings(
      message: message,
      autoRecordEvidence: currentUser?.autoRecordEvidence ?? false,
      notifyContacts: currentUser?.notifyContacts ?? false,
      notifySafetyCircle: currentUser?.notifySafetyCircle ?? false,
      useContactSettings: currentUser?.useContactSettings ?? true,
    );
  }

  Future<void> updateCurrentUserSosSettings({
    required String message,
    required bool autoRecordEvidence,
    required bool notifyContacts,
    required bool notifySafetyCircle,
    required bool useContactSettings,
  }) async {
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
        autoRecordEvidence: autoRecordEvidence,
        notifyContacts: notifyContacts,
        notifySafetyCircle: notifySafetyCircle,
        useContactSettings: useContactSettings,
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
    return _userDao.getById(id);
  }

  Future<void> writeCurrentUser(UserModel user) async {
    final preferences = await SharedPreferences.getInstance();
    await _userDao.upsert(user);
    await preferences.setString(StorageConstants.currentUserIdKey, user.id);
  }

  Future<void> clearCurrentUser() async {
    final preferences = await SharedPreferences.getInstance();
    await preferences.remove(StorageConstants.currentUserIdKey);
  }
}
