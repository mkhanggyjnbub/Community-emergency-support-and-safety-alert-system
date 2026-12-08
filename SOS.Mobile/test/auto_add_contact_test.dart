import 'dart:async';

import 'package:community_emergency_sos/data/repositories/contact_repository.dart';
import 'package:community_emergency_sos/data/repositories/session_repository.dart';
import 'package:community_emergency_sos/models/app_failure.dart';
import 'package:community_emergency_sos/models/contact_model.dart';
import 'package:community_emergency_sos/models/contact_settings.dart';
import 'package:community_emergency_sos/models/user_model.dart';
import 'package:community_emergency_sos/providers/contact_provider.dart';
import 'package:community_emergency_sos/providers/session_provider.dart';
import 'package:community_emergency_sos/services/device_contacts_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT065-08] AutoAddContact_EligibleFamilySuggestions_AddsOnlyNewValidPhone": "[UT437-01] AutoAddSuggestedContactsFamilySuggestions_EligibleFamilySuggestions_AddsOnlyNewValidPhone",
  "[UT065-09] AutoAddContact_DuplicateInvalidOrLongSuggestions_SkipsWithoutSaving": "[UT437-02] AutoAddSuggestedContactsFamilySuggestions_DuplicateInvalidOrLongSuggestions_SkipsWithoutSaving",
  "[UT065-10] AutoAddContact_SessionSwitchDuringDeviceRead_RejectsWithoutSaving": "[UT437-03] AutoAddSuggestedContactsFamilySuggestions_SessionSwitchDuringDeviceRead_RejectsWithoutSaving"
};


void main() {
  const alice = UserModel(
    id: 'alice',
    fullName: 'Alice',
    email: 'alice@example.test',
    contentTemplate: 'SOS',
  );
  const bob = UserModel(
    id: 'bob',
    fullName: 'Bob',
    email: 'bob@example.test',
    contentTemplate: 'SOS',
  );

  // Chức năng UC-4.3 Auto Add Contact. Mục đích: chỉ nhập liên hệ gia đình hợp lệ chưa có trong danh bạ.
  // Arrange: Alice đã có số của Mẹ; thiết bị trả Mẹ, Dad và Friend; Act: gọi autoAddSuggestedContacts; Assert: chỉ Dad được thêm với tùy chọn và thứ tự đúng.
  test(
    reportCaseTitle('[UT065-08] AutoAddContact_EligibleFamilySuggestions_AddsOnlyNewValidPhone', reportTitles),
    () async {
      final repository = _Contacts([_existing]);
      final session = _Session()..setUser(alice);
      final devices = _Devices([
        const DeviceContactChoice('Mẹ', '0901234567'),
        const DeviceContactChoice('Dad', '0912345678'),
        const DeviceContactChoice('Friend', '0934567890'),
      ]);
      final provider = ContactProvider(
        repository,
        session,
        deviceContacts: devices,
      );
      addTearDown(provider.dispose);
      addTearDown(session.dispose);
      await provider.load(alice);

      final added = await provider.autoAddSuggestedContacts([
        _draft,
      ], expectedOwnerUserId: alice.id);

      expect(added, 1);
      expect(repository.saveCount, 1);
      final saved = repository.lastSaved!;
      expect(saved, hasLength(2));
      expect(saved.last['contactName'], 'Dad');
      expect(saved.last['phoneNumber'], '0912345678');
      expect(saved.last['priorityOrder'], 2);
      expect(saved.last['smsEnabled'], isTrue);
      expect(saved.last['callEnabled'], isFalse);
      expect(saved.last['shareLocation'], isTrue);
      expect(provider.contacts, hasLength(2));
    },
  );

  // Chức năng UC-4.3 Auto Add Contact. Mục đích: tránh lưu mục trùng, sai số hoặc tên vượt giới hạn.
  // Arrange: thiết bị trả số đã có, số sai và tên gia đình dài 151 ký tự; Act: gọi autoAddSuggestedContacts; Assert: trả 0 và không lưu.
  test(
    reportCaseTitle('[UT065-09] AutoAddContact_DuplicateInvalidOrLongSuggestions_SkipsWithoutSaving', reportTitles),
    () async {
      final repository = _Contacts([_existing]);
      final session = _Session()..setUser(alice);
      final devices = _Devices([
        const DeviceContactChoice('Mẹ', '0901234567'),
        const DeviceContactChoice('Dad', '123'),
        DeviceContactChoice('Dad${List.filled(148, 'x').join()}', '0912345678'),
      ]);
      final provider = ContactProvider(
        repository,
        session,
        deviceContacts: devices,
      );
      addTearDown(provider.dispose);
      addTearDown(session.dispose);
      await provider.load(alice);

      final added = await provider.autoAddSuggestedContacts([
        _draft,
      ], expectedOwnerUserId: alice.id);

      expect(added, 0);
      expect(repository.saveCount, 0);
      expect(provider.contacts.single.contactId, _existing.contactId);
    },
  );

  // Chức năng UC-4.3 Auto Add Contact. Mục đích: không nhập danh bạ của phiên cũ vào tài khoản mới.
  // Arrange: Alice đang đọc danh bạ thiết bị thì phiên đổi sang Bob; Act: hoàn tất lượt đọc; Assert: báo chưa xác thực và không lưu.
  test(
    reportCaseTitle('[UT065-10] AutoAddContact_SessionSwitchDuringDeviceRead_RejectsWithoutSaving', reportTitles),
    () async {
      final repository = _Contacts([_existing]);
      final session = _Session()..setUser(alice);
      final pending = Completer<List<DeviceContactChoice>>();
      final devices = _Devices([], pending: pending);
      final provider = ContactProvider(
        repository,
        session,
        deviceContacts: devices,
      );
      addTearDown(provider.dispose);
      addTearDown(session.dispose);
      await provider.load(alice);

      final import = provider.autoAddSuggestedContacts([
        _draft,
      ], expectedOwnerUserId: alice.id);
      session.setUser(bob);
      pending.complete([const DeviceContactChoice('Dad', '0912345678')]);

      await expectLater(
        import,
        throwsA(
          isA<AppFailure>().having(
            (error) => error.kind,
            'kind',
            FailureKind.unauthorized,
          ),
        ),
      );
      expect(repository.saveCount, 0);
      expect(provider.contacts, isEmpty);
    },
  );
}

final _existing = ContactModel(
  contactId: 'contact-1',
  contactName: 'Mẹ',
  phoneNumber: '0901234567',
  notifyOnSos: true,
  priorityOrder: 1,
  updatedAt: _updatedAt,
);
final _updatedAt = DateTime.utc(2026, 1, 1);
const _draft = {
  'contactId': 'contact-1',
  'contactName': 'Mẹ',
  'phoneNumber': '0901234567',
  'smsEnabled': true,
  'callEnabled': false,
  'shareLocation': true,
  'priorityOrder': 1,
};

class _Devices extends DeviceContactsService {
  _Devices(this.choices, {this.pending});
  final List<DeviceContactChoice> choices;
  final Completer<List<DeviceContactChoice>>? pending;

  @override
  Future<List<DeviceContactChoice>> readContacts() =>
      pending?.future ?? Future.value(choices);
}

class _Session extends SessionProvider {
  _Session() : super(LocalSessionRepository());

  void setUser(UserModel user) {
    currentUser = user;
    state = SessionState.authenticated;
    notifyListeners();
  }
}

class _Contacts implements ContactRepository, ContactSettingsRepository {
  _Contacts(List<ContactModel> contacts)
    : settings = ContactSettings(contacts, 'SOS', DateTime.utc(2026));

  ContactSettings settings;
  int saveCount = 0;
  List<Map<String, dynamic>>? lastSaved;

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async => user.id == 'alice' ? settings.contacts : [];

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async =>
      user.id == 'alice' ? settings : const ContactSettings([], 'SOS', null);

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) async {
    if (!isCurrentSession()) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
    }
    saveCount++;
    lastSaved = [
      for (final item in body['contacts'] as List)
        Map<String, dynamic>.from(item as Map),
    ];
    settings = ContactSettings(
      [
        for (var index = 0; index < lastSaved!.length; index++)
          ContactModel(
            contactId:
                lastSaved![index]['contactId'] as String? ?? 'new-$index',
            contactName: lastSaved![index]['contactName'] as String,
            phoneNumber: lastSaved![index]['phoneNumber'] as String?,
            notifyOnSos: true,
            smsEnabled: lastSaved![index]['smsEnabled'] as bool? ?? false,
            callEnabled: lastSaved![index]['callEnabled'] as bool? ?? false,
            shareLocation: lastSaved![index]['shareLocation'] as bool? ?? true,
            priorityOrder: lastSaved![index]['priorityOrder'] as int,
            updatedAt: DateTime.utc(2026),
          ),
      ],
      body['smsContent'] as String,
      DateTime.utc(2026, 1, 2),
    );
    return settings;
  }
}
