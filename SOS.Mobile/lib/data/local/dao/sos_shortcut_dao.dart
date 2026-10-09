import '../../../models/sos_shortcut_model.dart';
import '../../../models/user_model.dart';
import '../../../utils/uuid_v7.dart';
import '../database.dart';
import '../tables/local_tables.dart';
import 'app_user_cache_dao.dart';

class SosShortcutDao {
  const SosShortcutDao(this.database);

  final LocalDatabase database;

  Future<List<SosShortcutItem?>?> getByOwner(String ownerUserId) async {
    final db = await database.instance;
    final rows = await db.query(
      SosShortcutCacheTable.name,
      where: '${SosShortcutCacheTable.ownerUserId} = ?',
      whereArgs: [ownerUserId],
      orderBy: SosShortcutCacheTable.slotIndex,
    );
    if (rows.isEmpty) return null;

    final shortcuts = List<SosShortcutItem?>.filled(4, null);
    for (final row in rows) {
      final slot = row[SosShortcutCacheTable.slotIndex] as int;
      if (slot < 0 || slot >= shortcuts.length) continue;
      if (row[SosShortcutCacheTable.isEnabled] != 1) continue;
      final typeName = row[SosShortcutCacheTable.shortcutType] as String;
      final type = SosShortcutType.values.firstWhere(
        (value) => value.name == typeName,
        orElse: () => SosShortcutType.other,
      );
      shortcuts[slot] = SosShortcutItem(
        name: row[SosShortcutCacheTable.shortcutName]! as String,
        type: type,
        notifyContacts: row[SosShortcutCacheTable.notifyContacts] == 1,
        notifySafetyCircle: row[SosShortcutCacheTable.notifySafetyCircle] == 1,
        useContactSettings: row[SosShortcutCacheTable.useContactSettings] != 0,
        autoRecordEvidence: row[SosShortcutCacheTable.autoRecordEvidence] == 1,
      );
    }
    return shortcuts;
  }

  Future<void> replaceForOwner(
    UserModel owner,
    List<SosShortcutItem?> shortcuts,
  ) async {
    await AppUserCacheDao(database).upsert(owner);
    final db = await database.instance;
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      await transaction.delete(
        SosShortcutCacheTable.name,
        where: '${SosShortcutCacheTable.ownerUserId} = ?',
        whereArgs: [owner.id],
      );
      for (var slot = 0; slot < 4; slot++) {
        final shortcut = slot < shortcuts.length ? shortcuts[slot] : null;
        await transaction.insert(SosShortcutCacheTable.name, {
          SosShortcutCacheTable.shortcutId: UuidV7.generate(),
          SosShortcutCacheTable.ownerUserId: owner.id,
          SosShortcutCacheTable.shortcutName:
              shortcut?.name.trim() ?? 'Vị trí ${slot + 1}',
          SosShortcutCacheTable.shortcutType:
              shortcut?.type.name ?? SosShortcutType.other.name,
          SosShortcutCacheTable.slotIndex: slot,
          SosShortcutCacheTable.sosMessageTemplate: null,
          SosShortcutCacheTable.countdownSeconds: null,
          SosShortcutCacheTable.autoRecordEvidence:
              shortcut?.autoRecordEvidence == true ? 1 : 0,
          SosShortcutCacheTable.notifyContacts: shortcut?.notifyContacts == true
              ? 1
              : 0,
          SosShortcutCacheTable.notifySafetyCircle:
              shortcut?.notifySafetyCircle == true ? 1 : 0,
          SosShortcutCacheTable.useContactSettings:
              shortcut?.useContactSettings != false ? 1 : 0,
          SosShortcutCacheTable.isEnabled: shortcut == null ? 0 : 1,
          SosShortcutCacheTable.updatedAt: now,
          SosShortcutCacheTable.cacheFetchedAt: now,
        });
      }
    });
  }
}
