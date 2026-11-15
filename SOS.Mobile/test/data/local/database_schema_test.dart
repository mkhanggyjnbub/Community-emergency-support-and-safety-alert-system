import 'package:community_emergency_sos/data/local/database_schema.dart';
import 'package:community_emergency_sos/data/local/tables/local_tables.dart';
import 'package:community_emergency_sos/models/sos_shortcut_model.dart';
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

  test('creates exactly the active local tables', () async {
    final rows = await database.rawQuery(
      '''SELECT name FROM sqlite_master WHERE type = 'table' ''',
    );
    final names = rows.map((row) => row['name']).whereType<String>().toSet();

    expect(LocalTableNames.all, hasLength(17));
    expect(names, containsAll(LocalTableNames.all));
  });

  test('version 18 adds per-account danger alert state', () async {
    await database.execute('DROP TABLE ${DangerAlertStateTable.name}');

    await LocalDatabaseSchema.migrate(database, 17, 18);

    final tables = await database.rawQuery(
      "SELECT name FROM sqlite_master WHERE type = 'table' AND name = ?",
      [DangerAlertStateTable.name],
    );
    expect(tables, hasLength(1));
  });

  test('version 14 adds shortcut type and slot columns', () async {
    await database.execute('DROP TABLE ${SosShortcutCacheTable.name}');
    await database.execute('''
      CREATE TABLE ${SosShortcutCacheTable.name} (
        shortcut_id TEXT PRIMARY KEY,
        owner_user_id TEXT NOT NULL,
        shortcut_name TEXT NOT NULL,
        auto_record_evidence INTEGER NOT NULL,
        notify_contacts INTEGER NOT NULL,
        notify_safety_circle INTEGER NOT NULL DEFAULT 0,
        use_contact_settings INTEGER,
        share_live_location INTEGER NOT NULL DEFAULT 1,
        is_enabled INTEGER NOT NULL,
        updated_at INTEGER NOT NULL
      )
    ''');

    await LocalDatabaseSchema.migrate(database, 13, 14);

    final columns = await database.rawQuery(
      'PRAGMA table_info(${SosShortcutCacheTable.name})',
    );
    final names = columns.map((column) => column['name']).toSet();
    expect(names, contains(SosShortcutCacheTable.shortcutType));
    expect(names, contains(SosShortcutCacheTable.slotIndex));
    expect(names, isNot(contains('share_live_location')));
  });

  test(
    'version 11 preserves contacts and SMS while repairing legacy priorities',
    () async {
      const owner = '018f47a0-7b7c-7000-8000-000000000001';
      await database.insert('app_user_cache', {
        'user_id': owner,
        'full_name': 'Owner',
        'email': 'owner@example.test',
        'user_type': 'Customer',
        'content_template': 'Existing SOS',
        'sos_settings_updated_at': 12,
        'updated_at': 12,
      });
      for (var i = 1; i <= 3; i++) {
        await database.insert('contact_cache', {
          'contact_id': '018f47a0-7b7c-7000-8000-00000000001$i',
          'owner_user_id': owner,
          'contact_name': 'Contact $i',
          'phone_number': '090123456$i',
          'email': 'contact$i@example.test',
          'notify_on_sos': 1,
          'sms_enabled': i == 1 ? 1 : 0,
          'call_enabled': i == 2 ? 1 : 0,
          'share_location': i == 3 ? 1 : 0,
          'priority_order': 0,
          'updated_at': 10,
          'cache_fetched_at': 11,
        });
      }
      final before = await database.query(
        'contact_cache',
        orderBy: 'contact_id',
      );
      await database.execute('DROP TABLE contact_cache_state');
      await database.execute(
        'CREATE TABLE contact_cache_state (owner_user_id TEXT PRIMARY KEY, fetched_at INTEGER NOT NULL)',
      );
      await database.insert('contact_cache_state', {
        'owner_user_id': owner,
        'fetched_at': 11,
      });
      await LocalDatabaseSchema.migrate(database, 10, 11);
      final after = await database.query(
        'contact_cache',
        orderBy: 'contact_id',
      );
      expect(after.length, before.length);
      for (var i = 0; i < after.length; i++) {
        expect(after[i], {...before[i], 'priority_order': i + 1});
      }
      final state = (await database.query('contact_cache_state')).single;
      expect(state['fetched_at'], 11);
      expect(state['pending_sync'], 0);
      expect(state['sms_content'], isNull);
      expect(
        (await database.query('app_user_cache')).single['content_template'],
        'Existing SOS',
      );
    },
  );

  test('version 7 migration creates the contact snapshot marker', () async {
    await database.execute('DROP TABLE ${ContactCacheStateTable.name}');

    await LocalDatabaseSchema.migrate(database, 7, 8);

    final tables = await database.rawQuery(
      "SELECT name FROM sqlite_master WHERE type = 'table' AND name = ?",
      [ContactCacheStateTable.name],
    );
    expect(tables, hasLength(1));
  });

  test('version 10 migration separates packed contact channels', () async {
    const userId = '018f47a0-7b7c-7000-8000-000000000001';
    const contactId = '018f47a0-7b7c-7000-8000-000000000002';
    const packedSmsCallPriorityTwo = (1 << 30) | (2 << 2) | 1 | 2;
    await database.insert(AppUserCacheTable.name, {
      AppUserCacheTable.userId: userId,
      AppUserCacheTable.fullName: 'Test User',
      AppUserCacheTable.email: 'test@example.com',
      AppUserCacheTable.userType: 'Customer',
      AppUserCacheTable.sosSettingsUpdatedAt: 1,
      AppUserCacheTable.updatedAt: 1,
    });
    await database.execute('DROP TABLE ${ContactCacheTable.name}');
    await database.execute('''
      CREATE TABLE ${ContactCacheTable.name} (
        contact_id TEXT NOT NULL PRIMARY KEY,
        owner_user_id TEXT NOT NULL,
        linked_user_id TEXT,
        contact_name TEXT NOT NULL,
        phone_number TEXT,
        email TEXT,
        notify_on_sos INTEGER NOT NULL DEFAULT 1,
        share_location INTEGER NOT NULL DEFAULT 1,
        priority_order INTEGER NOT NULL DEFAULT 1,
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL
      )
    ''');
    await database.insert(ContactCacheTable.name, {
      ContactCacheTable.contactId: contactId,
      ContactCacheTable.ownerUserId: userId,
      ContactCacheTable.contactName: 'Emergency Contact',
      ContactCacheTable.phoneNumber: '+84900000001',
      ContactCacheTable.notifyOnSos: 1,
      ContactCacheTable.shareLocation: 1,
      ContactCacheTable.priorityOrder: packedSmsCallPriorityTwo,
      ContactCacheTable.updatedAt: 1,
      ContactCacheTable.cacheFetchedAt: 1,
    });

    await LocalDatabaseSchema.migrate(database, 9, 10);

    final row = (await database.query(ContactCacheTable.name)).single;
    expect(row[ContactCacheTable.smsEnabled], 1);
    expect(row[ContactCacheTable.callEnabled], 1);
    expect(row[ContactCacheTable.priorityOrder], 2);
  });

  test('version 11 migration adds the Contact Setting toggle', () async {
    await database.close();
    database = await databaseFactoryFfi.openDatabase(inMemoryDatabasePath);
    await database.execute('''
      CREATE TABLE ${AppUserCacheTable.name} (
        user_id TEXT PRIMARY KEY,
        full_name TEXT NOT NULL
      )
    ''');
    await database.execute('''
      CREATE TABLE ${SosShortcutCacheTable.name} (
        shortcut_id TEXT PRIMARY KEY
      )
    ''');
    await database.execute('''
      CREATE TABLE ${ContactCacheTable.name} (
        contact_id TEXT PRIMARY KEY,
        owner_user_id TEXT NOT NULL,
        contact_name TEXT NOT NULL,
        priority_order INTEGER NOT NULL
      )
    ''');

    await LocalDatabaseSchema.migrate(database, 10, 11);

    final userColumns = await database.rawQuery(
      'PRAGMA table_info(${AppUserCacheTable.name})',
    );
    final shortcutColumns = await database.rawQuery(
      'PRAGMA table_info(${SosShortcutCacheTable.name})',
    );
    expect(
      userColumns.map((column) => column['name']),
      contains(AppUserCacheTable.useContactSettings),
    );
    expect(
      shortcutColumns.map((column) => column['name']),
      contains(SosShortcutCacheTable.useContactSettings),
    );
  });

  test('version 12 migration disables Supporter notifications', () async {
    const userId = '018f47a0-7b7c-7000-8000-000000000001';
    const shortcutId = '018f47a0-7b7c-7000-8000-000000000002';
    await database.insert(AppUserCacheTable.name, {
      AppUserCacheTable.userId: userId,
      AppUserCacheTable.fullName: 'Test User',
      AppUserCacheTable.email: 'test@example.com',
      AppUserCacheTable.userType: 'Customer',
      AppUserCacheTable.notifyContacts: 1,
      AppUserCacheTable.sosSettingsUpdatedAt: 1,
      AppUserCacheTable.updatedAt: 1,
    });
    await database.insert(SosShortcutCacheTable.name, {
      SosShortcutCacheTable.shortcutId: shortcutId,
      SosShortcutCacheTable.ownerUserId: userId,
      SosShortcutCacheTable.shortcutName: 'Medical',
      SosShortcutCacheTable.shortcutType: SosShortcutType.medical.name,
      SosShortcutCacheTable.slotIndex: 0,
      SosShortcutCacheTable.autoRecordEvidence: 0,
      SosShortcutCacheTable.notifyContacts: 1,
      SosShortcutCacheTable.isEnabled: 1,
      SosShortcutCacheTable.updatedAt: 1,
    });

    await LocalDatabaseSchema.migrate(database, 11, 12);

    final user = (await database.query(AppUserCacheTable.name)).single;
    final shortcut = (await database.query(SosShortcutCacheTable.name)).single;
    expect(user[AppUserCacheTable.notifyContacts], 0);
    expect(shortcut[SosShortcutCacheTable.notifyContacts], 0);
  });

  test(
    'version 13 migration adds Safety Circle notification toggles',
    () async {
      await database.close();
      database = await databaseFactoryFfi.openDatabase(inMemoryDatabasePath);
      await database.execute('''
      CREATE TABLE ${AppUserCacheTable.name} (
        user_id TEXT PRIMARY KEY
      )
    ''');
      await database.execute('''
      CREATE TABLE ${SosShortcutCacheTable.name} (
        shortcut_id TEXT PRIMARY KEY
      )
    ''');

      await LocalDatabaseSchema.migrate(database, 12, 13);

      final userColumns = await database.rawQuery(
        'PRAGMA table_info(${AppUserCacheTable.name})',
      );
      final shortcutColumns = await database.rawQuery(
        'PRAGMA table_info(${SosShortcutCacheTable.name})',
      );
      expect(
        userColumns.map((column) => column['name']),
        contains(AppUserCacheTable.notifySafetyCircle),
      );
      expect(
        shortcutColumns.map((column) => column['name']),
        contains(SosShortcutCacheTable.notifySafetyCircle),
      );
    },
  );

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
      expect(row[AppUserCacheTable.notifyContacts], 0);
      expect(row[AppUserCacheTable.notifySafetyCircle], 0);
      expect(row[AppUserCacheTable.useContactSettings], 1);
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

    await database.execute('''CREATE TABLE contact_cache (
      contact_id TEXT PRIMARY KEY, owner_user_id TEXT, contact_name TEXT,
      phone_number TEXT, notify_on_sos INTEGER, share_location INTEGER,
      priority_order INTEGER, updated_at INTEGER, cache_fetched_at INTEGER
    )''');
    await database.insert('contact_cache', {
      'contact_id': '018f47a0-7b7c-7000-8000-000000000002',
      'owner_user_id': userId,
      'contact_name': 'Legacy contact',
      'phone_number': '0901234567',
      'notify_on_sos': 1,
      'share_location': 1,
      'priority_order': 0,
      'updated_at': 123456,
      'cache_fetched_at': 123456,
    });
    await LocalDatabaseSchema.migrate(database, 3, 11);

    final user = (await database.query(AppUserCacheTable.name)).single;
    final backup = await database.rawQuery('''SELECT name FROM sqlite_master
         WHERE type = 'table' AND name = 'app_user_cache_v3_backup' ''');
    expect(user[AppUserCacheTable.contentTemplate], 'Cần hỗ trợ y tế');
    expect(user[AppUserCacheTable.countdownSeconds], 4);
    expect(user[AppUserCacheTable.notifyContacts], 0);
    expect(backup, hasLength(1));
    final contact = (await database.query('contact_cache')).single;
    expect(contact['contact_name'], 'Legacy contact');
    expect(contact['phone_number'], '0901234567');
    expect(contact['sms_enabled'], 1);
    expect(contact['call_enabled'], 0);
    expect(contact['share_location'], 1);
    expect(contact['priority_order'], 1);
  });

  test(
    'migrates version 4 Evidence storage to the local-first schema',
    () async {
      await database.close();
      database = await databaseFactoryFfi.openDatabase(inMemoryDatabasePath);
      await database.execute('''
      CREATE TABLE local_evidence (
        local_evidence_id TEXT PRIMARY KEY,
        server_evidence_id TEXT,
        local_sos_id TEXT NOT NULL,
        evidence_title TEXT NOT NULL,
        file_path TEXT NOT NULL,
        evidence_type TEXT NOT NULL,
        mime_type TEXT NOT NULL,
        file_size_bytes INTEGER NOT NULL,
        sha256_hex TEXT NOT NULL,
        captured_at INTEGER NOT NULL,
        upload_status TEXT NOT NULL,
        created_at INTEGER NOT NULL
      )
    ''');

      await LocalDatabaseSchema.migrate(database, 4, 5);

      final columns = await database.rawQuery(
        'PRAGMA table_info(${LocalEvidenceTable.name})',
      );
      final names = columns.map((row) => row['name']).toSet();
      expect(names, contains(LocalEvidenceTable.ownerUserId));
      expect(names, contains(LocalEvidenceTable.evidenceGroupId));
      expect(names, contains(LocalEvidenceTable.syncStatus));
      final backup = await database.rawQuery('''SELECT name FROM sqlite_master
         WHERE type = 'table' AND name = 'local_evidence_v4_backup' ''');
      expect(backup, hasLength(1));
    },
  );

  test('migrates version 5 Evidence storage to attachment rows', () async {
    await database.close();
    database = await databaseFactoryFfi.openDatabase(inMemoryDatabasePath);
    await database.execute('PRAGMA foreign_keys = ON');
    await LocalDatabaseSchema.create(database);

    await LocalDatabaseSchema.migrate(database, 5, 6);

    final attachmentColumns = await database.rawQuery(
      'PRAGMA table_info(${LocalEvidenceAttachmentTable.name})',
    );
    final names = attachmentColumns.map((row) => row['name']).toSet();
    expect(names, contains(LocalEvidenceAttachmentTable.localAttachmentId));
    expect(names, contains(LocalEvidenceAttachmentTable.localEvidenceId));
    expect(names, contains(LocalEvidenceAttachmentTable.mediaType));
    expect(names, contains(LocalEvidenceAttachmentTable.fileUrl));
    expect(names, contains(LocalEvidenceAttachmentTable.localFilePath));
    expect(names, contains(LocalEvidenceAttachmentTable.sortOrder));
    expect(names, isNot(contains('server_attachment_id')));
  });

  test('migrates version 6 attachments without losing rows', () async {
    const userId = '018f47a0-7b7c-7000-8000-000000000001';
    const evidenceId = '018f47a0-7b7c-7000-8000-000000000011';
    await database.insert(AppUserCacheTable.name, {
      AppUserCacheTable.userId: userId,
      AppUserCacheTable.fullName: 'Test User',
      AppUserCacheTable.email: 'test@example.com',
      AppUserCacheTable.userType: 'Customer',
      AppUserCacheTable.sosSettingsUpdatedAt: 1,
      AppUserCacheTable.updatedAt: 1,
    });
    await database.insert(LocalEvidenceTable.name, {
      LocalEvidenceTable.localEvidenceId: evidenceId,
      LocalEvidenceTable.evidenceGroupId:
          '018f47a0-7b7c-7000-8000-000000000012',
      LocalEvidenceTable.ownerUserId: userId,
      LocalEvidenceTable.operation: 'CACHE',
      LocalEvidenceTable.evidenceTitle: 'Migration test',
      LocalEvidenceTable.mediaType: 'image',
      LocalEvidenceTable.fileSizeBytes: 10,
      LocalEvidenceTable.versionNumber: 1,
      LocalEvidenceTable.versionStatus: 'ACTIVE',
      LocalEvidenceTable.sourceType: 'MANUAL',
      LocalEvidenceTable.syncStatus: 'SYNCED',
      LocalEvidenceTable.createdAt: 1,
    });
    await database.execute('DROP TABLE ${LocalEvidenceAttachmentTable.name}');
    await database.execute('''
      CREATE TABLE ${LocalEvidenceAttachmentTable.name} (
        local_attachment_id TEXT NOT NULL PRIMARY KEY,
        local_evidence_id TEXT NOT NULL,
        server_attachment_id TEXT,
        media_type TEXT NOT NULL,
        local_file_path TEXT,
        file_url TEXT,
        file_size_bytes INTEGER NOT NULL,
        captured_at INTEGER,
        sort_order INTEGER NOT NULL,
        created_at INTEGER NOT NULL
      )
    ''');
    await database.insert(LocalEvidenceAttachmentTable.name, {
      LocalEvidenceAttachmentTable.localAttachmentId:
          '018f47a0-7b7c-7000-8000-000000000010',
      LocalEvidenceAttachmentTable.localEvidenceId: evidenceId,
      'server_attachment_id': '018f47a0-7b7c-7000-8000-000000000013',
      LocalEvidenceAttachmentTable.mediaType: 'image',
      LocalEvidenceAttachmentTable.fileSizeBytes: 10,
      LocalEvidenceAttachmentTable.sortOrder: 1,
      LocalEvidenceAttachmentTable.createdAt: 1,
    });

    await LocalDatabaseSchema.migrate(database, 6, 7);

    final columns = await database.rawQuery(
      'PRAGMA table_info(${LocalEvidenceAttachmentTable.name})',
    );
    final names = columns.map((row) => row['name']).toSet();
    expect(names, isNot(contains('server_attachment_id')));
    expect(
      await database.query(LocalEvidenceAttachmentTable.name),
      hasLength(1),
    );
  });
}
