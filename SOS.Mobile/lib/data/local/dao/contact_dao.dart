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
    return rows
        .map(
          (row) => ContactModel(
            contactId: row[ContactCacheTable.contactId]! as String,
            contactName: row[ContactCacheTable.contactName]! as String,
            phoneNumber: row[ContactCacheTable.phoneNumber] as String?,
            email: row[ContactCacheTable.email] as String?,
            notifyOnSos: row[ContactCacheTable.notifyOnSos] == 1,
            priorityOrder: row[ContactCacheTable.priorityOrder]! as int,
            updatedAt: DateTime.fromMillisecondsSinceEpoch(
              row[ContactCacheTable.updatedAt]! as int,
              isUtc: true,
            ),
          ),
        )
        .toList();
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
          ContactCacheTable.priorityOrder: contact.priorityOrder,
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
