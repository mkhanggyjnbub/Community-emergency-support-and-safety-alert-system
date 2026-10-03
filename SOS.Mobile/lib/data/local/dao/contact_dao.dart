import 'package:sqflite/sqflite.dart';

import '../../../models/contact_model.dart';
import '../../../models/user_model.dart';
import '../database.dart';
import '../tables/local_tables.dart';
import 'app_user_cache_dao.dart';

class ContactDao {
  const ContactDao(this.database);

  static const _priorityMarker = 1 << 30;
  final LocalDatabase database;

  Future<List<ContactModel>> getByOwner(String ownerUserId) async {
    final db = await database.instance;
    final rows = await db.query(
      ContactCacheTable.name,
      where: '${ContactCacheTable.ownerUserId} = ?',
      whereArgs: [ownerUserId],
      orderBy:
          '${ContactCacheTable.priorityOrder}, ${ContactCacheTable.contactName}',
    );
    final contacts = rows
        .map(
          (row) {
            final stored = row[ContactCacheTable.priorityOrder]! as int;
            final encoded = (stored & _priorityMarker) != 0;
            final call = encoded ? (stored & 2) != 0 : stored > 0;
            return ContactModel(
            contactId: row[ContactCacheTable.contactId]! as String,
            contactName: row[ContactCacheTable.contactName]! as String,
            phoneNumber: row[ContactCacheTable.phoneNumber] as String?,
            email: row[ContactCacheTable.email] as String?,
            notifyOnSos: row[ContactCacheTable.notifyOnSos] == 1,
            smsEnabled: encoded
                ? (stored & 1) != 0
                : row[ContactCacheTable.notifyOnSos] == 1,
            callEnabled: call,
            priorityOrder: call
                ? (encoded ? (stored & ~_priorityMarker) >> 2 : stored)
                : 0,
            updatedAt: DateTime.fromMillisecondsSinceEpoch(
              row[ContactCacheTable.updatedAt]! as int,
              isUtc: true,
            ),
          );
          },
        )
        .toList();
    contacts.sort((a, b) {
      final first = a.callEnabled ? a.priorityOrder : 1 << 29;
      final second = b.callEnabled ? b.priorityOrder : 1 << 29;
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

  Future<void> replaceForOwner(
    UserModel user,
    List<ContactModel> contacts,
  ) async {
    await AppUserCacheDao(database).upsert(user);
    final db = await database.instance;
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    await db.transaction((transaction) async {
      await transaction.delete(
        ContactCacheTable.name,
        where: '${ContactCacheTable.ownerUserId} = ?',
        whereArgs: [user.id],
      );
      for (final contact in contacts) {
        await transaction.insert(ContactCacheTable.name, {
          ContactCacheTable.contactId: contact.contactId,
          ContactCacheTable.ownerUserId: user.id,
          ContactCacheTable.linkedUserId: null,
          ContactCacheTable.contactName: contact.contactName,
          ContactCacheTable.phoneNumber: contact.phoneNumber,
          ContactCacheTable.email: contact.email,
          ContactCacheTable.notifyOnSos: contact.notifyOnSos ? 1 : 0,
          ContactCacheTable.priorityOrder:
              _priorityMarker |
              (contact.priorityOrder << 2) |
              (contact.smsEnabled ? 1 : 0) |
              (contact.callEnabled ? 2 : 0),
          ContactCacheTable.updatedAt: contact.updatedAt.millisecondsSinceEpoch,
          ContactCacheTable.cacheFetchedAt: now,
        });
      }
      await transaction.insert(ContactCacheStateTable.name, {
        ContactCacheStateTable.ownerUserId: user.id,
        ContactCacheStateTable.fetchedAt: now,
      }, conflictAlgorithm: ConflictAlgorithm.replace);
    });
  }
}
