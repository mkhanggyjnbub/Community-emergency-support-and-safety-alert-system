import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/data/repositories/sos_shortcut_repository.dart';
import 'package:community_emergency_sos/models/sos_shortcut_model.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/presentation/screens/sos/sos_shortcut_management_screen.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

const _medical = SosShortcutItem(
  name: 'First aid',
  type: SosShortcutType.medical,
);
const _family = SosShortcutItem(
  name: 'Call family',
  type: SosShortcutType.family,
);

void main() {
  // Chức năng UC-6.2; cấp độ Widget. Mục đích: kiểm tra màn hình có hai slot dùng và hai slot trống; kết quả mong đợi: hiển thị đúng 2/4, tên slot và nút thêm; chưa lưu.
  // Arrange: chuẩn bị màn hình có hai slot dùng và hai slot trống; Act: gọi SosShortcutManagementScreen.build; Assert: hiển thị đúng 2/4, tên slot và nút thêm; chưa lưu.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-06.02-01 (tác động thấp).
    '[UT149-01] ViewSOSShortcuts_OccupiedAndEmptySlots_RendersFourSlots',
    (tester) async {
      final storage = _ShortcutStorage();
      await _open(tester, storage, const [_medical, null, _family]);

      expect(find.text('2/4 slots in use'), findsOneWidget);
      expect(find.text(_medical.name), findsOneWidget);
      expect(find.text(_family.name), findsOneWidget);
      expect(find.byKey(const ValueKey('add-shortcut-slot-1')), findsOneWidget);
      expect(find.byKey(const ValueKey('add-shortcut-slot-3')), findsOneWidget);
      expect(storage.saved, isEmpty);
    },
  );

  // Chức năng UC-6.1; cấp độ Widget. Mục đích: kiểm tra slot thứ hai trống, tên rỗng rồi tên hợp lệ và loại fire; kết quả mong đợi: chặn tên rỗng và chỉ lưu slot hợp lệ vào đúng vị trí.
  // Arrange: chuẩn bị slot thứ hai trống, tên rỗng rồi tên hợp lệ và loại fire; Act: gọi SosShortcutManagementScreen._saveShortcut; _finish; Assert: chặn tên rỗng và chỉ lưu slot hợp lệ vào đúng vị trí.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-06.01-01.
    '[UT149-02] CreateSOSShortcut_InvalidThenValidName_SavesSelectedSlot',
    (tester) async {
      final storage = _ShortcutStorage();
      await _open(tester, storage, const [_medical]);
      await _tap(tester, find.byKey(const ValueKey('add-shortcut-slot-1')));

      final name = find.byKey(const ValueKey('shortcut-name-field'));
      await tester.enterText(name, '   ');
      await _tap(tester, find.widgetWithText(FilledButton, 'Create shortcut'));
      await tester.ensureVisible(name);
      expect(find.text('Shortcut name is required.'), findsOneWidget);
      expect(storage.saved, isEmpty);

      await tester.enterText(name, '  Fire exit  ');
      await _tap(tester, find.byKey(const ValueKey('shortcut-type-fire')));
      await _tap(tester, find.widgetWithText(FilledButton, 'Create shortcut'));
      await _saveSlots(tester);

      expect(storage.ownerId, 'shortcut-owner');
      expect(storage.saved, hasLength(4));
      expect(storage.saved.first, same(_medical));
      expect(storage.saved[1]?.name, 'Fire exit');
      expect(storage.saved[1]?.type, SosShortcutType.fire);
      expect(storage.saved.skip(2), everyElement(isNull));
    },
  );

  // Chức năng UC-6.4; cấp độ Widget. Mục đích: kiểm tra slot y tế có cấu hình và slot gia đình khác; kết quả mong đợi: đổi tên slot y tế nhưng giữ loại, tùy chọn và slot khác.
  // Arrange: chuẩn bị slot y tế có cấu hình và slot gia đình khác; Act: gọi SosShortcutManagementScreen._saveShortcut; _finish; Assert: đổi tên slot y tế nhưng giữ loại, tùy chọn và slot khác.
  testWidgets(
    // Thiết kế nghiệm thu: UTD-06.04-01.
    '[UT149-03] UpdateSOSShortcut_ExistingSlot_PreservesTypeAndOptions',
    (tester) async {
      final storage = _ShortcutStorage();
      await _open(tester, storage, const [_medical, null, _family]);
      await _tap(tester, find.byKey(const ValueKey('replace-shortcut-0')));

      final name = find.byKey(const ValueKey('shortcut-name-field'));
      expect(
        tester.widget<TextFormField>(name).controller?.text,
        _medical.name,
      );
      await tester.enterText(name, 'Medical assistance');
      await _tap(tester, find.widgetWithText(FilledButton, 'Save changes'));
      await _saveSlots(tester);

      expect(storage.saved[0]?.name, 'Medical assistance');
      expect(storage.saved[0]?.type, SosShortcutType.medical);
      expect(storage.saved[0]?.useContactSettings, _medical.useContactSettings);
      expect(storage.saved[2], same(_family));
    },
  );

  // Chức năng UC-6.3; cấp độ Widget. Mục đích: kiểm tra hai slot có dữ liệu; kết quả mong đợi: sau xóa và lưu chỉ slot được chọn rỗng.
  // Arrange: chuẩn bị hai slot có dữ liệu; Act: gọi SosShortcutManagementScreen._deleteSlot; _finish; Assert: sau xóa và lưu chỉ slot được chọn rỗng.
  // Thiết kế nghiệm thu: UTD-06.03-01.
  testWidgets('[UT149-04] DeleteSOSShortcut_SelectedSlot_PreservesOtherSlots', (
    tester,
  ) async {
    final storage = _ShortcutStorage();
    await _open(tester, storage, const [_medical, null, _family]);
    await _tap(tester, find.byKey(const ValueKey('delete-shortcut-0')));

    expect(find.text('1/4 slots in use'), findsOneWidget);
    await _saveSlots(tester);
    expect(storage.saved, [null, null, _family, null]);
  });

  // Chức năng UC-6.3; cấp độ Widget. Mục đích: kiểm tra đã xóa một slot trong bản nháp nhưng lưu thất bại; kết quả mong đợi: giữ bản nháp, báo lỗi và lưu được khi thử lại.
  // Arrange: chuẩn bị đã xóa một slot trong bản nháp nhưng lưu thất bại; Act: gọi SosShortcutManagementScreen._deleteSlot; _finish; Assert: giữ bản nháp, báo lỗi và lưu được khi thử lại.
  // Thiết kế nghiệm thu: UTD-06.03-02.
  testWidgets('[UT149-05] DeleteSOSShortcut_SaveFailure_KeepsDraftForRetry', (
    tester,
  ) async {
    final storage = _ShortcutStorage()..failSave = true;
    await _open(tester, storage, const [_medical, _family]);
    await _tap(tester, find.byKey(const ValueKey('delete-shortcut-0')));
    await _saveSlots(tester);

    expect(find.text('1/4 slots in use'), findsOneWidget);
    expect(
      find.text('Unable to save shortcuts on this device. Please try again.'),
      findsOneWidget,
    );
    expect(storage.saved, isEmpty);

    storage.failSave = false;
    await _saveSlots(tester);
    expect(storage.saved, [null, _family, null, null]);
    expect(find.byType(SosShortcutManagementScreen), findsNothing);
  });
}

Future<void> _open(
  WidgetTester tester,
  _ShortcutStorage storage,
  List<SosShortcutItem?> shortcuts,
) async {
  await tester.binding.setSurfaceSize(const Size(540, 1400));
  addTearDown(() => tester.binding.setSurfaceSize(null));
  final provider = SosProvider(
    _CurrentUserRepository(),
    LocationService(),
    null,
    null,
    null,
    storage,
  );
  addTearDown(provider.dispose);

  await tester.pumpWidget(
    ChangeNotifierProvider.value(
      value: provider,
      child: MaterialApp(
        home: Builder(
          builder: (context) => Scaffold(
            body: TextButton(
              onPressed: () => Navigator.of(context).push<void>(
                MaterialPageRoute(
                  builder: (_) =>
                      SosShortcutManagementScreen(initialShortcuts: shortcuts),
                ),
              ),
              child: const Text('Open shortcuts'),
            ),
          ),
        ),
      ),
    ),
  );
  await _tap(tester, find.text('Open shortcuts'));
}

Future<void> _saveSlots(WidgetTester tester) =>
    _tap(tester, find.byKey(const ValueKey('save-shortcut-slots')));

Future<void> _tap(WidgetTester tester, Finder target) async {
  if (target.evaluate().isEmpty) {
    await tester.scrollUntilVisible(
      target,
      200,
      scrollable: find.byType(Scrollable).first,
    );
  }
  await tester.ensureVisible(target);
  await tester.pumpAndSettle();
  await tester.tap(target);
  await tester.pumpAndSettle();
}

class _CurrentUserRepository implements SosRepository {
  @override
  Future<UserModel?> getCurrentUser() async => const UserModel(
    id: 'shortcut-owner',
    fullName: 'Test User',
    email: 'shortcut-owner@example.com',
  );

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

class _ShortcutStorage implements SosShortcutRepository {
  bool failSave = false;
  String? ownerId;
  List<SosShortcutItem?> saved = const [];

  @override
  Future<List<SosShortcutItem?>?> getByOwner(String ownerUserId) async =>
      ownerUserId == ownerId ? saved : null;

  @override
  Future<void> saveForOwner(
    UserModel owner,
    List<SosShortcutItem?> shortcuts,
  ) async {
    if (failSave) throw StateError('Storage unavailable');
    ownerId = owner.id;
    saved = List.of(shortcuts);
  }
}
