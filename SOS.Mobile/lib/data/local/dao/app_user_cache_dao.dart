import '../../../models/user_model.dart';
import '../database.dart';
import '../tables/local_tables.dart';

class AppUserCacheDao {
  const AppUserCacheDao(this.database);

  final LocalDatabase database;

  Future<UserModel?> getById(String userId) async {
    final db = await database.instance;
    final rows = await db.query(
      AppUserCacheTable.name,
      where: '${AppUserCacheTable.userId} = ?',
      whereArgs: [userId],
      limit: 1,
    );
    return rows.isEmpty ? null : _fromMap(rows.first);
  }

  Future<void> upsert(UserModel user) async {
    final db = await database.instance;
    final values = _toMap(user);
    await db.transaction((transaction) async {
      final updated = await transaction.update(
        AppUserCacheTable.name,
        values,
        where: '${AppUserCacheTable.userId} = ?',
        whereArgs: [user.id],
      );
      if (updated == 0) {
        await transaction.insert(AppUserCacheTable.name, values);
      }
    });
  }

  Map<String, Object?> _toMap(UserModel user) {
    final now = DateTime.now().toUtc();
    return {
      'support_points': user.supportPoints,
      AppUserCacheTable.isEkycVerified: user.isEkycVerified == null
          ? null
          : (user.isEkycVerified! ? 1 : 0),
      'gender': user.gender,
      'date_of_birth': user.dateOfBirth,
      'address': user.address,
      AppUserCacheTable.userId: user.id,
      AppUserCacheTable.fullName: user.fullName,
      AppUserCacheTable.email: user.email,
      AppUserCacheTable.phoneNumber: user.phoneNumber,
      AppUserCacheTable.avatarUrl: user.avatarUrl,
      AppUserCacheTable.userType: user.userType,
      AppUserCacheTable.credibilityScore: user.credibilityScore,
      AppUserCacheTable.connectionCode: user.connectionCode,
      AppUserCacheTable.createdAt: user.createdAt?.millisecondsSinceEpoch,
      AppUserCacheTable.supporterStatus: user.supporterStatus,
      AppUserCacheTable.isAvailableForSupport: user.isAvailableForSupport
          ? 1
          : 0,
      AppUserCacheTable.contentTemplate: user.contentTemplate.trim(),
      AppUserCacheTable.countdownSeconds: user.countdownSeconds,
      AppUserCacheTable.autoRecordEvidence: user.autoRecordEvidence ? 1 : 0,
      AppUserCacheTable.notifyContacts: user.notifyContacts ? 1 : 0,
      AppUserCacheTable.notifySafetyCircle: user.notifySafetyCircle ? 1 : 0,
      AppUserCacheTable.useContactSettings: user.useContactSettings ? 1 : 0,
      AppUserCacheTable.sosSettingsUpdatedAt:
          (user.sosSettingsUpdatedAt ?? now).millisecondsSinceEpoch,
      AppUserCacheTable.updatedAt:
          (user.updatedAt ?? now).millisecondsSinceEpoch,
      AppUserCacheTable.cacheFetchedAt:
          (user.cacheFetchedAt ?? now).millisecondsSinceEpoch,
    };
  }

  UserModel _fromMap(Map<String, Object?> map) {
    return UserModel(
      supportPoints: map['support_points'] as int?,
      isEkycVerified: map[AppUserCacheTable.isEkycVerified] == null
          ? null
          : map[AppUserCacheTable.isEkycVerified] == 1,
      gender: map['gender'] as String?,
      dateOfBirth: map['date_of_birth'] as String?,
      address: map['address'] as String?,
      id: map[AppUserCacheTable.userId]! as String,
      fullName: map[AppUserCacheTable.fullName]! as String,
      email: map[AppUserCacheTable.email]! as String,
      phoneNumber: map[AppUserCacheTable.phoneNumber] as String?,
      avatarUrl: map[AppUserCacheTable.avatarUrl] as String?,
      userType: map[AppUserCacheTable.userType]! as String,
      credibilityScore: map[AppUserCacheTable.credibilityScore]! as int,
      connectionCode: map[AppUserCacheTable.connectionCode] as String?,
      createdAt: _dateFromEpoch(map[AppUserCacheTable.createdAt]),
      supporterStatus: map[AppUserCacheTable.supporterStatus] as String?,
      isAvailableForSupport: map[AppUserCacheTable.isAvailableForSupport] == 1,
      contentTemplate: map[AppUserCacheTable.contentTemplate]! as String,
      countdownSeconds: map[AppUserCacheTable.countdownSeconds]! as int,
      autoRecordEvidence: map[AppUserCacheTable.autoRecordEvidence] == 1,
      notifyContacts: map[AppUserCacheTable.notifyContacts] == 1,
      notifySafetyCircle: map[AppUserCacheTable.notifySafetyCircle] == 1,
      useContactSettings: map[AppUserCacheTable.useContactSettings] == 1,
      sosSettingsUpdatedAt: _dateFromEpoch(
        map[AppUserCacheTable.sosSettingsUpdatedAt],
      ),
      updatedAt: _dateFromEpoch(map[AppUserCacheTable.updatedAt]),
      cacheFetchedAt: _dateFromEpoch(map[AppUserCacheTable.cacheFetchedAt]),
    );
  }

  DateTime? _dateFromEpoch(Object? value) {
    return value is int
        ? DateTime.fromMillisecondsSinceEpoch(value, isUtc: true)
        : null;
  }
}
