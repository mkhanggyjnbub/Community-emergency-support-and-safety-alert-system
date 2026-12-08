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

  // Chức năng UC-6.1; UC-6.2; cấp độ Integration. Mục đích: kiểm tra SQLite trống, chủ sở hữu lưu một slot y tế và ba slot rỗng; kết quả mong đợi: đọc lại đúng bốn slot cùng loại và tùy chọn.
  // Arrange: chuẩn bị SQLite trống, chủ sở hữu lưu một slot y tế và ba slot rỗng; Act: gọi SosShortcutDao.replaceForOwner; getByOwner; Assert: đọc lại đúng bốn slot cùng loại và tùy chọn.
  test(
    '[UT149-06] ViewSOSShortcuts_PersistedFourSlots_RestoresOwnerConfiguration',
    () async {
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
    },
  );

  // Chức năng UC-6.2; cấp độ Integration. Mục đích: kiểm tra SQLite lưu bố cục bốn slot rỗng; kết quả mong đợi: đọc lại bốn slot rỗng thay vì cấu hình mặc định.
  // Arrange: chuẩn bị SQLite lưu bố cục bốn slot rỗng; Act: gọi SosShortcutDao.replaceForOwner; getByOwner; Assert: đọc lại bốn slot rỗng thay vì cấu hình mặc định.
  test(
    '[UT149-07] ViewSOSShortcuts_ExplicitEmptyLayout_DoesNotRestoreDefaults',
    () async {
      final dao = SosShortcutDao(localDatabase);

      await dao.replaceForOwner(owner, const [null, null, null, null]);
      final restored = await dao.getByOwner(owner.id);

      expect(restored, isNotNull);
      expect(restored, everyElement(isNull));
    },
  );

  // Chức năng UC-6.2; cấp độ Integration. Mục đích: không để hai tài khoản đọc chung cấu hình shortcut trong SQLite.
  // Arrange: hai chủ sở hữu lưu hai loại slot khác nhau; Act: đọc lần lượt theo owner ID; Assert: mỗi người chỉ thấy slot của mình.
  test('[UT149-08] ViewSOSShortcuts_TwoOwners_RestoresOnlyOwnSlots', () async {
    final dao = SosShortcutDao(localDatabase);
    const other = UserModel(
      id: '018f47a0-7b7c-7000-8000-000000000002',
      fullName: 'Other Owner',
      email: 'other-shortcut@example.test',
    );
    const medical = SosShortcutItem(
      name: 'Medical',
      type: SosShortcutType.medical,
    );
    const fire = SosShortcutItem(name: 'Fire', type: SosShortcutType.fire);

    await dao.replaceForOwner(owner, const [medical, null, null, null]);
    await dao.replaceForOwner(other, const [null, fire, null, null]);
    final ownSlots = await dao.getByOwner(owner.id);
    final otherSlots = await dao.getByOwner(other.id);

    expect(ownSlots, hasLength(4));
    expect(ownSlots![0]?.name, 'Medical');
    expect(ownSlots[1], isNull);
    expect(otherSlots, hasLength(4));
    expect(otherSlots![0], isNull);
    expect(otherSlots[1]?.name, 'Fire');
  });
}
