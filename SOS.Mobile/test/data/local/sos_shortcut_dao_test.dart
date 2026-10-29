import 'package:community_emergency_sos/data/local/dao/sos_shortcut_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/models/sos_shortcut_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  late LocalDatabase localDatabase;
  const owner = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000001',
    fullName: 'Shortcut Owner',
    email: 'shortcut@example.test',
  );

  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  setUp(() async {
    localDatabase = LocalDatabase(
      databaseName: 'sos_shortcut_${DateTime.now().microsecondsSinceEpoch}.db',
    );
    await localDatabase.instance;
  });

  tearDown(() => localDatabase.close());

  test('replaces and restores four shortcut slots for one owner', () async {
    final dao = SosShortcutDao(localDatabase);
    const medical = SosShortcutItem(
      name: 'Call y tế',
      type: SosShortcutType.medical,
      notifyContacts: true,
      notifySafetyCircle: true,
      useContactSettings: false,
      autoRecordEvidence: true,
    );

    await dao.replaceForOwner(owner, const [medical, null, null, null]);
    final restored = await dao.getByOwner(owner.id);

    expect(restored, isNotNull);
    expect(restored, hasLength(4));
    expect(restored![0]?.name, 'Call y tế');
    expect(restored[0]?.type, SosShortcutType.medical);
    expect(restored[0]?.notifyContacts, isTrue);
    expect(restored[0]?.notifySafetyCircle, isTrue);
    expect(restored[0]?.useContactSettings, isFalse);
    expect(restored[0]?.autoRecordEvidence, isTrue);
    expect(restored.skip(1), everyElement(isNull));
  });

  test(
    'keeps an intentionally empty layout instead of restoring defaults',
    () async {
      final dao = SosShortcutDao(localDatabase);

      await dao.replaceForOwner(owner, const [null, null, null, null]);
      final restored = await dao.getByOwner(owner.id);

      expect(restored, isNotNull);
      expect(restored, everyElement(isNull));
    },
  );
}
