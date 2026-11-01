import 'package:sqflite/sqflite.dart';

import '../../../models/contact_model.dart';
import '../../../models/contact_settings.dart';
import '../../../models/app_failure.dart';
import '../../../models/user_model.dart';
import '../database.dart';
import '../tables/local_tables.dart';
import 'app_user_cache_dao.dart';

class ContactDao {
  const ContactDao(this.database);

  final LocalDatabase database;

  Future<List<ContactModel>> getByOwner(String ownerUserId) async {
    final db = await database.instance;
    return _readContacts(db, ownerUserId);
  }

  Future<List<ContactModel>> _readContacts(
    DatabaseExecutor db,
    String ownerUserId,
  ) async {
    final rows = await db.query(
      ContactCacheTable.name,
      where: '${ContactCacheTable.ownerUserId} = ?',
      whereArgs: [ownerUserId],
      orderBy:
          '${ContactCacheTable.priorityOrder}, ${ContactCacheTable.contactName}',
    );
    final contacts = rows.map((row) {
      return ContactModel(
        contactId: row[ContactCacheTable.contactId]! as String,
        contactName: row[ContactCacheTable.contactName]! as String,
        phoneNumber: row[ContactCacheTable.phoneNumber] as String?,
        email: row[ContactCacheTable.email] as String?,
        notifyOnSos: row[ContactCacheTable.notifyOnSos] == 1,
        shareLocation: row[ContactCacheTable.shareLocation] == 1,
        smsEnabled: row[ContactCacheTable.smsEnabled] == 1,
        callEnabled: row[ContactCacheTable.callEnabled] == 1,
        priorityOrder: row[ContactCacheTable.priorityOrder]! as int,
        updatedAt: DateTime.fromMillisecondsSinceEpoch(
          row[ContactCacheTable.updatedAt]! as int,
          isUtc: true,
        ),
      );
    }).toList();
    contacts.sort((a, b) {
      final first = a.priorityOrder > 0 ? a.priorityOrder : 1 << 29;
      final second = b.priorityOrder > 0 ? b.priorityOrder : 1 << 29;
      final order = first.compareTo(second);
      return order != 0 ? order : a.contactName.compareTo(b.contactName);
    });
    return contacts;
  }

  Future<bool> hasSnapshot(String ownerUserId) async {
    final db = await database.instance;
    final rows = await db.query(
      ContactCacheStateTable.name,
      columns: [ContactCacheStateTable.ownerUserId],
      where: '${ContactCacheStateTable.ownerUserId} = ?',
      whereArgs: [ownerUserId],
      limit: 1,
    );
    return rows.isNotEmpty;
  }

  Future<void> replaceForOwner(UserModel user, List<ContactModel> contacts) =>
      replaceSettings(
        user,
        ContactSettings(contacts, user.contentTemplate, null),
      );

  Future<void> replaceSettings(UserModel user, ContactSettings settings) async {
    await AppUserCacheDao(database).upsert(user);
    final db = await database.instance;
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      await transaction.delete(
        ContactCacheTable.name,
        where: '${ContactCacheTable.ownerUserId} = ?',
        whereArgs: [user.id],
      );
      for (final contact in settings.contacts) {
        await transaction.insert(ContactCacheTable.name, {
          ContactCacheTable.contactId: contact.contactId,
          ContactCacheTable.ownerUserId: user.id,
          ContactCacheTable.linkedUserId: null,
          ContactCacheTable.contactName: contact.contactName,
          ContactCacheTable.phoneNumber: contact.phoneNumber,
          ContactCacheTable.email: contact.email,
          ContactCacheTable.notifyOnSos: contact.notifyOnSos ? 1 : 0,
          ContactCacheTable.shareLocation: contact.shareLocation ? 1 : 0,
          ContactCacheTable.smsEnabled: contact.smsEnabled ? 1 : 0,
          ContactCacheTable.callEnabled: contact.callEnabled ? 1 : 0,
          ContactCacheTable.priorityOrder: contact.priorityOrder,
          ContactCacheTable.updatedAt: contact.updatedAt.millisecondsSinceEpoch,
          ContactCacheTable.cacheFetchedAt: now,
        });
      }
      await transaction.insert(ContactCacheStateTable.name, {
        ContactCacheStateTable.ownerUserId: user.id,
        ContactCacheStateTable.fetchedAt: now,
        ContactCacheStateTable.smsContent: settings.smsContent,
        ContactCacheStateTable.settingsUpdatedAt:
            settings.settingsUpdatedAt?.millisecondsSinceEpoch,
        ContactCacheStateTable.pendingSync: settings.pendingSync ? 1 : 0,
      }, conflictAlgorithm: ConflictAlgorithm.replace);
      await transaction.update(
        AppUserCacheTable.name,
        {AppUserCacheTable.contentTemplate: settings.smsContent},
        where: 'user_id = ?',
        whereArgs: [user.id],
      );
    });
  }

  Future<ContactSettings> getSettings(UserModel user) async {
    final db = await database.instance;
    return db.transaction((txn) => _readSettings(txn, user));
  }

  Future<ContactSettings> _readSettings(
    DatabaseExecutor db,
    UserModel user,
  ) async {
    final states = await db.query(
      ContactCacheStateTable.name,
      where: 'owner_user_id = ?',
      whereArgs: [user.id],
    );
    final users = await db.query(
      AppUserCacheTable.name,
      where: 'user_id = ?',
      whereArgs: [user.id],
    );
    final state = states.isEmpty ? <String, Object?>{} : states.single;
    final updated = state[ContactCacheStateTable.settingsUpdatedAt] as int?;
    return ContactSettings(
      await _readContacts(db, user.id),
      state[ContactCacheStateTable.smsContent] as String? ??
          (users.isEmpty
              ? user.contentTemplate
              : users.single[AppUserCacheTable.contentTemplate] as String),
      updated == null
          ? null
          : DateTime.fromMillisecondsSinceEpoch(updated, isUtc: true),
      pendingSync: state[ContactCacheStateTable.pendingSync] == 1,
    );
  }

  /// Reads, merges and writes one owner's settings atomically. The callback
  /// receives current SQLite values, never a fresh model with default flags.
  Future<ContactSettings> changeSettings(
    UserModel user,
    ContactSettings Function(ContactSettings) change, {
    required bool Function() isCurrentSession,
  }) async {
    void checkSession() {
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
    }

    checkSession();
    final users = AppUserCacheDao(database);
    if (await users.getById(user.id) == null) await users.upsert(user);
    final db = await database.instance;
    return db.transaction((txn) async {
      checkSession();
      final current = await _readSettings(txn, user);
      final next = change(current);
      final previousTime =
          current.settingsUpdatedAt?.millisecondsSinceEpoch ?? 0;
      final clockTime = DateTime.now().toUtc().millisecondsSinceEpoch;
      final now = clockTime > previousTime ? clockTime : previousTime + 1;
      final existing = {
        for (final item in current.contacts) item.contactId: item,
      };
      final retained = next.contacts.map((item) => item.contactId).toSet();
      for (final item in current.contacts) {
        if (!retained.contains(item.contactId)) {
          await txn.delete(
            ContactCacheTable.name,
            where: 'owner_user_id = ? AND contact_id = ?',
            whereArgs: [user.id, item.contactId],
          );
        }
      }
      for (final item in next.contacts) {
        final values = _values(item);
        final old = existing[item.contactId];
        if (old == null) {
          await txn.insert(ContactCacheTable.name, {
            ...values,
            ContactCacheTable.contactId: item.contactId,
            ContactCacheTable.ownerUserId: user.id,
            ContactCacheTable.updatedAt: now,
            ContactCacheTable.cacheFetchedAt: now,
          });
        } else {
          final before = _values(old);
          values.removeWhere((key, value) => before[key] == value);
          if (values.isNotEmpty) {
            await txn.update(
              ContactCacheTable.name,
              {...values, ContactCacheTable.updatedAt: now},
              where: 'owner_user_id = ? AND contact_id = ?',
              whereArgs: [user.id, item.contactId],
            );
          }
        }
      }
      // Persist before network synchronization so offline edits are not lost.
      await txn.insert(ContactCacheStateTable.name, {
        ContactCacheStateTable.ownerUserId: user.id,
        ContactCacheStateTable.fetchedAt: now,
        ContactCacheStateTable.smsContent: next.smsContent,
        ContactCacheStateTable.settingsUpdatedAt: now,
        ContactCacheStateTable.pendingSync: 1,
      }, conflictAlgorithm: ConflictAlgorithm.replace);
      await txn.update(
        AppUserCacheTable.name,
        {AppUserCacheTable.contentTemplate: next.smsContent},
        where: 'user_id = ?',
        whereArgs: [user.id],
      );
      final saved = await _readSettings(txn, user);
      checkSession();
      return saved;
    });
  }

  Map<String, Object?> _values(ContactModel item) => {
    ContactCacheTable.contactName: item.contactName,
    ContactCacheTable.phoneNumber: item.phoneNumber,
    ContactCacheTable.email: item.email,
    ContactCacheTable.notifyOnSos: item.notifyOnSos ? 1 : 0,
    ContactCacheTable.smsEnabled: item.smsEnabled ? 1 : 0,
    ContactCacheTable.callEnabled: item.callEnabled ? 1 : 0,
    ContactCacheTable.shareLocation: item.shareLocation ? 1 : 0,
    ContactCacheTable.priorityOrder: item.priorityOrder,
  };
}
