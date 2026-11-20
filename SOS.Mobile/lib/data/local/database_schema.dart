import 'package:sqflite/sqflite.dart';

import 'tables/local_tables.dart';

abstract final class LocalDatabaseSchema {
  static const version = 19;

  static const _nowEpochMilliseconds =
      '(CAST(strftime(\'%s\', \'now\') AS INTEGER) * 1000)';

  static Future<void> create(DatabaseExecutor database) async {
    final batch = database.batch();

    for (final statement in _createTableStatements) {
      batch.execute(statement);
    }
    for (final statement in _createIndexStatements) {
      batch.execute(statement);
    }

    await batch.commit(noResult: true);
  }

  static Future<void> migrate(
    Database database,
    int oldVersion,
    int newVersion,
  ) async {
    if (oldVersion >= version) return;
    if (oldVersion >= 4 &&
        oldVersion < 19 &&
        newVersion >= 19 &&
        !await _columnExists(
          database,
          AppUserCacheTable.name,
          AppUserCacheTable.isEkycVerified,
        )) {
      // Preserve existing users/outboxes; unknown verification stays null until
      // the next authoritative profile response.
      await database.execute(
        'ALTER TABLE ${AppUserCacheTable.name} ADD COLUMN '
        '${AppUserCacheTable.isEkycVerified} INTEGER '
        'CHECK(${AppUserCacheTable.isEkycVerified} IN (0, 1))',
      );
    }
    if (oldVersion < 4) {
      await _migrateToVersion4WithBackups(database);
      await _repairContactPriorities(database);
      return;
    }
    if (oldVersion < 16 && newVersion >= 16) {
      await database.execute(_createCircleSnapshotStatement);
      for (final column in {
        'support_points': 'INTEGER',
        'gender': 'TEXT',
        'date_of_birth': 'TEXT',
        'address': 'TEXT',
      }.entries) {
        if (!await _columnExists(
          database,
          AppUserCacheTable.name,
          column.key,
        )) {
          await database.execute(
            'ALTER TABLE ${AppUserCacheTable.name} '
            'ADD COLUMN ${column.key} ${column.value}',
          );
        }
      }
    }
    if (oldVersion < 17 &&
        newVersion >= 17 &&
        await _tableExists(database, AppUserCacheTable.name) &&
        !await _columnExists(
          database,
          AppUserCacheTable.name,
          AppUserCacheTable.isAvailableForSupport,
        )) {
      await database.execute(
        'ALTER TABLE ${AppUserCacheTable.name} '
        'ADD COLUMN ${AppUserCacheTable.isAvailableForSupport} INTEGER NOT NULL '
        'DEFAULT 0 CHECK(${AppUserCacheTable.isAvailableForSupport} IN (0, 1))',
      );
    }
    if (oldVersion < 18 && newVersion >= 18) {
      await database.execute(_createDangerAlertStateTableStatement);
      await database.execute(
        'CREATE INDEX IF NOT EXISTS ix_danger_alert_state_owner '
        'ON ${DangerAlertStateTable.name}(owner_user_id)',
      );
    }
    if (oldVersion < 5) await _migrateEvidenceToVersion5(database);
    if (oldVersion < 6) await _migrateEvidenceAttachmentsToVersion6(database);
    if (oldVersion >= 6 && oldVersion < 7) {
      await _removeServerAttachmentId(database);
    }
    if (oldVersion < 8 &&
        await _tableExists(database, AppUserCacheTable.name)) {
      if (!await _columnExists(
        database,
        AppUserCacheTable.name,
        AppUserCacheTable.connectionCode,
      )) {
        await database.execute(
          'ALTER TABLE ${AppUserCacheTable.name} ADD COLUMN ${AppUserCacheTable.connectionCode} TEXT CHECK(${AppUserCacheTable.connectionCode} IS NULL OR length(${AppUserCacheTable.connectionCode}) <= 50)',
        );
      }
      if (!await _columnExists(
        database,
        AppUserCacheTable.name,
        AppUserCacheTable.createdAt,
      )) {
        await database.execute(
          'ALTER TABLE ${AppUserCacheTable.name} ADD COLUMN ${AppUserCacheTable.createdAt} INTEGER',
        );
      }
      await database.execute(_createContactCacheStateTableStatement);
    }
    if (oldVersion < 10) await _migrateContactChannelsToVersion10(database);
    if (oldVersion < 11 && newVersion >= 11) {
      await database.execute(_createContactCacheStateTableStatement);
      for (final column in {
        'sms_content': 'TEXT CHECK(length(sms_content) <= 2000)',
        'settings_updated_at': 'INTEGER',
        'pending_sync':
            'INTEGER NOT NULL DEFAULT 0 CHECK(pending_sync IN (0, 1))',
      }.entries) {
        if (!await _columnExists(
          database,
          ContactCacheStateTable.name,
          column.key,
        )) {
          await database.execute(
            'ALTER TABLE ${ContactCacheStateTable.name} ADD COLUMN ${column.key} ${column.value}',
          );
        }
      }
      await _repairContactPriorities(database);
      await _migrateContactSettingToggleToVersion11(database);
    }
    if (oldVersion < 12 && newVersion >= 12) {
      await _disableSupporterNotificationsToVersion12(database);
    }
    if (oldVersion < 13 && newVersion >= 13) {
      // Version 13 repairs databases created before either toggle was added.
      // Both migrations are guarded, so existing values and pending SOS data
      // are preserved.
      await _migrateContactSettingToggleToVersion11(database);
      await _migrateSafetyCircleNotificationToggleToVersion13(database);
    }
    if (oldVersion < 14 && newVersion >= 14) {
      await _migrateSosShortcutLayoutToVersion14(database);
    }
    if (oldVersion < 15 && newVersion >= 15) {
      // Re-run the idempotent shortcut migration for development databases
      // that opened an early version 14 before the legacy column was removed.
      await _migrateSosShortcutLayoutToVersion14(database);
    }
  }

  static Future<void> _migrateSosShortcutLayoutToVersion14(
    Database database,
  ) async {
    if (!await _tableExists(database, SosShortcutCacheTable.name)) return;
    if (await _columnExists(
      database,
      SosShortcutCacheTable.name,
      'share_live_location',
    )) {
      await database.execute(
        'ALTER TABLE ${SosShortcutCacheTable.name} '
        'DROP COLUMN share_live_location',
      );
    }
    if (!await _columnExists(
      database,
      SosShortcutCacheTable.name,
      SosShortcutCacheTable.shortcutType,
    )) {
      await database.execute(
        'ALTER TABLE ${SosShortcutCacheTable.name} '
        'ADD COLUMN ${SosShortcutCacheTable.shortcutType} TEXT NOT NULL '
        "DEFAULT 'other' CHECK(${SosShortcutCacheTable.shortcutType} IN "
        "('family', 'medical', 'fire', 'police', 'other'))",
      );
    }
    if (!await _columnExists(
      database,
      SosShortcutCacheTable.name,
      SosShortcutCacheTable.slotIndex,
    )) {
      await database.execute(
        'ALTER TABLE ${SosShortcutCacheTable.name} '
        'ADD COLUMN ${SosShortcutCacheTable.slotIndex} INTEGER NOT NULL '
        'DEFAULT 0 CHECK(${SosShortcutCacheTable.slotIndex} BETWEEN 0 AND 3)',
      );
    }
  }

  static Future<void> _migrateSafetyCircleNotificationToggleToVersion13(
    Database database,
  ) async {
    if (await _tableExists(database, AppUserCacheTable.name) &&
        !await _columnExists(
          database,
          AppUserCacheTable.name,
          AppUserCacheTable.notifySafetyCircle,
        )) {
      await database.execute(
        'ALTER TABLE ${AppUserCacheTable.name} '
        'ADD COLUMN ${AppUserCacheTable.notifySafetyCircle} INTEGER NOT NULL '
        'DEFAULT 0 CHECK(${AppUserCacheTable.notifySafetyCircle} IN (0, 1))',
      );
    }
    if (await _tableExists(database, SosShortcutCacheTable.name) &&
        !await _columnExists(
          database,
          SosShortcutCacheTable.name,
          SosShortcutCacheTable.notifySafetyCircle,
        )) {
      await database.execute(
        'ALTER TABLE ${SosShortcutCacheTable.name} '
        'ADD COLUMN ${SosShortcutCacheTable.notifySafetyCircle} INTEGER NOT NULL '
        'DEFAULT 0 CHECK(${SosShortcutCacheTable.notifySafetyCircle} IN (0, 1))',
      );
    }
  }

  static Future<void> _disableSupporterNotificationsToVersion12(
    Database database,
  ) async {
    if (await _tableExists(database, AppUserCacheTable.name)) {
      await database.update(AppUserCacheTable.name, {
        AppUserCacheTable.notifyContacts: 0,
      });
    }
    if (await _tableExists(database, SosShortcutCacheTable.name)) {
      await database.update(SosShortcutCacheTable.name, {
        SosShortcutCacheTable.notifyContacts: 0,
      });
    }
  }

  static Future<void> _migrateContactSettingToggleToVersion11(
    Database database,
  ) async {
    if (await _tableExists(database, AppUserCacheTable.name) &&
        !await _columnExists(
          database,
          AppUserCacheTable.name,
          AppUserCacheTable.useContactSettings,
        )) {
      await database.execute(
        'ALTER TABLE ${AppUserCacheTable.name} '
        'ADD COLUMN ${AppUserCacheTable.useContactSettings} INTEGER NOT NULL '
        'DEFAULT 1 CHECK(${AppUserCacheTable.useContactSettings} IN (0, 1))',
      );
    }
    if (await _tableExists(database, SosShortcutCacheTable.name) &&
        !await _columnExists(
          database,
          SosShortcutCacheTable.name,
          SosShortcutCacheTable.useContactSettings,
        )) {
      await database.execute(
        'ALTER TABLE ${SosShortcutCacheTable.name} '
        'ADD COLUMN ${SosShortcutCacheTable.useContactSettings} INTEGER '
        'CHECK(${SosShortcutCacheTable.useContactSettings} IS NULL OR '
        '${SosShortcutCacheTable.useContactSettings} IN (0, 1))',
      );
    }
  }

  static Future<void> _repairContactPriorities(Database database) async {
    final owners = await database.rawQuery('''
      SELECT owner_user_id FROM ${ContactCacheTable.name}
      GROUP BY owner_user_id
      HAVING MIN(priority_order) < 1 OR COUNT(DISTINCT priority_order) != COUNT(*)
    ''');
    for (final owner in owners) {
      final rows = await database.query(
        ContactCacheTable.name,
        where: 'owner_user_id = ?',
        whereArgs: [owner['owner_user_id']],
        orderBy:
            'CASE WHEN priority_order > 0 THEN priority_order ELSE 2147483647 END, contact_name, contact_id',
      );
      for (var index = 0; index < rows.length; index++) {
        await database.update(
          ContactCacheTable.name,
          {'priority_order': index + 1},
          where: 'owner_user_id = ? AND contact_id = ?',
          whereArgs: [owner['owner_user_id'], rows[index]['contact_id']],
        );
      }
    }
  }

  static Future<void> _migrateContactChannelsToVersion10(
    Database database,
  ) async {
    if (!await _tableExists(database, ContactCacheTable.name)) {
      await database.execute(_createContactCacheTableStatement);
      await database.execute(
        'CREATE INDEX IF NOT EXISTS ix_contact_cache_owner_priority '
        'ON ${ContactCacheTable.name}(owner_user_id, priority_order)',
      );
      return;
    }

    const backupTable = 'contact_cache_v9_backup';
    await database.execute(
      'ALTER TABLE ${ContactCacheTable.name} RENAME TO $backupTable',
    );
    await database.execute(_createContactCacheTableStatement);
    await database.execute('''
      INSERT INTO ${ContactCacheTable.name} (
        contact_id,
        owner_user_id,
        linked_user_id,
        contact_name,
        phone_number,
        email,
        notify_on_sos,
        sms_enabled,
        call_enabled,
        share_location,
        priority_order,
        updated_at,
        cache_fetched_at
      )
      SELECT
        contact_id,
        owner_user_id,
        linked_user_id,
        contact_name,
        phone_number,
        email,
        notify_on_sos,
        CASE
          WHEN (priority_order & 1073741824) != 0
            THEN CASE WHEN (priority_order & 1) != 0 THEN 1 ELSE 0 END
          ELSE notify_on_sos
        END,
        CASE
          WHEN (priority_order & 1073741824) != 0
            THEN CASE WHEN (priority_order & 2) != 0 THEN 1 ELSE 0 END
          ELSE CASE WHEN priority_order > 0 THEN 1 ELSE 0 END
        END,
        share_location,
        CASE
          WHEN (priority_order & 1073741824) != 0 THEN
            CASE
              WHEN (priority_order & 2) != 0
                THEN ((priority_order & ~1073741824) >> 2)
              ELSE 0
            END
          ELSE priority_order
        END,
        updated_at,
        cache_fetched_at
      FROM $backupTable
    ''');
    await database.execute('DROP TABLE $backupTable');
    await database.execute(
      'CREATE INDEX IF NOT EXISTS ix_contact_cache_owner_priority '
      'ON ${ContactCacheTable.name}(owner_user_id, priority_order)',
    );
  }

  static Future<void> _removeServerAttachmentId(Database database) async {
    if (!await _tableExists(database, LocalEvidenceAttachmentTable.name)) {
      await database.execute(_createLocalEvidenceAttachmentTableStatement);
      return;
    }
    const backupTable = 'local_evidence_attachment_v6_backup';
    await database.execute(
      'ALTER TABLE ${LocalEvidenceAttachmentTable.name} '
      'RENAME TO $backupTable',
    );
    await database.execute(_createLocalEvidenceAttachmentTableStatement);
    await database.execute('''
      INSERT INTO ${LocalEvidenceAttachmentTable.name} (
        local_attachment_id,
        local_evidence_id,
        media_type,
        local_file_path,
        file_url,
        file_size_bytes,
        captured_at,
        sort_order,
        created_at
      )
      SELECT
        local_attachment_id,
        local_evidence_id,
        media_type,
        local_file_path,
        file_url,
        file_size_bytes,
        captured_at,
        sort_order,
        created_at
      FROM $backupTable
    ''');
    await database.execute('DROP TABLE $backupTable');
    await database.execute(
      'CREATE INDEX IF NOT EXISTS ix_local_evidence_attachment_evidence '
      'ON ${LocalEvidenceAttachmentTable.name}(local_evidence_id, sort_order)',
    );
  }

  static Future<void> _migrateEvidenceAttachmentsToVersion6(
    Database database,
  ) async {
    if (await _tableExists(database, SyncQueueTable.name)) {
      await database.delete(
        SyncQueueTable.name,
        where: '${SyncQueueTable.entityType} = ?',
        whereArgs: ['EVIDENCE'],
      );
    }
    if (await _tableExists(database, LocalEvidenceTable.name)) {
      await database.delete(LocalEvidenceTable.name);
    }
    await database.execute(_createLocalEvidenceAttachmentTableStatement);
    await database.execute(
      'CREATE INDEX IF NOT EXISTS ix_local_evidence_attachment_evidence '
      'ON ${LocalEvidenceAttachmentTable.name}(local_evidence_id, sort_order)',
    );
  }

  static Future<void> _migrateEvidenceToVersion5(Database database) async {
    const backupName = 'local_evidence_v4_backup';
    if (await _tableExists(database, LocalEvidenceTable.name) &&
        !await _tableExists(database, backupName)) {
      await database.execute(
        'ALTER TABLE ${LocalEvidenceTable.name} RENAME TO $backupName',
      );
    }
    await database.execute(_createLocalEvidenceTableStatement);
    await database.execute(
      'CREATE INDEX IF NOT EXISTS ix_local_evidence_owner_created '
      'ON ${LocalEvidenceTable.name}(owner_user_id, created_at DESC)',
    );
    await database.execute(
      'CREATE INDEX IF NOT EXISTS ix_local_evidence_group_sync '
      'ON ${LocalEvidenceTable.name}(evidence_group_id, sync_status)',
    );
  }

  static Future<void> _migrateToVersion4WithBackups(Database database) async {
    for (final tableName in LocalTableNames.all.reversed) {
      final backupName = '${tableName}_v3_backup';
      if (await _tableExists(database, tableName) &&
          !await _tableExists(database, backupName)) {
        await database.execute('ALTER TABLE $tableName RENAME TO $backupName');
      }
    }

    await create(database);
    final now = DateTime.now().toUtc().millisecondsSinceEpoch;
    final users = await _readBackupRows(database, AppUserCacheTable.name);
    final sosRows = await _readBackupRows(database, LocalSosRequestTable.name);

    final knownUsers = <String>{};
    for (final row in users) {
      final userId = row['user_id']! as String;
      knownUsers.add(userId);
      await database.insert(AppUserCacheTable.name, {
        'user_id': userId,
        'full_name': row['full_name'],
        'email':
            row['email'] ?? 'offline-${userId.substring(0, 8)}@local.invalid',
        'phone_number': row['phone_number'],
        'avatar_url': row['avatar_url'],
        'user_type': row['user_type'] ?? 'Customer',
        'credibility_score': row['credibility_score'] ?? 0,
        'supporter_status': row['supporter_status'],
        'content_template': row['content_template'] ?? '',
        'countdown_seconds': row['countdown_seconds'] ?? 5,
        'auto_record_evidence': row['auto_record_evidence'] ?? 0,
        'notify_contacts': 0,
        'sos_settings_updated_at': _epoch(row['sos_settings_updated_at'], now),
        'updated_at': _epoch(
          row['updated_at'] ?? row['server_updated_at'],
          now,
        ),
        'cache_fetched_at': _epoch(row['cache_fetched_at'], now),
      });
    }

    for (final row in await _readBackupRows(database, ContactCacheTable.name)) {
      final packed = row['priority_order'] as int? ?? 0;
      final hasPackedChannels = (packed & (1 << 30)) != 0;
      final call =
          row['call_enabled'] ??
          (hasPackedChannels
              ? ((packed & 2) != 0 ? 1 : 0)
              : (packed > 0 ? 1 : 0));
      await database.insert(ContactCacheTable.name, {
        'contact_id': row['contact_id'],
        'owner_user_id': row['owner_user_id'],
        'linked_user_id': row['linked_user_id'],
        'contact_name': row['contact_name'],
        'phone_number': row['phone_number'],
        'email': row['email'],
        'notify_on_sos': row['notify_on_sos'] ?? 1,
        'sms_enabled':
            row['sms_enabled'] ??
            (hasPackedChannels
                ? ((packed & 1) != 0 ? 1 : 0)
                : (row['notify_on_sos'] ?? 0)),
        'call_enabled': call,
        'share_location': row['share_location'] ?? 0,
        'priority_order': hasPackedChannels
            ? ((packed & ~(1 << 30)) >> 2)
            : packed,
        'updated_at': _epoch(row['updated_at'], now),
        'cache_fetched_at': _epoch(row['cache_fetched_at'], now),
      });
    }

    for (final row in sosRows) {
      final ownerId = row['owner_user_id']! as String;
      if (!knownUsers.contains(ownerId)) {
        knownUsers.add(ownerId);
        await database.insert(AppUserCacheTable.name, {
          'user_id': ownerId,
          'full_name': row['reporter_name_snapshot'] ?? 'SOS user',
          'email': 'offline-${ownerId.substring(0, 8)}@local.invalid',
          'phone_number': row['reporter_phone_snapshot'],
          'user_type': 'Customer',
          'content_template': '',
          'countdown_seconds': 5,
          'sos_settings_updated_at': now,
          'updated_at': now,
        });
      }
      await database.insert(
        LocalSosRequestTable.name,
        _migrateSosRow(row, now),
      );
    }

    for (final row in await _readBackupRows(
      database,
      LocalLocationQueueTable.name,
    )) {
      await database.insert(LocalLocationQueueTable.name, row);
    }
    // Legacy evidence rows remain in the v3 backup because their SOS-only
    // schema cannot safely represent the new managed Evidence outbox.
    for (final row in await _readBackupRows(database, SyncQueueTable.name)) {
      await database.insert(SyncQueueTable.name, _migrateSyncRow(row, now));
    }

    for (final statement in _createIndexStatements) {
      await database.execute(
        statement.replaceFirst(
          'CREATE INDEX IF NOT EXISTS ',
          'CREATE INDEX IF NOT EXISTS v4_',
        ),
      );
    }
  }

  static Future<bool> _tableExists(Database database, String tableName) async {
    final rows = await database.rawQuery(
      '''SELECT name FROM sqlite_master
         WHERE type = 'table' AND name = ?''',
      [tableName],
    );
    return rows.isNotEmpty;
  }

  static Future<bool> _columnExists(
    Database database,
    String tableName,
    String columnName,
  ) async {
    final columns = await database.rawQuery('PRAGMA table_info($tableName)');
    return columns.any((column) => column['name'] == columnName);
  }

  static Future<List<Map<String, Object?>>> _readBackupRows(
    Database database,
    String tableName,
  ) async {
    final backupName = '${tableName}_v3_backup';
    return await _tableExists(database, backupName)
        ? await database.query(backupName)
        : <Map<String, Object?>>[];
  }

  static Map<String, Object?> _migrateSosRow(
    Map<String, Object?> row,
    int now,
  ) {
    return {
      'local_sos_id': row['local_sos_id'] ?? row['id'],
      'server_sos_id': row['server_sos_id'],
      'owner_user_id': row['owner_user_id'],
      'shortcut_id': row['shortcut_id'],
      'sos_message': row['sos_message'] ?? row['message_snapshot'],
      'settings_snapshot_json': row['settings_snapshot_json'],
      'danger_level': row['danger_level'],
      'latitude': row['latitude'] ?? 0.0,
      'longitude': row['longitude'] ?? 0.0,
      'accuracy_meters': row['accuracy_meters'] ?? row['location_accuracy_m'],
      'location_captured_at': _epoch(
        row['location_captured_at'],
        _epoch(row['created_at'], now),
      ),
      'created_at': _epoch(row['created_at'], now),
      'lifecycle_state': switch (row['lifecycle_state'] ?? row['sos_status']) {
        'CANCELLED' => 'CANCELLED',
        'CLOSED' || 'COMPLETED' => 'CLOSED',
        _ => 'OPEN',
      },
    };
  }

  static Map<String, Object?> _migrateSyncRow(
    Map<String, Object?> row,
    int now,
  ) {
    return {
      'sync_id': row['sync_id'] ?? row['id'],
      'entity_type': row['entity_type'],
      'entity_id': row['entity_id'],
      'operation': row['operation'],
      'payload_json': row['payload_json'],
      'status': switch (row['status']) {
        'SUCCESS' || 'SUCCEEDED' => 'SUCCEEDED',
        'RETRY_PENDING' || 'RETRY_WAIT' => 'RETRY_WAIT',
        'SYNCING' => 'SYNCING',
        'FAILED' || 'PAUSED_AUTH_REQUIRED' => 'FAILED',
        'CANCELLED' => 'CANCELLED',
        _ => 'PENDING',
      },
      'attempt_count': row['attempt_count'] ?? row['retry_count'] ?? 0,
      'next_attempt_at': row['next_attempt_at'] == null
          ? null
          : _epoch(row['next_attempt_at'], now),
      'created_at': _epoch(row['created_at'], now),
      'last_attempt_at': row['last_attempt_at'] == null
          ? null
          : _epoch(row['last_attempt_at'], now),
      'completed_at': row['completed_at'] == null
          ? null
          : _epoch(row['completed_at'], now),
      'last_error_code':
          row['last_error_code'] ??
          (row['status'] == 'PAUSED_AUTH_REQUIRED' ? 'AUTH_REQUIRED' : null),
      'last_error_message': row['last_error_message'] ?? row['last_error'],
    };
  }

  static int _epoch(Object? value, int fallback) {
    if (value is int) return value;
    if (value is String) {
      return DateTime.tryParse(value)?.toUtc().millisecondsSinceEpoch ??
          fallback;
    }
    return fallback;
  }

  static const _createCircleSnapshotStatement = '''
    CREATE TABLE IF NOT EXISTS safety_circle_snapshot_cache (
      viewer_user_id TEXT NOT NULL PRIMARY KEY,
      snapshot_json TEXT NOT NULL CHECK(length(snapshot_json) <= 524288),
      fetched_at INTEGER NOT NULL,
      FOREIGN KEY(viewer_user_id) REFERENCES app_user_cache(user_id) ON DELETE CASCADE
    )
  ''';

  static final List<String> _createTableStatements = [
    _createCircleSnapshotStatement,
    '''
      CREATE TABLE IF NOT EXISTS ${AppUserCacheTable.name} (
        user_id TEXT NOT NULL PRIMARY KEY CHECK(length(user_id) = 36),
        full_name TEXT NOT NULL CHECK(length(trim(full_name)) BETWEEN 1 AND 150),
        email TEXT NOT NULL CHECK(length(email) BETWEEN 1 AND 254),
        phone_number TEXT CHECK(phone_number IS NULL OR length(phone_number) <= 20),
        avatar_url TEXT CHECK(avatar_url IS NULL OR length(avatar_url) <= 2048),
        user_type TEXT NOT NULL CHECK(length(user_type) BETWEEN 1 AND 30),
        credibility_score INTEGER NOT NULL DEFAULT 0 CHECK(credibility_score >= 0),
        support_points INTEGER,
        is_ekyc_verified INTEGER CHECK(is_ekyc_verified IN (0, 1)),
        gender TEXT,
        date_of_birth TEXT,
        address TEXT,
        connection_code TEXT CHECK(connection_code IS NULL OR length(connection_code) <= 50),
        created_at INTEGER,
        supporter_status TEXT CHECK(supporter_status IS NULL OR length(supporter_status) <= 30),
        is_available_for_support INTEGER NOT NULL DEFAULT 0
          CHECK(is_available_for_support IN (0, 1)),
        content_template TEXT NOT NULL DEFAULT ''
          CHECK(length(content_template) <= 2000),
        countdown_seconds INTEGER NOT NULL DEFAULT 5
          CHECK(countdown_seconds >= 0),
        auto_record_evidence INTEGER NOT NULL DEFAULT 0
          CHECK(auto_record_evidence IN (0, 1)),
        notify_contacts INTEGER NOT NULL DEFAULT 0
          CHECK(notify_contacts IN (0, 1)),
        notify_safety_circle INTEGER NOT NULL DEFAULT 0
          CHECK(notify_safety_circle IN (0, 1)),
        use_contact_settings INTEGER NOT NULL DEFAULT 1
          CHECK(use_contact_settings IN (0, 1)),
        sos_settings_updated_at INTEGER NOT NULL,
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds
      )
    ''',
    _createContactCacheTableStatement,
    _createContactCacheStateTableStatement,
    '''
      CREATE TABLE IF NOT EXISTS ${SafetyCircleCacheTable.name} (
        circle_id TEXT NOT NULL PRIMARY KEY CHECK(length(circle_id) = 36),
        owner_user_id TEXT NOT NULL CHECK(length(owner_user_id) = 36),
        circle_name TEXT NOT NULL CHECK(length(trim(circle_name)) BETWEEN 1 AND 150),
        created_at INTEGER NOT NULL,
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        FOREIGN KEY(owner_user_id) REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE CASCADE
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${SafetyCircleMemberCacheTable.name} (
        circle_member_id TEXT NOT NULL PRIMARY KEY CHECK(length(circle_member_id) = 36),
        circle_id TEXT NOT NULL CHECK(length(circle_id) = 36),
        member_user_id TEXT NOT NULL CHECK(length(member_user_id) = 36),
        evocative_name TEXT CHECK(evocative_name IS NULL OR length(evocative_name) <= 150),
        status TEXT NOT NULL CHECK(length(status) BETWEEN 1 AND 30),
        location_sharing_consent INTEGER NOT NULL DEFAULT 0 CHECK(location_sharing_consent IN (0, 1)),
        invited_at INTEGER,
        joined_at INTEGER,
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        UNIQUE(circle_id, member_user_id),
        FOREIGN KEY(circle_id) REFERENCES ${SafetyCircleCacheTable.name}(circle_id) ON DELETE CASCADE
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${SosShortcutCacheTable.name} (
        shortcut_id TEXT NOT NULL PRIMARY KEY CHECK(length(shortcut_id) = 36),
        owner_user_id TEXT NOT NULL CHECK(length(owner_user_id) = 36),
        shortcut_name TEXT NOT NULL CHECK(length(trim(shortcut_name)) BETWEEN 1 AND 150),
        shortcut_type TEXT NOT NULL DEFAULT 'other'
          CHECK(shortcut_type IN ('family', 'medical', 'fire', 'police', 'other')),
        slot_index INTEGER NOT NULL CHECK(slot_index BETWEEN 0 AND 3),
        sos_message_template TEXT
          CHECK(sos_message_template IS NULL OR length(sos_message_template) <= 2000),
        countdown_seconds INTEGER CHECK(countdown_seconds IS NULL OR countdown_seconds >= 0),
        auto_record_evidence INTEGER NOT NULL CHECK(auto_record_evidence IN (0, 1)),
        notify_contacts INTEGER NOT NULL CHECK(notify_contacts IN (0, 1)),
        notify_safety_circle INTEGER NOT NULL DEFAULT 0
          CHECK(notify_safety_circle IN (0, 1)),
        use_contact_settings INTEGER
          CHECK(use_contact_settings IS NULL OR use_contact_settings IN (0, 1)),
        is_enabled INTEGER NOT NULL DEFAULT 1 CHECK(is_enabled IN (0, 1)),
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        UNIQUE(owner_user_id, slot_index),
        FOREIGN KEY(owner_user_id) REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE CASCADE
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${CheckpointCacheTable.name} (
        checkpoint_id TEXT NOT NULL PRIMARY KEY CHECK(length(checkpoint_id) = 36),
        name TEXT NOT NULL CHECK(length(trim(name)) BETWEEN 1 AND 150),
        description TEXT CHECK(description IS NULL OR length(description) <= 2000),
        latitude REAL NOT NULL CHECK(latitude BETWEEN -90 AND 90),
        longitude REAL NOT NULL CHECK(longitude BETWEEN -180 AND 180),
        risk_level TEXT NOT NULL CHECK(length(risk_level) BETWEEN 1 AND 30),
        status TEXT NOT NULL CHECK(length(status) BETWEEN 1 AND 30),
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        expires_at INTEGER CHECK(expires_at IS NULL OR expires_at >= cache_fetched_at)
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${DangerZoneCacheTable.name} (
        zone_id TEXT NOT NULL PRIMARY KEY CHECK(length(zone_id) = 36),
        zone_name TEXT NOT NULL CHECK(length(trim(zone_name)) BETWEEN 1 AND 150),
        description TEXT CHECK(description IS NULL OR length(description) <= 2000),
        geometry_geojson TEXT NOT NULL CHECK(length(geometry_geojson) BETWEEN 1 AND 262144),
        risk_level TEXT NOT NULL CHECK(length(risk_level) BETWEEN 1 AND 30),
        status TEXT NOT NULL CHECK(length(status) BETWEEN 1 AND 30),
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        expires_at INTEGER CHECK(expires_at IS NULL OR expires_at >= cache_fetched_at)
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${RouteCacheTable.name} (
        route_id TEXT NOT NULL PRIMARY KEY CHECK(length(route_id) = 36),
        route_name TEXT NOT NULL CHECK(length(trim(route_name)) BETWEEN 1 AND 150),
        description TEXT CHECK(description IS NULL OR length(description) <= 2000),
        route_geometry_geojson TEXT NOT NULL CHECK(length(route_geometry_geojson) BETWEEN 1 AND 262144),
        risk_level TEXT NOT NULL CHECK(length(risk_level) BETWEEN 1 AND 30),
        status TEXT NOT NULL CHECK(length(status) BETWEEN 1 AND 30),
        updated_at INTEGER NOT NULL,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        expires_at INTEGER CHECK(expires_at IS NULL OR expires_at >= cache_fetched_at)
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${NotificationCacheTable.name} (
        recipient_id TEXT NOT NULL PRIMARY KEY CHECK(length(recipient_id) = 36),
        notification_id TEXT NOT NULL CHECK(length(notification_id) = 36),
        user_id TEXT NOT NULL CHECK(length(user_id) = 36),
        title TEXT NOT NULL CHECK(length(trim(title)) BETWEEN 1 AND 150),
        content TEXT NOT NULL CHECK(length(content) BETWEEN 1 AND 4000),
        notification_type TEXT NOT NULL CHECK(length(notification_type) BETWEEN 1 AND 30),
        is_read INTEGER NOT NULL DEFAULT 0 CHECK(is_read IN (0, 1)),
        created_at INTEGER NOT NULL,
        updated_at INTEGER,
        expires_at INTEGER,
        cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        UNIQUE(notification_id, user_id),
        FOREIGN KEY(user_id) REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE CASCADE
      )
    ''',
    _createDangerAlertStateTableStatement,
    '''
      CREATE TABLE IF NOT EXISTS ${LocalSosRequestTable.name} (
        local_sos_id TEXT NOT NULL PRIMARY KEY CHECK(length(local_sos_id) = 36),
        server_sos_id TEXT UNIQUE
          CHECK(server_sos_id IS NULL OR length(server_sos_id) = 36),
        owner_user_id TEXT NOT NULL CHECK(length(owner_user_id) = 36),
        shortcut_id TEXT CHECK(shortcut_id IS NULL OR length(shortcut_id) = 36),
        sos_message TEXT NOT NULL
          CHECK(length(trim(sos_message)) BETWEEN 1 AND 2000),
        settings_snapshot_json TEXT NOT NULL
          CHECK(length(settings_snapshot_json) BETWEEN 1 AND 65536),
        danger_level TEXT NOT NULL CHECK(length(danger_level) BETWEEN 1 AND 30),
        latitude REAL NOT NULL CHECK(latitude BETWEEN -90 AND 90),
        longitude REAL NOT NULL CHECK(longitude BETWEEN -180 AND 180),
        accuracy_meters REAL CHECK(accuracy_meters IS NULL OR accuracy_meters >= 0),
        location_captured_at INTEGER NOT NULL,
        created_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        lifecycle_state TEXT NOT NULL DEFAULT 'OPEN'
          CHECK(lifecycle_state IN ('OPEN', 'CANCELLED', 'CLOSED')),
        FOREIGN KEY(owner_user_id)
          REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE RESTRICT
      )
    ''',
    '''
      CREATE TABLE IF NOT EXISTS ${LocalLocationQueueTable.name} (
        location_id TEXT NOT NULL PRIMARY KEY CHECK(length(location_id) = 36),
        local_sos_id TEXT NOT NULL CHECK(length(local_sos_id) = 36),
        sequence_no INTEGER NOT NULL CHECK(sequence_no >= 1),
        latitude REAL NOT NULL CHECK(latitude BETWEEN -90 AND 90),
        longitude REAL NOT NULL CHECK(longitude BETWEEN -180 AND 180),
        accuracy_meters REAL CHECK(accuracy_meters IS NULL OR accuracy_meters >= 0),
        captured_at INTEGER NOT NULL,
        sync_status TEXT NOT NULL DEFAULT 'PENDING' CHECK(sync_status IN ('PENDING', 'UPLOADING', 'ACKNOWLEDGED', 'FAILED')),
        attempt_count INTEGER NOT NULL DEFAULT 0 CHECK(attempt_count >= 0),
        last_attempt_at INTEGER,
        server_acknowledged_at INTEGER,
        last_error_code TEXT CHECK(last_error_code IS NULL OR length(last_error_code) <= 100),
        UNIQUE(local_sos_id, sequence_no),
        FOREIGN KEY(local_sos_id)
          REFERENCES ${LocalSosRequestTable.name}(local_sos_id) ON DELETE RESTRICT
      )
    ''',
    _createLocalEvidenceTableStatement,
    _createLocalEvidenceAttachmentTableStatement,
    '''
      CREATE TABLE IF NOT EXISTS ${SyncQueueTable.name} (
        sync_id TEXT NOT NULL PRIMARY KEY CHECK(length(sync_id) = 36),
        entity_type TEXT NOT NULL
          CHECK(entity_type IN ('SOS_REQUEST', 'EVIDENCE')),
        entity_id TEXT NOT NULL CHECK(length(entity_id) = 36),
        operation TEXT NOT NULL
          CHECK(operation IN ('CREATE', 'UPDATE', 'UPLOAD', 'DELETE')),
        payload_json TEXT CHECK(payload_json IS NULL OR length(payload_json) <= 65536),
        status TEXT NOT NULL DEFAULT 'PENDING'
          CHECK(status IN ('PENDING', 'RETRY_WAIT', 'SYNCING', 'SUCCEEDED', 'FAILED', 'CANCELLED')),
        attempt_count INTEGER NOT NULL DEFAULT 0 CHECK(attempt_count >= 0),
        next_attempt_at INTEGER,
        created_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
        last_attempt_at INTEGER,
        completed_at INTEGER,
        last_error_code TEXT
          CHECK(last_error_code IS NULL OR length(last_error_code) <= 100),
        last_error_message TEXT
          CHECK(last_error_message IS NULL OR length(last_error_message) <= 500)
      )
    ''',
  ];

  static final List<String> _createIndexStatements = [
    'CREATE INDEX IF NOT EXISTS ix_contact_cache_owner_priority '
        'ON ${ContactCacheTable.name}(owner_user_id, priority_order)',
    'CREATE INDEX IF NOT EXISTS ix_safety_circle_cache_owner '
        'ON ${SafetyCircleCacheTable.name}(owner_user_id)',
    'CREATE INDEX IF NOT EXISTS ix_circle_member_cache_circle_status '
        'ON ${SafetyCircleMemberCacheTable.name}(circle_id, status)',
    'CREATE INDEX IF NOT EXISTS ix_sos_shortcut_cache_owner_enabled '
        'ON ${SosShortcutCacheTable.name}(owner_user_id, is_enabled)',
    'CREATE INDEX IF NOT EXISTS ix_checkpoint_cache_expiry '
        'ON ${CheckpointCacheTable.name}(expires_at)',
    'CREATE INDEX IF NOT EXISTS ix_danger_zone_cache_expiry '
        'ON ${DangerZoneCacheTable.name}(expires_at)',
    'CREATE INDEX IF NOT EXISTS ix_route_cache_expiry '
        'ON ${RouteCacheTable.name}(expires_at)',
    'CREATE INDEX IF NOT EXISTS ix_notification_cache_user_created '
        'ON ${NotificationCacheTable.name}(user_id, created_at DESC)',
    'CREATE INDEX IF NOT EXISTS ix_danger_alert_state_owner '
        'ON ${DangerAlertStateTable.name}(owner_user_id)',
    'CREATE INDEX IF NOT EXISTS ix_local_sos_owner_created '
        'ON ${LocalSosRequestTable.name}(owner_user_id, created_at DESC)',
    'CREATE INDEX IF NOT EXISTS ix_location_queue_sos_status_captured '
        'ON ${LocalLocationQueueTable.name}(local_sos_id, sync_status, captured_at)',
    'CREATE INDEX IF NOT EXISTS ix_local_evidence_sos_status '
        'ON ${LocalEvidenceTable.name}(local_sos_id, sync_status)',
    'CREATE INDEX IF NOT EXISTS ix_local_evidence_owner_created '
        'ON ${LocalEvidenceTable.name}(owner_user_id, created_at DESC)',
    'CREATE INDEX IF NOT EXISTS ix_local_evidence_group_sync '
        'ON ${LocalEvidenceTable.name}(evidence_group_id, sync_status)',
    'CREATE INDEX IF NOT EXISTS ix_local_evidence_attachment_evidence '
        'ON ${LocalEvidenceAttachmentTable.name}(local_evidence_id, sort_order)',
    'CREATE INDEX IF NOT EXISTS ix_sync_queue_status_retry_created '
        'ON ${SyncQueueTable.name}(status, next_attempt_at, created_at)',
    'CREATE INDEX IF NOT EXISTS ix_sync_queue_entity '
        'ON ${SyncQueueTable.name}(entity_type, entity_id)',
  ];

  static const _createDangerAlertStateTableStatement =
      '''
    CREATE TABLE IF NOT EXISTS ${DangerAlertStateTable.name} (
      owner_user_id TEXT NOT NULL CHECK(length(owner_user_id) BETWEEN 1 AND 100),
      target_type TEXT NOT NULL
        CHECK(target_type IN ('checkpoint', 'dangerous_route', 'danger_zone')),
      target_id TEXT NOT NULL CHECK(length(target_id) BETWEEN 1 AND 100),
      risk_level TEXT NOT NULL
        CHECK(risk_level IN ('unknown', 'low', 'medium', 'high', 'critical')),
      acknowledged_at INTEGER NOT NULL,
      PRIMARY KEY(owner_user_id, target_type, target_id)
    )
  ''';

  static const _createContactCacheTableStatement =
      '''
    CREATE TABLE IF NOT EXISTS ${ContactCacheTable.name} (
      contact_id TEXT NOT NULL PRIMARY KEY CHECK(length(contact_id) = 36),
      owner_user_id TEXT NOT NULL CHECK(length(owner_user_id) = 36),
      linked_user_id TEXT CHECK(linked_user_id IS NULL OR length(linked_user_id) = 36),
      contact_name TEXT NOT NULL CHECK(length(trim(contact_name)) BETWEEN 1 AND 150),
      phone_number TEXT CHECK(phone_number IS NULL OR length(phone_number) <= 20),
      email TEXT CHECK(email IS NULL OR length(email) <= 254),
      notify_on_sos INTEGER NOT NULL DEFAULT 1 CHECK(notify_on_sos IN (0, 1)),
      sms_enabled INTEGER NOT NULL DEFAULT 0 CHECK(sms_enabled IN (0, 1)),
      call_enabled INTEGER NOT NULL DEFAULT 0 CHECK(call_enabled IN (0, 1)),
      share_location INTEGER NOT NULL DEFAULT 1 CHECK(share_location IN (0, 1)),
      priority_order INTEGER NOT NULL DEFAULT 0 CHECK(priority_order >= 0),
      updated_at INTEGER NOT NULL,
      cache_fetched_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
      FOREIGN KEY(owner_user_id) REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE CASCADE
    )
  ''';

  static const _createContactCacheStateTableStatement =
      '''
    CREATE TABLE IF NOT EXISTS ${ContactCacheStateTable.name} (
      owner_user_id TEXT NOT NULL PRIMARY KEY CHECK(length(owner_user_id) = 36),
      fetched_at INTEGER NOT NULL,
      sms_content TEXT CHECK(length(sms_content) <= 2000),
      settings_updated_at INTEGER,
      pending_sync INTEGER NOT NULL DEFAULT 0 CHECK(pending_sync IN (0, 1)),
      FOREIGN KEY(owner_user_id)
        REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE CASCADE
    )
  ''';

  static const _createLocalEvidenceTableStatement =
      '''
    CREATE TABLE IF NOT EXISTS ${LocalEvidenceTable.name} (
      local_evidence_id TEXT NOT NULL PRIMARY KEY CHECK(length(local_evidence_id) = 36),
      server_evidence_id TEXT CHECK(server_evidence_id IS NULL OR length(server_evidence_id) = 36),
      evidence_group_id TEXT NOT NULL CHECK(length(evidence_group_id) = 36),
      owner_user_id TEXT NOT NULL CHECK(length(owner_user_id) = 36),
      local_sos_id TEXT CHECK(local_sos_id IS NULL OR length(local_sos_id) = 36),
      sos_request_id TEXT CHECK(sos_request_id IS NULL OR length(sos_request_id) = 36),
      operation TEXT NOT NULL CHECK(operation IN ('CACHE', 'CREATE', 'UPDATE')),
      evidence_title TEXT NOT NULL CHECK(length(trim(evidence_title)) BETWEEN 1 AND 150),
      description TEXT CHECK(description IS NULL OR length(description) <= 2000),
      local_file_path TEXT CHECK(local_file_path IS NULL OR length(local_file_path) BETWEEN 1 AND 4096),
      file_url TEXT CHECK(file_url IS NULL OR length(file_url) <= 4096),
      media_type TEXT NOT NULL CHECK(media_type IN ('image', 'video', 'audio', 'document')),
      file_size_bytes INTEGER NOT NULL DEFAULT 0 CHECK(file_size_bytes >= 0),
      captured_at INTEGER,
      version_number INTEGER NOT NULL DEFAULT 1 CHECK(version_number > 0),
      version_status TEXT NOT NULL DEFAULT 'ACTIVE' CHECK(version_status IN ('ACTIVE', 'HIDDEN')),
      source_type TEXT NOT NULL DEFAULT 'MANUAL' CHECK(source_type IN ('MANUAL', 'SOS')),
      sync_status TEXT NOT NULL DEFAULT 'PENDING' CHECK(sync_status IN ('PENDING', 'UPLOADING', 'SYNCED', 'FAILED')),
      last_error TEXT CHECK(last_error IS NULL OR length(last_error) <= 500),
      created_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
      FOREIGN KEY(owner_user_id)
        REFERENCES ${AppUserCacheTable.name}(user_id) ON DELETE CASCADE,
      FOREIGN KEY(local_sos_id)
        REFERENCES ${LocalSosRequestTable.name}(local_sos_id) ON DELETE RESTRICT
    )
  ''';

  static const _createLocalEvidenceAttachmentTableStatement =
      '''
    CREATE TABLE IF NOT EXISTS ${LocalEvidenceAttachmentTable.name} (
      local_attachment_id TEXT NOT NULL PRIMARY KEY CHECK(length(local_attachment_id) = 36),
      local_evidence_id TEXT NOT NULL CHECK(length(local_evidence_id) = 36),
      media_type TEXT NOT NULL CHECK(media_type IN ('image', 'video', 'audio')),
      local_file_path TEXT CHECK(local_file_path IS NULL OR length(local_file_path) BETWEEN 1 AND 4096),
      file_url TEXT CHECK(file_url IS NULL OR length(file_url) <= 4096),
      file_size_bytes INTEGER NOT NULL CHECK(file_size_bytes > 0),
      captured_at INTEGER,
      sort_order INTEGER NOT NULL CHECK(sort_order BETWEEN 1 AND 5),
      created_at INTEGER NOT NULL DEFAULT $_nowEpochMilliseconds,
      UNIQUE(local_evidence_id, sort_order),
      FOREIGN KEY(local_evidence_id)
        REFERENCES ${LocalEvidenceTable.name}(local_evidence_id) ON DELETE CASCADE
    )
  ''';
}
