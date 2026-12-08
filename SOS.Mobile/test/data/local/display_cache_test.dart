import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/local/database_schema.dart';
import 'package:community_emergency_sos/data/local/dao/app_user_cache_dao.dart';
import 'package:community_emergency_sos/data/local/dao/safety_circle_cache_dao.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/models/safety_circle_model.dart';
import '../../unit_case_titles.dart';

const reportTitles = {
  "profile display fields survive SQLite reload without altering SOS settings": "[UT388-03] LocalCacheAndMigration_ProfileDisplayFieldsSurviveSQLiteReloadWithoutAlteringSOSSettings_ProfileDisplayFieldsSurviveSQLiteReloadWithoutAlteringSOSSettings",
  "snapshot upsert replaces complete list and isolates viewer accounts": "[UT388-04] LocalCacheAndMigration_SnapshotUpsertReplacesCompleteListAndIsolatesViewerAccounts_SnapshotUpsertReplacesCompleteListAndIsolatesViewerAccounts",
  "invalidated in-flight snapshot cannot repopulate disk": "[UT388-02] LocalCacheAndMigration_InvalidatedInFlightSnapshotCannotRepopulateDisk_InvalidatedInFlightSnapshotCannotRepopulateDisk",
  "expired or corrupt snapshot is removed instead of becoming an empty success": "[UT388-01] LocalCacheAndMigration_ExpiredOrCorruptSnapshotIsRemovedInsteadOfBecomingAnEmptySuccess_ExpiredOrCorruptSnapshotIsRemovedInsteadOfBecomingAnEmptySuccess",
  "v15 upgrade preserves local profile and adds cache storage": "[UT388-05] LocalCacheAndMigration_LocalProfileAndAddsCacheStorage_PreservesLocalProfileAndAddsCacheStorage"
};


const owner = '018f47a0-7b7c-7000-8000-000000000001';
const other = '018f47a0-7b7c-7000-8000-000000000002';
const user = UserModel(
  id: owner,
  fullName: 'Owner',
  email: 'owner@example.test',
  supportPoints: 12,
  gender: 'female',
  dateOfBirth: '2000-01-01',
  address: 'Test address',
  contentTemplate: 'SOS local settings',
  notifySafetyCircle: true,
);
const own = OwnSafetyCircle(
  id: 'circle',
  name: 'Circle',
  owner: CirclePerson(id: owner, name: 'Owner'),
  connectionCode: 'code',
  members: [],
);
void main() {
  late LocalDatabase database;
  late SafetyCircleCacheDao circles;
  late AppUserCacheDao users;
  var serial = 0;
  setUp(() async {
    serial++;
    database = LocalDatabase(databaseName: 'display_cache_$serial.db');
    circles = SafetyCircleCacheDao(database);
    users = AppUserCacheDao(database);
    await users.upsert(user);
  });
  tearDown(() => database.close());

  test(
    reportCaseTitle('profile display fields survive SQLite reload without altering SOS settings', reportTitles),
    () async {
      final restored = (await users.getById(owner))!;
      expect(restored.supportPoints, 12);
      expect(restored.gender, 'female');
      expect(restored.dateOfBirth, '2000-01-01');
      expect(restored.address, 'Test address');
      expect(restored.contentTemplate, 'SOS local settings');
      expect(restored.notifySafetyCircle, true);
    },
  );

  test(
    reportCaseTitle('snapshot upsert replaces complete list and isolates viewer accounts', reportTitles),
    () async {
      final first = SafetyCircleSnapshot(own, const [
        SafetyCircleMembership(
          id: 'other',
          name: 'Other',
          ownerName: 'Other owner',
          status: 'accepted',
          consent: true,
          members: [],
        ),
      ], DateTime.now());
      await circles.write(owner, first, () => true);
      expect((await circles.read(owner))!.memberships.length, 1);
      expect(await circles.read(other), null);
      await circles.write(
        owner,
        SafetyCircleSnapshot(own, [], DateTime.now()),
        () => true,
      );
      expect((await circles.read(owner))!.memberships, isEmpty);
      final db = await database.instance;
      final rows = await db.query('safety_circle_snapshot_cache');
      expect(rows.length, 1);
      expect(
        rows.single['snapshot_json'].toString(),
        isNot(contains('latitude')),
      );
      expect(
        rows.single['snapshot_json'].toString(),
        isNot(contains('accessToken')),
      );
      await circles.delete(owner);
      expect(await circles.read(owner), null);
      expect(
        (await users.getById(owner))!.contentTemplate,
        'SOS local settings',
      );
    },
  );

  test(reportCaseTitle('invalidated in-flight snapshot cannot repopulate disk', reportTitles), () async {
    await circles.write(
      owner,
      SafetyCircleSnapshot(own, [], DateTime.now()),
      () => false,
    );
    expect(await circles.read(owner), null);
  });

  test(
    reportCaseTitle('expired or corrupt snapshot is removed instead of becoming an empty success', reportTitles),
    () async {
      final db = await database.instance;
      await db.insert('safety_circle_snapshot_cache', {
        'viewer_user_id': owner,
        'snapshot_json': '{broken',
        'fetched_at': DateTime.now().millisecondsSinceEpoch,
      });
      expect(await circles.read(owner), null);
      await db.insert('safety_circle_snapshot_cache', {
        'viewer_user_id': owner,
        'snapshot_json': '{}',
        'fetched_at': DateTime.now()
            .subtract(const Duration(days: 8))
            .millisecondsSinceEpoch,
      });
      expect(await circles.read(owner), null);
      expect(await db.query('safety_circle_snapshot_cache'), isEmpty);
    },
  );

  test(reportCaseTitle('v15 upgrade preserves local profile and adds cache storage', reportTitles), () async {
    final db = await database.instance;
    await db.execute('DROP TABLE safety_circle_snapshot_cache');
    for (final column in [
      'support_points',
      'gender',
      'date_of_birth',
      'address',
    ]) {
      await db.execute('ALTER TABLE app_user_cache DROP COLUMN $column');
    }
    await LocalDatabaseSchema.migrate(db, 15, 16);
    await LocalDatabaseSchema.migrate(db, 15, 16);
    expect((await users.getById(owner))!.contentTemplate, 'SOS local settings');
    await circles.write(
      owner,
      SafetyCircleSnapshot(own, [], DateTime.now()),
      () => true,
    );
    expect((await circles.read(owner))!.own.id, 'circle');
  });
}
