import 'dart:async';

import 'package:community_emergency_sos/data/local/dao/app_user_cache_dao.dart';
import 'package:community_emergency_sos/data/local/dao/contact_dao.dart';
import 'package:community_emergency_sos/data/local/database.dart';
import 'package:community_emergency_sos/data/repositories/cached_contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/contact_settings.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/contact_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT017-08] ViewContacts_BackendCamelCasePayload_MapsModelFields": "[UT415-01] ContactModelFromJson_BackendCamelCasePayload_MapsModelFields",
  "[UT017-13] ViewContacts_AccountSwitch_ClearsOldProviderState": "[UT434-01] Load_AccountSwitch_ClearsOldProviderState",
  "[UT022-09] SettingContact_BackgroundLoadDuringSave_PreservesSavedState": "[UT436-01] SaveLoad_BackgroundLoadDuringSave_PreservesSavedState",
  "[UT022-12] SettingContact_ConflictThenExplicitReload_AllowsResubmission": "[UT436-02] SaveLoad_ConflictThenExplicitReload_AllowsResubmission",
  "[UT022-13] SettingContact_Conflict_DoesNotRetrySilently": "[UT435-01] Save_Conflict_DoesNotRetrySilently"
};


void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  const alice = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000001',
    fullName: 'Alice',
    email: 'alice@example.test',
    contentTemplate: 'Alice SOS',
  );
  const bob = UserModel(
    id: '018f47a0-7b7c-7000-8000-000000000002',
    fullName: 'Bob',
    email: 'bob@example.test',
    userType: 'Supporter',
    contentTemplate: 'Bob SOS',
  );
  final aliceContact = ContactModel(
    contactId: '018f47a0-7b7c-7000-8000-000000000011',
    contactName: 'Alice emergency',
    phoneNumber: '+84901234567',
    notifyOnSos: true,
    priorityOrder: 1,
    updatedAt: DateTime.utc(2026),
  );

  setUpAll(() {
    sqfliteFfiInit();
    databaseFactory = databaseFactoryFfi;
  });

  setUp(() async {
    await LocalDatabase.shared.close();
    final db = await LocalDatabase.shared.instance;
    await db.delete('contact_cache');
    await db.delete('contact_cache_state');
    await db.delete('app_user_cache');
  });

  tearDown(() => LocalDatabase.shared.close());

  // Chức năng UC-4.1; cấp độ Unit. Mục đích: kiểm tra phản hồi Backend dùng camelCase; kết quả mong đợi: model giữ đúng tên, số, cờ SOS và thời gian UTC.
  // Arrange: chuẩn bị phản hồi Backend dùng camelCase; Act: gọi ContactModel.fromJson; Assert: model giữ đúng tên, số, cờ SOS và thời gian UTC.
  test(reportCaseTitle('[UT017-08] ViewContacts_BackendCamelCasePayload_MapsModelFields', reportTitles), () {
    final contact = ContactModel.fromJson({
      'contactId': aliceContact.contactId,
      'contactName': 'Alice emergency',
      'phoneNumber': '+84901234567',
      'email': null,
      'notifyOnSos': true,
      'priorityOrder': 1,
      'updatedAt': '2026-01-01T00:00:00Z',
    });

    expect(contact.contactName, aliceContact.contactName);
    expect(contact.phoneNumber, aliceContact.phoneNumber);
    expect(contact.notifyOnSos, isTrue);
    expect(contact.updatedAt.isUtc, isTrue);
  });

  // Chức năng UC-4.1; cấp độ Integration. Mục đích: kiểm tra SQLite có liên hệ của Alice rồi được thay bằng danh sách rỗng; kết quả mong đợi: Bob không thấy dữ liệu Alice và cache ghi nhận snapshot rỗng.
  // Arrange: chuẩn bị SQLite có liên hệ của Alice rồi được thay bằng danh sách rỗng; Act: gọi replaceForOwner; getByOwner; Assert: Bob không thấy dữ liệu Alice và cache ghi nhận snapshot rỗng.
  test(reportCaseTitle('[UT017-09] ViewContacts_CacheOwnerAndReplacement_IsolatesRows', reportTitles), () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, [aliceContact]);
    expect(
      (await dao.getByOwner(alice.id)).single.contactName,
      'Alice emergency',
    );
    expect(await dao.getByOwner(bob.id), isEmpty);

    await dao.replaceForOwner(alice, []);
    expect(await dao.getByOwner(alice.id), isEmpty);
    expect(await dao.hasSnapshot(alice.id), isTrue);
  });

  // Chức năng UC-4.1; cấp độ Integration. Mục đích: kiểm tra SQLite đã lưu snapshot rỗng của chủ sở hữu; kết quả mong đợi: repository trả danh sách rỗng từ cache.
  // Arrange: chuẩn bị SQLite đã lưu snapshot rỗng của chủ sở hữu; Act: gọi getContacts; Assert: repository trả danh sách rỗng từ cache.
  test(reportCaseTitle('[UT017-10] ViewContacts_PersistedEmptySnapshot_ReturnsEmptyList', reportTitles), () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, []);
    final repository = CachedContactRepository(dao);

    expect(
      await repository.getContacts(alice, isCurrentSession: () => true),
      isEmpty,
    );
  });

  // Chức năng UC-4.1; cấp độ Integration. Business Rule BR-081. Mục đích: kiểm tra SQLite có liên hệ của Alice và Bob chưa có; kết quả mong đợi: chỉ Alice nhận liên hệ, Bob nhận danh sách rỗng.
  // Arrange: chuẩn bị SQLite có liên hệ của Alice và Bob chưa có; Act: gọi getContacts; Assert: chỉ Alice nhận liên hệ, Bob nhận danh sách rỗng.
  test(reportCaseTitle('[UT017-11] ViewContacts_DifferentOwner_CannotReadForeignRows', reportTitles), () async {
    final dao = ContactDao(LocalDatabase.shared);
    await dao.replaceForOwner(alice, [aliceContact]);
    final repository = CachedContactRepository(dao);

    expect(
      (await repository.getContacts(
        alice,
        isCurrentSession: () => true,
      )).single.contactName,
      'Alice emergency',
    );
    expect(
      await repository.getContacts(bob, isCurrentSession: () => true),
      isEmpty,
    );
  });

  // Chức năng UC-4.1; cấp độ Integration. Business Rule BR-081. Mục đích: kiểm tra phiên đăng nhập đổi trong lúc SQLite đang đọc; kết quả mong đợi: repository báo lỗi và không trả dữ liệu cũ.
  // Arrange: chuẩn bị phiên đăng nhập đổi trong lúc SQLite đang đọc; Act: gọi getContacts; Assert: repository báo lỗi và không trả dữ liệu cũ.
  test(reportCaseTitle('[UT017-12] ViewContacts_SessionSwitchDuringRead_RejectsResult', reportTitles), () async {
    final dao = ContactDao(LocalDatabase.shared);
    final repository = CachedContactRepository(dao);
    var current = true;

    final request = repository.getContacts(
      alice,
      isCurrentSession: () => current,
    );
    current = false;

    await expectLater(request, throwsA(isA<Exception>()));
    expect(await dao.getByOwner(alice.id), isEmpty);
  });

  // Chức năng UC-4.1; cấp độ Unit. Business Rule BR-081. Mục đích: kiểm tra provider đã nạp liên hệ Alice rồi chuyển sang Bob; kết quả mong đợi: xóa trạng thái Alice trước khi nạp Bob.
  // Arrange: chuẩn bị provider đã nạp liên hệ Alice rồi chuyển sang Bob; Act: gọi load; Assert: xóa trạng thái Alice trước khi nạp Bob.
  test(reportCaseTitle('[UT017-13] ViewContacts_AccountSwitch_ClearsOldProviderState', reportTitles), () async {
    final session = _SessionFake()..setUser(alice);
    final repository = _ContactRepositoryFake({
      alice.id: [aliceContact],
      bob.id: [],
    });
    final provider = ContactProvider(repository, session);

    await provider.load(alice);
    expect(provider.contacts, hasLength(1));
    session.setUser(bob);
    expect(provider.contacts, isEmpty);
    expect(provider.state, ContactLoadState.loading);
    await provider.load(bob);
    expect(provider.state, ContactLoadState.loaded);
    expect(provider.contacts, isEmpty);
    provider.dispose();
    session.dispose();
  });

  // Chức năng UC-4.2; cấp độ Unit. Mục đích: kiểm tra lưu thiết lập đang chờ và có lượt tải nền; kết quả mong đợi: lượt tải không ghi đè kết quả lưu.
  // Arrange: chuẩn bị lưu thiết lập đang chờ và có lượt tải nền; Act: gọi save; load; Assert: lượt tải không ghi đè kết quả lưu.
  test(reportCaseTitle('[UT022-09] SettingContact_BackgroundLoadDuringSave_PreservesSavedState', reportTitles), () async {
    final session = _SessionFake()..setUser(alice);
    final repository = _BlockingContactRepository(
      ContactSettings([aliceContact], 'SOS', DateTime.utc(2026, 1, 1)),
    );
    final provider = ContactProvider(repository, session);
    addTearDown(provider.dispose);
    addTearDown(session.dispose);

    await provider.load(alice);
    final readsBeforeSave = repository.settingsReads;
    final save = provider.save(const []);
    await repository.saveStarted.future;

    await provider.load(alice);
    expect(repository.settingsReads, readsBeforeSave);

    repository.saved.complete(
      ContactSettings(const [], 'SOS', DateTime.utc(2026, 1, 2)),
    );
    await save;
    expect(provider.contacts, isEmpty);
  });

  // Chức năng UC-4.2; UC-4.4; UC-4.5; UC-4.6; cấp độ Integration. Business Rule BR-081. Mục đích: kiểm tra SQLite của Alice và Bob, thêm sửa xóa liên hệ rồi khởi động lại cache; kết quả mong đợi: giữ ID, tùy chọn, mẫu SMS và cô lập hai tài khoản.
  // Arrange: chuẩn bị SQLite của Alice và Bob, thêm sửa xóa liên hệ rồi khởi động lại cache; Act: gọi save; load; getSettings; Assert: giữ ID, tùy chọn, mẫu SMS và cô lập hai tài khoản.
  test(
    reportCaseTitle('[UT022-10] SettingContact_FirstLocalSaveAndRestart_PreservesOwnerIsolation', reportTitles),
    () async {
      final dao = ContactDao(LocalDatabase.shared);
      final repository = CachedContactRepository(dao);
      final session = _SessionFake()..setUser(alice);
      final provider = ContactProvider(repository, session);
      addTearDown(provider.dispose);
      addTearDown(session.dispose);

      await provider.load(alice);
      expect(provider.state, ContactLoadState.loaded);
      expect(provider.settingsUpdatedAt, isNull);
      await provider.save([
        {
          'contactName': 'Family',
          'phoneNumber': '0901234567',
          'smsEnabled': true,
          'callEnabled': true,
          'shareLocation': true,
          'priorityOrder': 1,
        },
      ]);
      final id = provider.contacts.single.contactId;
      expect(provider.settingsUpdatedAt, isNotNull);
      expect(session.currentUser!.contentTemplate, 'Alice SOS');
      expect(
        (await AppUserCacheDao(
          LocalDatabase.shared,
        ).getById(alice.id))!.contentTemplate,
        'Alice SOS',
      );

      await provider.save([
        {
          'contactId': id,
          'contactName': 'Family edited',
          'phoneNumber': '0912345678',
        },
      ]);
      await LocalDatabase.shared.close();
      await provider.load(alice);
      final saved = provider.contacts.single;
      expect(saved.contactId, id);
      expect(saved.contactName, 'Family edited');
      expect(saved.phoneNumber, '0912345678');
      expect(saved.smsEnabled, isTrue);
      expect(saved.callEnabled, isTrue);
      expect(saved.shareLocation, isTrue);
      session.setUser(bob);
      await provider.load(bob);
      expect(provider.contacts, isEmpty);
      await provider.save([]);
      expect((await dao.getSettings(alice)).smsContent, 'Alice SOS');

      session.setUser(alice);
      await provider.load(alice);
      await provider.save([]);
      await LocalDatabase.shared.close();
      expect(await dao.getByOwner(alice.id), isEmpty);
      expect((await dao.getSettings(bob)).smsContent, 'Bob SOS');
      final db = await LocalDatabase.shared.instance;
      final states = await db.query('contact_cache_state');
      expect(states, hasLength(2));
      expect(states.map((row) => row['pending_sync']), everyElement(0));
    },
  );

  // Chức năng UC-4.2; UC-4.5; UC-4.6; cấp độ Integration. Mục đích: kiểm tra SQLite có phiên bản cũ sau khi sửa liên hệ; kết quả mong đợi: từ chối ghi đè, chặn Bob xóa và cho Alice xóa.
  // Arrange: chuẩn bị SQLite có phiên bản cũ sau khi sửa liên hệ; Act: gọi saveSettings; updateContact; deleteContact; Assert: từ chối ghi đè, chặn Bob xóa và cho Alice xóa.
  test(reportCaseTitle('[UT022-11] SettingContact_StaleRevision_AvoidsOverwritingNewerEdit', reportTitles), () async {
    final repository = CachedContactRepository(
      ContactDao(LocalDatabase.shared),
    );
    final created = await repository.createContact(
      alice,
      'Family',
      '0901234567',
      isCurrentSession: () => true,
    );
    final stale = await repository.getSettings(
      alice,
      isCurrentSession: () => true,
    );
    await repository.updateContact(
      alice,
      created.contactId,
      'Updated',
      '0912345678',
      isCurrentSession: () => true,
    );
    await expectLater(
      repository.saveSettings(alice, {
        'settingsUpdatedAt': stale.settingsUpdatedAt!.toIso8601String(),
        'contacts': [],
      }, isCurrentSession: () => true),
      throwsA(
        isA<AppFailure>().having((e) => e.kind, 'kind', FailureKind.conflict),
      ),
    );
    expect(
      (await repository.getContacts(
        alice,
        isCurrentSession: () => true,
      )).single.contactName,
      'Updated',
    );
    await expectLater(
      repository.deleteContact(
        bob,
        created.contactId,
        isCurrentSession: () => true,
      ),
      throwsA(
        isA<AppFailure>().having((e) => e.kind, 'kind', FailureKind.notFound),
      ),
    );
    await repository.deleteContact(
      alice,
      created.contactId,
      isCurrentSession: () => true,
    );
    expect(
      await repository.getContacts(alice, isCurrentSession: () => true),
      isEmpty,
    );
  });

  // Chức năng UC-4.5; cấp độ Integration. Business Rule BR-090. Mục đích: kiểm tra tên rỗng, số sai định dạng hoặc số trùng trong SQLite; kết quả mong đợi: từ chối từng lượt sửa và giữ nguyên hai liên hệ.
  // Arrange: chuẩn bị tên rỗng, số sai định dạng hoặc số trùng trong SQLite; Act: gọi updateContact; Assert: từ chối từng lượt sửa và giữ nguyên hai liên hệ.
  test(reportCaseTitle('[UT019-05] UpdateContact_InvalidOrDuplicateInput_LeavesOriginalUnchanged', reportTitles), () async {
    final repository = CachedContactRepository(
      ContactDao(LocalDatabase.shared),
    );
    bool sessionIsCurrent() => true;
    final target = await repository.createContact(
      alice,
      'Family',
      '0901234567',
      isCurrentSession: sessionIsCurrent,
    );
    await repository.createContact(
      alice,
      'Neighbor',
      '0912345678',
      isCurrentSession: sessionIsCurrent,
    );
    for (final (name, phone) in [
      ('   ', '0901234567'),
      ('Family', '12345'),
      ('Family', '+84912345678'),
    ]) {
      await expectLater(
        repository.updateContact(
          alice,
          target.contactId,
          name,
          phone,
          isCurrentSession: sessionIsCurrent,
        ),
        throwsA(
          isA<AppFailure>().having(
            (error) => error.kind,
            'kind',
            FailureKind.validation,
          ),
        ),
      );
      final contacts = await repository.getContacts(
        alice,
        isCurrentSession: sessionIsCurrent,
      );
      expect(contacts, hasLength(2));
      final unchanged = contacts.singleWhere(
        (contact) => contact.contactId == target.contactId,
      );
      expect(unchanged.contactName, 'Family');
      expect(unchanged.phoneNumber, target.phoneNumber);
    }
  });

  // Chức năng UC-4.5; cấp độ Integration. Business Rule BR-091. Mục đích: kiểm tra liên hệ SQLite có tùy chọn SMS, gọi, vị trí; kết quả mong đợi: đổi tên/số nhưng giữ ID, thứ tự và tùy chọn.
  // Arrange: chuẩn bị liên hệ SQLite có tùy chọn SMS, gọi, vị trí; Act: gọi updateContact; Assert: đổi tên/số nhưng giữ ID, thứ tự và tùy chọn.
  test(reportCaseTitle('[UT019-06] UpdateContact_ValidEdit_PreservesIdentityAndOptions', reportTitles), () async {
    final dao = ContactDao(LocalDatabase.shared);
    final repository = CachedContactRepository(dao);
    final seeded = ContactModel(
      contactId: aliceContact.contactId,
      contactName: 'Family',
      phoneNumber: '0901234567',
      notifyOnSos: true,
      smsEnabled: false,
      callEnabled: true,
      shareLocation: true,
      priorityOrder: 1,
      updatedAt: DateTime.utc(2026),
    );
    await dao.replaceForOwner(alice, [seeded]);

    final updated = await repository.updateContact(
      alice,
      seeded.contactId,
      '  Updated Family  ',
      '0912345678',
      isCurrentSession: () => true,
    );
    expect(updated.contactName, 'Updated Family');
    expect(updated.phoneNumber, '0912345678');
    expect(updated.contactId, seeded.contactId);
    expect(updated.smsEnabled, seeded.smsEnabled);
    expect(updated.callEnabled, seeded.callEnabled);
    expect(updated.shareLocation, seeded.shareLocation);
    expect(updated.priorityOrder, seeded.priorityOrder);
  });

  // Chức năng UC-4.6; cấp độ Integration. Business Rule BR-092. Mục đích: kiểm tra Alice và Bob trong SQLite; liên hệ thuộc Alice; kết quả mong đợi: Bob không xóa được, Alice xóa được, hai tài khoản vẫn tồn tại.
  // Arrange: chuẩn bị Alice và Bob trong SQLite; liên hệ thuộc Alice; Act: gọi deleteContact; Assert: Bob không xóa được, Alice xóa được, hai tài khoản vẫn tồn tại.
  test(
    reportCaseTitle('[UT020-05] DeleteContact_ForeignOwner_RejectsAndPreservesAccounts', reportTitles),
    () async {
      final dao = ContactDao(LocalDatabase.shared);
      final accounts = AppUserCacheDao(LocalDatabase.shared);
      final repository = CachedContactRepository(dao);
      await accounts.upsert(bob);
      await dao.replaceForOwner(alice, [aliceContact]);

      await expectLater(
        repository.deleteContact(
          bob,
          aliceContact.contactId,
          isCurrentSession: () => true,
        ),
        throwsA(
          isA<AppFailure>().having(
            (error) => error.kind,
            'kind',
            FailureKind.notFound,
          ),
        ),
      );
      expect(
        (await dao.getByOwner(alice.id)).single.contactId,
        aliceContact.contactId,
      );
      await repository.deleteContact(
        alice,
        aliceContact.contactId,
        isCurrentSession: () => true,
      );
      expect(await dao.getByOwner(alice.id), isEmpty);
      expect((await accounts.getById(alice.id))?.id, alice.id);
      expect((await accounts.getById(bob.id))?.id, bob.id);
    },
  );

  // Chức năng UC-4.2; cấp độ Unit. Mục đích: kiểm tra phiên bản lưu cũ gây xung đột; người dùng nạp lại và gửi mới; kết quả mong đợi: lần gửi thứ hai dùng phiên bản mới và lưu bản nháp.
  // Arrange: chuẩn bị phiên bản lưu cũ gây xung đột; người dùng nạp lại và gửi mới; Act: gọi save; load; Assert: lần gửi thứ hai dùng phiên bản mới và lưu bản nháp.
  test(reportCaseTitle('[UT022-12] SettingContact_ConflictThenExplicitReload_AllowsResubmission', reportTitles), () async {
    final firstRevision = DateTime.utc(2026, 1, 1);
    final latestRevision = DateTime.utc(2026, 1, 2);
    final savedRevision = DateTime.utc(2026, 1, 3);
    final session = _SessionFake()..setUser(alice);
    final repository = _ConflictContactRepository(
      initial: ContactSettings([aliceContact], 'old', firstRevision),
      latest: ContactSettings(const [], 'server', latestRevision),
      saved: ContactSettings([aliceContact], 'mine', savedRevision),
    );
    final provider = ContactProvider(repository, session);
    await provider.load(alice);

    final draft = [
      {
        'contactId': aliceContact.contactId,
        'contactName': aliceContact.contactName,
        'phoneNumber': aliceContact.phoneNumber,
        'smsEnabled': true,
        'callEnabled': false,
        'priorityOrder': 0,
      },
    ];
    await expectLater(
      provider.save(draft),
      throwsA(
        isA<AppFailure>().having(
          (error) => error.kind,
          'kind',
          FailureKind.conflict,
        ),
      ),
    );
    expect(repository.submittedRevisions, [firstRevision]);

    repository.useLatestRevision = true;
    await provider.load(alice);
    await provider.save([
      {...draft.single, 'contactId': null},
    ]);

    expect(repository.submittedRevisions, [firstRevision, latestRevision]);
    expect(repository.submittedBodies.last['contacts'], [
      {
        'contactId': null,
        'contactName': aliceContact.contactName,
        'phoneNumber': aliceContact.phoneNumber,
        'smsEnabled': true,
        'callEnabled': false,
        'priorityOrder': 0,
      },
    ]);
    expect(provider.settingsUpdatedAt, savedRevision);
    provider.dispose();
    session.dispose();
  });

  // Chức năng UC-4.2; cấp độ Unit. Mục đích: kiểm tra repository trả lỗi xung đột khi lưu; kết quả mong đợi: provider chỉ gửi một lần và chuyển tiếp lỗi.
  // Arrange: chuẩn bị repository trả lỗi xung đột khi lưu; Act: gọi save; Assert: provider chỉ gửi một lần và chuyển tiếp lỗi.
  test(reportCaseTitle('[UT022-13] SettingContact_Conflict_DoesNotRetrySilently', reportTitles), () async {
    final revision = DateTime.utc(2026, 1, 1);
    final session = _SessionFake()..setUser(alice);
    final repository = _ConflictContactRepository(
      initial: ContactSettings([aliceContact], 'old', revision),
      latest: ContactSettings([aliceContact], 'server', revision),
      saved: ContactSettings([aliceContact], 'mine', revision),
    );
    final provider = ContactProvider(repository, session);
    await provider.load(alice);

    await expectLater(
      provider.save(const []),
      throwsA(
        isA<AppFailure>().having(
          (error) => error.kind,
          'kind',
          FailureKind.conflict,
        ),
      ),
    );
    expect(repository.submittedRevisions, [revision]);
    provider.dispose();
    session.dispose();
  });
}

class _SessionFake extends SessionProvider {
  _SessionFake() : super(LocalSessionRepository());

  void setUser(UserModel? user) {
    currentUser = user;
    state = user == null
        ? SessionState.unauthenticated
        : SessionState.authenticated;
    notifyListeners();
  }
}

class _ContactRepositoryFake implements ContactRepository {
  _ContactRepositoryFake(this.result);

  final Map<String, List<ContactModel>> result;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => result[user.id] ?? [];
}

class _BlockingContactRepository
    implements ContactRepository, ContactSettingsRepository {
  _BlockingContactRepository(this.initial);

  final ContactSettings initial;
  final saveStarted = Completer<void>();
  final saved = Completer<ContactSettings>();
  var settingsReads = 0;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => initial.contacts;

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async {
    settingsReads++;
    return initial;
  }

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    saveStarted.complete();
    return saved.future;
  }
}

class _ConflictContactRepository
    implements ContactRepository, ContactSettingsRepository {
  _ConflictContactRepository({
    required this.initial,
    required this.latest,
    required this.saved,
  });

  final ContactSettings initial;
  final ContactSettings latest;
  final ContactSettings saved;
  final List<DateTime> submittedRevisions = [];
  final List<Map<String, dynamic>> submittedBodies = [];
  bool useLatestRevision = false;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => initial.contacts;

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => useLatestRevision ? latest : initial;

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    submittedBodies.add(body);
    submittedRevisions.add(DateTime.parse(body['settingsUpdatedAt'] as String));
    if (submittedRevisions.length == 1) {
      throw const AppFailure(FailureKind.conflict, 'Conflict');
    }
    return saved;
  }
}
