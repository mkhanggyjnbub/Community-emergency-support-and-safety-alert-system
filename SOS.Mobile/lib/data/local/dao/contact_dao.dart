import 'package:sqflite/sqflite.dart';

import '../../../models/contact_model.dart';
import '../../../models/user_model.dart';
import '../database.dart';
import '../tables/local_tables.dart';
import 'app_user_cache_dao.dart';

class ContactDao {
  const ContactDao(this.database);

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
    final contacts = rows.map((row) {
      return ContactModel(
        contactId: row[ContactCacheTable.contactId]! as String,
        contactName: row[ContactCacheTable.contactName]! as String,
        phoneNumber: row[ContactCacheTable.phoneNumber] as String?,
        email: row[ContactCacheTable.email] as String?,
        notifyOnSos: row[ContactCacheTable.notifyOnSos] == 1,
<<<<<<< HEAD
        smsEnabled: encoded
            ? (stored & 1) != 0
            : row[ContactCacheTable.notifyOnSos] == 1,
        callEnabled: call,
        priorityOrder: encoded ? (stored & ~_priorityMarker) >> 2 : stored,
=======
        smsEnabled: row[ContactCacheTable.smsEnabled] == 1,
        callEnabled: row[ContactCacheTable.callEnabled] == 1,
        priorityOrder: row[ContactCacheTable.priorityOrder]! as int,
>>>>>>> 35a296b833037c44b58dfc176ac520845ac13b7c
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
          ContactCacheTable.smsEnabled: contact.smsEnabled ? 1 : 0,
          ContactCacheTable.callEnabled: contact.callEnabled ? 1 : 0,
          ContactCacheTable.priorityOrder: contact.callEnabled
              ? contact.priorityOrder
              : 0,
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
