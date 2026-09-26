import 'package:community_emergency_sos/data/local/database_schema.dart';
import 'package:community_emergency_sos/data/local/tables/local_tables.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  late Database database;

  setUpAll(sqfliteFfiInit);
  setUp(() async {
    database = await databaseFactoryFfi.openDatabase(
      inMemoryDatabasePath,
      options: OpenDatabaseOptions(
        version: LocalDatabaseSchema.version,
        onConfigure: (db) => db.execute('PRAGMA foreign_keys = ON'),
        onCreate: (db, _) => LocalDatabaseSchema.create(db),
      ),
    );
  });
  tearDown(() => database.close());

  test('creates exactly the 13 active tables from specification 1.2', () async {
    final rows = await database.rawQuery(
      '''SELECT name FROM sqlite_master WHERE type = 'table' ''',
    );
    final names = rows.map((row) => row['name']).whereType<String>().toSet();

    expect(LocalTableNames.all, hasLength(13));
    expect(names, containsAll(LocalTableNames.all));
    expect(names, isNot(contains(LocalDatabaseSchema.legacySosSettingTable)));
  });

  test(
    'stores SOS setting columns in app_user_cache with document defaults',
    () async {
      const userId = '018f47a0-7b7c-7000-8000-000000000001';
      await database.insert(AppUserCacheTable.name, {
        AppUserCacheTable.userId: userId,
        AppUserCacheTable.fullName: 'Test User',
        AppUserCacheTable.email: 'test@example.com',
        AppUserCacheTable.userType: 'Customer',
        AppUserCacheTable.sosSettingsUpdatedAt: 1,
        AppUserCacheTable.updatedAt: 1,
      });

      final row = (await database.query(AppUserCacheTable.name)).single;
      expect(row[AppUserCacheTable.contentTemplate], '');
      expect(row[AppUserCacheTable.countdownSeconds], 5);
      expect(row[AppUserCacheTable.autoRecordEvidence], 0);
      expect(row[AppUserCacheTable.notifyContacts], 1);
      expect(row[AppUserCacheTable.shareLiveLocation], 1);
    },
  );

  test('enforces cache foreign keys', () async {
    expect(
      () => database.insert(ContactCacheTable.name, {
        ContactCacheTable.contactId: '018f47a0-7b7c-7000-8000-000000000001',
        ContactCacheTable.ownerUserId: '018f47a0-7b7c-7000-8000-000000000002',
        ContactCacheTable.contactName: 'Emergency Contact',
        ContactCacheTable.updatedAt: 1,
      }),
      throwsA(isA<DatabaseException>()),
    );
  });

  test('migrates version 3 user data and keeps a recovery backup', () async {
    const userId = '018f47a0-7b7c-7000-8000-000000000001';
    await database.close();
    database = await databaseFactoryFfi.openDatabase(inMemoryDatabasePath);
    await database.execute('''
      CREATE TABLE app_user_cache (
        user_id TEXT PRIMARY KEY,
        full_name TEXT NOT NULL,
        email TEXT,
        phone_number TEXT,
        avatar_url TEXT,
        user_type TEXT,
        credibility_score INTEGER,
        supporter_status TEXT,
        content_template TEXT,
        countdown_seconds INTEGER,
        auto_record_evidence INTEGER,
        notify_contacts INTEGER,
        share_live_location INTEGER,
        sos_settings_updated_at INTEGER,
        server_updated_at INTEGER,
        cache_fetched_at INTEGER
      )
    ''');
    await database.insert('app_user_cache', {
      'user_id': userId,
      'full_name': 'Test User',
      'email': 'test@example.com',
      'user_type': 'Customer',
      'credibility_score': 0,
      'content_template': 'Cần hỗ trợ y tế',
      'countdown_seconds': 4,
      'auto_record_evidence': 1,
      'notify_contacts': 0,
      'share_live_location': 1,
      'sos_settings_updated_at': 123456,
      'server_updated_at': 123456,
      'cache_fetched_at': 123456,
    });

    await LocalDatabaseSchema.migrate(database, 3, 4);

    final user = (await database.query(AppUserCacheTable.name)).single;
    final backup = await database.rawQuery('''SELECT name FROM sqlite_master
         WHERE type = 'table' AND name = 'app_user_cache_v3_backup' ''');
    expect(user[AppUserCacheTable.contentTemplate], 'Cần hỗ trợ y tế');
    expect(user[AppUserCacheTable.countdownSeconds], 4);
    expect(user[AppUserCacheTable.notifyContacts], 0);
    expect(backup, hasLength(1));
  });
}
