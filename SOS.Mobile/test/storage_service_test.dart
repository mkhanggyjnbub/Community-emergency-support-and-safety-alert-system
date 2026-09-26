import 'package:community_emergency_sos/constants/storage_constants.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/local/tables/local_tables.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/services/storage_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const userId = '018f47a0-7b7c-7000-8000-000000000001';

  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  setUp(() async {
    SharedPreferences.setMockInitialValues({});
    await LocalDatabase.shared.close();
    final database = await LocalDatabase.shared.instance;
    await database.delete(AppUserCacheTable.name);
  });

  tearDown(() => LocalDatabase.shared.close());

  test(
    'migrates a legacy profile with default SOS settings into SQLite',
    () async {
      SharedPreferences.setMockInitialValues({
        StorageConstants.currentUserIdKey: userId,
        StorageConstants.currentUserFullNameKey: 'Test User',
      });
      final service = StorageService();

      final user = await service.readCurrentUser();

      expect(user?.contentTemplate, StorageConstants.defaultSosMessage);
      expect(user?.countdownSeconds, 5);
      final database = await LocalDatabase.shared.instance;
      expect(await database.query(AppUserCacheTable.name), hasLength(1));
    },
  );

  test('saves and normalizes the custom SOS message in SQLite', () async {
    final service = StorageService();
    await service.writeCurrentUser(
      const UserModel(
        id: userId,
        fullName: 'Test User',
        email: 'test@example.com',
      ),
    );

    await service.updateCurrentUserSosMessage(
      '  Tôi bị tai nạn, hãy giúp tôi  ',
    );

    final user = await service.readCurrentUser();
    final database = await LocalDatabase.shared.instance;
    final cachedRow = (await database.query(AppUserCacheTable.name)).single;
    expect(user?.contentTemplate, 'Tôi bị tai nạn, hãy giúp tôi');
    expect(user?.sosSettingsUpdatedAt, isNotNull);
    expect(
      cachedRow[AppUserCacheTable.contentTemplate],
      'Tôi bị tai nạn, hãy giúp tôi',
    );
  });

  test('removes legacy profile preferences after SQLite migration', () async {
    SharedPreferences.setMockInitialValues({
      StorageConstants.currentUserIdKey: userId,
      StorageConstants.currentUserFullNameKey: 'Test User',
      StorageConstants.sosMessageKey: 'Tin nhắn SOS cũ',
    });
    final service = StorageService();

    final user = await service.readCurrentUser();
    final preferences = await SharedPreferences.getInstance();

    expect(user?.contentTemplate, 'Tin nhắn SOS cũ');
    expect(preferences.containsKey(StorageConstants.sosMessageKey), isFalse);
    expect(
      preferences.containsKey(StorageConstants.currentUserFullNameKey),
      isFalse,
    );
    expect(preferences.getString(StorageConstants.currentUserIdKey), userId);
  });
}
