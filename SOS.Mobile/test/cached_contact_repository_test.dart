import 'package:community_emergency_sos/data/local/dao/contact_dao.dart';
import 'package:community_emergency_sos/data/repositories/cached_contact_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/contact_settings.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT065-01] SettingContact_MatchingRevision_NormalizesAndSaves": "[UT065-01] SaveSettings_MatchingRevision_NormalizesAndSaves",
  "[UT065-02] SettingContact_StaleRevision_RejectsWithoutCommit": "[UT065-02] SaveSettings_StaleRevision_RejectsWithoutCommit",
  "[UT065-06] SettingContact_OwnerSwitch_SeparatesLocalSettings": "[UT402-01] GetSettings_OwnerSwitch_SeparatesLocalSettings",
  "[UT065-07] SettingContact_SessionChangesDuringRead_RejectsPrivateResult": "[UT402-02] GetSettings_SessionChangesDuringRead_RejectsPrivateResult",
  "[UT065-03] SettingContact_DuplicateContactIds_RejectsMutation": "[UT065-03] SaveSettings_DuplicateContactIds_RejectsMutation",
  "[UT065-04] SettingContact_StaleContactId_RejectsMutation": "[UT065-04] SaveSettings_StaleContactId_RejectsMutation",
  "[UT065-05] SettingContact_SmsAtMaximumLength_AcceptsValue": "[UT065-05] SaveSettings_SmsAtMaximumLength_AcceptsValue",
  "[UT066-01] AddContact_ValidTrimmedInput_CreatesContact": "[UT066-01] CreateContact_ValidTrimmedInput_CreatesContact",
  "[UT066-02] AddContact_EmptyName_RejectsInput": "[UT066-02] CreateContact_EmptyName_RejectsInput",
  "[UT066-03] AddContact_InvalidPhone_RejectsInput": "[UT066-03] CreateContact_InvalidPhone_RejectsInput",
  "[UT066-04] AddContact_DuplicatePhone_RejectsInput": "[UT066-04] CreateContact_DuplicatePhone_RejectsInput",
  "[UT066-05] AddContact_NameAtMaximumLength_AcceptsValue": "[UT066-05] CreateContact_NameAtMaximumLength_AcceptsValue"
};


void main() {
  const user = UserModel(
    id: 'user-1',
    fullName: 'Mobile User',
    email: 'mobile@example.test',
  );
  final revision = DateTime.utc(2026, 10, 28);

  setUpAll(() {
    registerFallbackValue(user);
    registerFallbackValue(_identitySettings);
    registerFallbackValue(_currentSessionFallback);
    registerFallbackValue(const ContactSettings([], '', null));
  });

  // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra phiên bản thiết lập khớp và liên hệ hợp lệ; kết quả mong đợi: chuẩn hóa tên và lưu thiết lập mới.
  // Arrange: chuẩn bị phiên bản thiết lập khớp và liên hệ hợp lệ; Act: gọi saveSettings; Assert: chuẩn hóa tên và lưu thiết lập mới.
  test(
    reportCaseTitle('[UT065-01] SettingContact_MatchingRevision_NormalizesAndSaves', reportTitles),
    () async {
      final current = ContactSettings([_contact()], 'Old message', revision);
      final harness = _Harness(current);

      final saved = await harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': [
          {
            'contactId': 'contact-1',
            'contactName': ' Family ',
            'phoneNumber': '0901234567',
            'smsEnabled': true,
            'callEnabled': true,
            'shareLocation': true,
            'priorityOrder': 1,
          },
        ],
        'smsContent': 'Updated message',
      }, isCurrentSession: () => true);

      expect(saved.contacts.single.contactName, 'Family');
      expect(saved.contacts.single.callEnabled, isTrue);
      expect(saved.smsContent, 'Updated message');
    },
  );

  // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra phiên bản yêu cầu cũ hơn dữ liệu hiện tại; kết quả mong đợi: báo xung đột và không ghi thay đổi.
  // Arrange: chuẩn bị phiên bản yêu cầu cũ hơn dữ liệu hiện tại; Act: gọi saveSettings; Assert: báo xung đột và không ghi thay đổi.
  test(
    reportCaseTitle('[UT065-02] SettingContact_StaleRevision_RejectsWithoutCommit', reportTitles),
    () async {
      final current = ContactSettings([_contact()], 'Old message', revision);
      final harness = _Harness(current);

      await expectLater(
        harness.repository.saveSettings(user, {
          'settingsUpdatedAt': DateTime.utc(2026, 10, 27).toIso8601String(),
          'contacts': const [],
        }, isCurrentSession: () => true),
        throwsA(
          isA<AppFailure>()
              .having((error) => error.kind, 'kind', FailureKind.conflict)
              .having(
                (error) => error.message,
                'message',
                'Settings have changed. Please reload before saving.',
              ),
        ),
      );
      expect(harness.committed, isFalse);
    },
  );

  // Chức năng UC-4.2 Setting Contact. Business Rule BR-081. Mục đích: kiểm tra hai người dùng có thiết lập khác nhau; kết quả mong đợi: mỗi người chỉ nhận dữ liệu của mình.
  // Arrange: chuẩn bị hai người dùng có thiết lập khác nhau; Act: gọi getSettings; Assert: mỗi người chỉ nhận dữ liệu của mình.
  test(reportCaseTitle('[UT065-06] SettingContact_OwnerSwitch_SeparatesLocalSettings', reportTitles), () async {
    final dao = _ContactDaoMock();
    final other = UserModel(
      id: 'user-2',
      fullName: 'Other User',
      email: 'other@example.test',
    );
    final owned = ContactSettings([_contact()], 'Mine', revision);
    final empty = ContactSettings(const [], '', null);
    when(() => dao.getSettings(user)).thenAnswer((_) async => owned);
    when(() => dao.getSettings(other)).thenAnswer((_) async => empty);
    final repository = CachedContactRepository(dao);

    expect(
      await repository.getSettings(user, isCurrentSession: () => true),
      same(owned),
    );
    expect(
      await repository.getSettings(other, isCurrentSession: () => true),
      same(empty),
    );
    verify(() => dao.getSettings(user)).called(1);
    verify(() => dao.getSettings(other)).called(1);
    verifyNoMoreInteractions(dao);
  });

  // Chức năng UC-4.2 Setting Contact. Business Rule BR-081. Mục đích: kiểm tra phiên đăng nhập thay đổi trong lúc đọc dữ liệu; kết quả mong đợi: báo chưa xác thực và không trả dữ liệu riêng tư.
  // Arrange: chuẩn bị phiên đăng nhập thay đổi trong lúc đọc dữ liệu; Act: gọi getSettings; Assert: báo chưa xác thực và không trả dữ liệu riêng tư.
  test(
    reportCaseTitle('[UT065-07] SettingContact_SessionChangesDuringRead_RejectsPrivateResult', reportTitles),
    () async {
      final dao = _ContactDaoMock();
      var current = true;
      when(() => dao.getSettings(user)).thenAnswer((_) async {
        current = false;
        return ContactSettings([_contact()], 'Private', revision);
      });
      final repository = CachedContactRepository(dao);

      await expectLater(
        repository.getSettings(user, isCurrentSession: () => current),
        throwsA(
          isA<AppFailure>().having(
            (failure) => failure.kind,
            'kind',
            FailureKind.unauthorized,
          ),
        ),
      );
    },
  );
  // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra hai mục cùng mã liên hệ; kết quả mong đợi: báo dữ liệu trùng.
  // Arrange: chuẩn bị hai mục cùng mã liên hệ; Act: gọi saveSettings; Assert: báo dữ liệu trùng.
  test(reportCaseTitle('[UT065-03] SettingContact_DuplicateContactIds_RejectsMutation', reportTitles), () async {
    final current = ContactSettings([_contact()], 'Old message', revision);
    final harness = _Harness(current);
    final duplicate = {
      'contactId': 'contact-1',
      'contactName': 'Family',
      'phoneNumber': '0901234567',
      'priorityOrder': 1,
    };

    await expectLater(
      harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': [duplicate, duplicate],
      }, isCurrentSession: () => true),
      throwsA(
        isA<AppFailure>()
            .having((error) => error.kind, 'kind', FailureKind.validation)
            .having(
              (error) => error.message,
              'message',
              'This contact already exists.',
            ),
      ),
    );
  });

  // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra mã liên hệ không còn tồn tại; kết quả mong đợi: báo không tìm thấy liên hệ.
  // Arrange: chuẩn bị mã liên hệ không còn tồn tại; Act: gọi saveSettings; Assert: báo không tìm thấy liên hệ.
  test(reportCaseTitle('[UT065-04] SettingContact_StaleContactId_RejectsMutation', reportTitles), () async {
    final harness = _Harness(
      ContactSettings([_contact()], 'Old message', revision),
    );

    await expectLater(
      harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': const [
          {
            'contactId': 'missing-contact',
            'contactName': 'Missing',
            'phoneNumber': '0901234567',
            'priorityOrder': 1,
          },
        ],
      }, isCurrentSession: () => true),
      throwsA(
        isA<AppFailure>()
            .having((error) => error.kind, 'kind', FailureKind.notFound)
            .having(
              (error) => error.message,
              'message',
              'This contact no longer exists.',
            ),
      ),
    );
  });

  // Chức năng UC-4.2 Setting Contact. Mục đích: kiểm tra nội dung SMS dài đúng 2000 ký tự; kết quả mong đợi: chấp nhận ranh giới tối đa.
  // Arrange: chuẩn bị nội dung SMS dài đúng 2000 ký tự; Act: gọi saveSettings; Assert: chấp nhận ranh giới tối đa.
  test(
    reportCaseTitle('[UT065-05] SettingContact_SmsAtMaximumLength_AcceptsValue', reportTitles),
    () async {
      final harness = _Harness(ContactSettings(const [], '', revision));
      final content = List.filled(2000, 'x').join();

      final saved = await harness.repository.saveSettings(user, {
        'settingsUpdatedAt': revision.toIso8601String(),
        'contacts': const [],
        'smsContent': content,
      }, isCurrentSession: () => true);

      expect(saved.smsContent, hasLength(2000));
    },
  );

  // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra tên có khoảng trắng và số điện thoại hợp lệ; kết quả mong đợi: tạo liên hệ có tên chuẩn hóa, ID và thứ tự.
  // Arrange: chuẩn bị tên có khoảng trắng và số điện thoại hợp lệ; Act: gọi createContact; Assert: tạo liên hệ có tên chuẩn hóa, ID và thứ tự.
  test(reportCaseTitle('[UT066-01] AddContact_ValidTrimmedInput_CreatesContact', reportTitles), () async {
    final harness = _Harness(const ContactSettings([], '', null));

    final created = await harness.repository.createContact(
      user,
      ' Family ',
      '0901234567',
      isCurrentSession: () => true,
    );

    expect(created.contactName, 'Family');
    expect(created.phoneNumber, '0901234567');
    expect(created.priorityOrder, 1);
    expect(created.contactId, matches(RegExp(r'^[0-9a-f-]{36}$')));
  });

  // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra tên chỉ có khoảng trắng; kết quả mong đợi: báo lỗi xác thực liên hệ.
  // Arrange: chuẩn bị tên chỉ có khoảng trắng; Act: gọi createContact; Assert: báo lỗi xác thực liên hệ.
  test(reportCaseTitle('[UT066-02] AddContact_EmptyName_RejectsInput', reportTitles), () async {
    final harness = _Harness(const ContactSettings([], '', null));

    await expectLater(
      harness.repository.createContact(
        user,
        '   ',
        '0901234567',
        isCurrentSession: () => true,
      ),
      _invalidContactFailure(),
    );
  });

  // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra số điện thoại không hợp lệ; kết quả mong đợi: báo lỗi xác thực liên hệ.
  // Arrange: chuẩn bị số điện thoại không hợp lệ; Act: gọi createContact; Assert: báo lỗi xác thực liên hệ.
  test(reportCaseTitle('[UT066-03] AddContact_InvalidPhone_RejectsInput', reportTitles), () async {
    final harness = _Harness(const ContactSettings([], '', null));

    await expectLater(
      harness.repository.createContact(
        user,
        'Family',
        '123',
        isCurrentSession: () => true,
      ),
      _invalidContactFailure(),
    );
  });

  // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra số điện thoại đã có trong danh bạ; kết quả mong đợi: báo trùng số và không tạo liên hệ.
  // Arrange: chuẩn bị số điện thoại đã có trong danh bạ; Act: gọi createContact; Assert: báo trùng số và không tạo liên hệ.
  test(reportCaseTitle('[UT066-04] AddContact_DuplicatePhone_RejectsInput', reportTitles), () async {
    final harness = _Harness(ContactSettings([_contact()], '', revision));

    await expectLater(
      harness.repository.createContact(
        user,
        'Second contact',
        ' 0901234567 ',
        isCurrentSession: () => true,
      ),
      throwsA(
        isA<AppFailure>()
            .having((error) => error.kind, 'kind', FailureKind.validation)
            .having(
              (error) => error.message,
              'message',
              'This phone number is already in your contact list.',
            ),
      ),
    );
  });

  // Chức năng UC-4.4 Add Contact. Mục đích: kiểm tra tên liên hệ dài đúng 150 ký tự; kết quả mong đợi: chấp nhận ranh giới tối đa.
  // Arrange: chuẩn bị tên liên hệ dài đúng 150 ký tự; Act: gọi createContact; Assert: chấp nhận ranh giới tối đa.
  test(
    reportCaseTitle('[UT066-05] AddContact_NameAtMaximumLength_AcceptsValue', reportTitles),
    () async {
      final harness = _Harness(const ContactSettings([], '', null));
      final name = List.filled(150, 'a').join();

      final created = await harness.repository.createContact(
        user,
        name,
        '0901234567',
        isCurrentSession: () => true,
      );

      expect(created.contactName, hasLength(150));
    },
  );
}

ContactSettings _identitySettings(ContactSettings settings) => settings;

bool _currentSessionFallback() => true;

Matcher _invalidContactFailure() => throwsA(
  isA<AppFailure>()
      .having((error) => error.kind, 'kind', FailureKind.validation)
      .having(
        (error) => error.message,
        'message',
        'Enter a valid contact name and phone number.',
      ),
);

ContactModel _contact() => ContactModel(
  contactId: 'contact-1',
  contactName: 'Family',
  phoneNumber: '0901234567',
  notifyOnSos: true,
  smsEnabled: true,
  priorityOrder: 1,
  updatedAt: DateTime.utc(2026),
);

class _Harness {
  _Harness(this.current) {
    when(
      () => dao.changeSettings(
        any(),
        any(),
        isCurrentSession: any(named: 'isCurrentSession'),
      ),
    ).thenAnswer((invocation) async {
      final isCurrentSession =
          invocation.namedArguments[#isCurrentSession] as bool Function();
      if (!isCurrentSession()) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Please sign in again.',
        );
      }
      final change =
          invocation.positionalArguments[1]
              as ContactSettings Function(ContactSettings);
      final next = change(current);
      committed = true;
      return next;
    });
  }

  final ContactSettings current;
  final dao = _ContactDaoMock();
  bool committed = false;

  late final repository = CachedContactRepository(dao);
}

class _ContactDaoMock extends Mock implements ContactDao {}
