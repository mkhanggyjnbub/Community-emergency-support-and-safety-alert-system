import 'package:community_emergency_sos/data/local/dao/app_user_cache_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/local/database_schema.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as path;
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  const userId = '018f47a0-7b7c-7000-8000-000000000001';
  const shortcutId = '018f47a0-7b7c-7000-8000-000000000002';
  const sosId = '018f47a0-7b7c-7000-8000-000000000003';
  const requestId = '018f47a0-7b7c-7000-8000-000000000004';
  const syncId = '018f47a0-7b7c-7000-8000-000000000005';

  for (final oldVersion in [11, 12]) {
    for (final missingColumns in [true, false]) {
      test(
        'opens v$oldVersion with missing toggles=$missingColumns and preserves pending SOS',
        () async {
          final name = 'upgrade_${oldVersion}_$missingColumns.db';
          final legacy = await databaseFactoryFfi.openDatabase(
            path.join(await databaseFactoryFfi.getDatabasesPath(), name),
            options: OpenDatabaseOptions(
              version: oldVersion,
              onConfigure: (db) => db.execute('PRAGMA foreign_keys = ON'),
              onCreate: (db, _) async {
                await LocalDatabaseSchema.create(db);
                if (missingColumns) {
                  await db.execute(
                    'ALTER TABLE app_user_cache DROP COLUMN use_contact_settings',
                  );
                  await db.execute(
                    'ALTER TABLE sos_shortcut_cache DROP COLUMN use_contact_settings',
                  );
                }
              },
            ),
          );
          addTearDown(() async {
            if (legacy.isOpen) await legacy.close();
          });
          await legacy.insert('app_user_cache', {
            'user_id': userId,
            'full_name': 'Test User',
            'email': 'user@example.test',
            'user_type': 'Customer',
            'content_template': 'Existing SOS',
            'notify_contacts': 1,
            'sos_settings_updated_at': 123,
            'updated_at': 123,
            if (!missingColumns) 'use_contact_settings': 0,
          });
          await legacy.insert('sos_shortcut_cache', {
            'shortcut_id': shortcutId,
            'owner_user_id': userId,
            'shortcut_name': 'Medical',
            'shortcut_type': 'medical',
            'slot_index': 0,
            'auto_record_evidence': 0,
            'notify_contacts': 1,
            'updated_at': 123,
            if (!missingColumns) 'use_contact_settings': 0,
          });
          await legacy.insert('local_sos_request', {
            'local_sos_id': sosId,
            'owner_user_id': userId,
            'sos_message': 'Pending SOS',
            'settings_snapshot_json': '{}',
            'danger_level': 'HIGH',
            'latitude': 10,
            'longitude': 106,
            'location_captured_at': 123,
          });
          await legacy.insert('sync_queue', {
            'sync_id': syncId,
            'entity_type': 'SOS_REQUEST',
            'entity_id': sosId,
            'operation': 'CREATE',
            'payload_json': '{"clientRequestId":"$requestId"}',
            'status': 'RETRY_WAIT',
            'attempt_count': 2,
          });
          final sosBefore = await legacy.query('local_sos_request');
          final pendingBefore = await legacy.query('sync_queue');
          await legacy.close();

          final local = LocalDatabase(databaseName: name);
          addTearDown(local.close);
          final db = await local.instance;
          expect(await db.getVersion(), LocalDatabaseSchema.version);
          final user = (await db.query('app_user_cache')).single;
          final shortcut = (await db.query('sos_shortcut_cache')).single;
          expect(user['use_contact_settings'], missingColumns ? 1 : 0);
          expect(shortcut['use_contact_settings'], missingColumns ? null : 0);
          expect(user['content_template'], 'Existing SOS');
          expect(user['sos_settings_updated_at'], 123);
          expect(user['notify_contacts'], oldVersion == 12 ? 1 : 0);
          expect(shortcut['notify_contacts'], oldVersion == 12 ? 1 : 0);
          expect(await db.query('local_sos_request'), sosBefore);
          expect(await db.query('sync_queue'), pendingBefore);
          expect(await db.rawQuery('PRAGMA foreign_key_check'), isEmpty);

          // Exercise the same cache UPDATE used after a successful login.
          final dao = AppUserCacheDao(local);
          await dao.upsert(
            const UserModel(
              id: userId,
              fullName: 'Updated User',
              email: 'user@example.test',
              useContactSettings: false,
            ),
          );
          expect((await dao.getById(userId))!.useContactSettings, isFalse);
          await local.close();
          expect((await dao.getById(userId))!.fullName, 'Updated User');
          expect(
            await (await local.instance).query('sync_queue'),
            pendingBefore,
          );
        },
      );
    }
  }
}
