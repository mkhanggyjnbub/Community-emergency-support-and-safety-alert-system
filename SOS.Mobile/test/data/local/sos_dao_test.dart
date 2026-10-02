import 'package:community_emergency_sos/data/local/dao/sos_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/local/tables/local_tables.dart';
import 'package:community_emergency_sos/models/sos_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const firstUserId = '018f47a0-7b7c-7000-8000-000000000001';
  const secondUserId = '018f47a0-7b7c-7000-8000-000000000002';
  const firstSosId = '018f47a0-7b7c-7000-8000-000000000101';
  const secondSosId = '018f47a0-7b7c-7000-8000-000000000102';
  final testDatabase = LocalDatabase(databaseName: 'sos_dao_test.db');

  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  setUp(() async {
    await testDatabase.close();
    final database = await testDatabase.instance;
    await database.delete(SyncQueueTable.name);
    await database.delete(LocalSosRequestTable.name);
    await database.delete(AppUserCacheTable.name);
    await _insertUser(database, firstUserId);
    await _insertUser(database, secondUserId);
  });

  tearDown(testDatabase.close);

  test('active requests and pending queues are isolated by owner', () async {
    final dao = SosDao(testDatabase);
    await dao.insertSosWithSyncQueue(_sos(firstSosId, firstUserId));
    await dao.insertSosWithSyncQueue(_sos(secondSosId, secondUserId));

    final active = await dao.getActiveRequests(firstUserId);
    final pendingIds = await dao.getReadySosIds(firstUserId);

    expect(active.map((item) => item.ownerUserId), [firstUserId]);
    expect(pendingIds, [firstSosId]);
    expect(await dao.hasRetryablePendingRequests(firstUserId), isTrue);
  });
}

Future<void> _insertUser(Database database, String userId) =>
    database.insert(AppUserCacheTable.name, {
      AppUserCacheTable.userId: userId,
      AppUserCacheTable.fullName: 'Test User',
      AppUserCacheTable.email: '$userId@example.test',
      AppUserCacheTable.userType: 'Customer',
      AppUserCacheTable.sosSettingsUpdatedAt: 1,
      AppUserCacheTable.updatedAt: 1,
    });

SosModel _sos(String id, String ownerUserId) => SosModel(
  id: id,
  ownerUserId: ownerUserId,
  status: SosStatus.open,
  messageSnapshot: 'Help',
  settingsSnapshot: const {},
  latitude: 10,
  longitude: 106,
  locationCapturedAt: DateTime.utc(2026, 10, 2),
  dangerLevel: 'high',
  createdAt: DateTime.utc(2026, 10, 2),
);
