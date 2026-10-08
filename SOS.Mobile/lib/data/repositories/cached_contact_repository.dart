import '../../models/app_failure.dart';
import '../../models/contact_model.dart';
import '../../models/contact_settings.dart';
import '../../models/user_model.dart';
import '../../services/device_contacts_service.dart';
import '../../utils/uuid_v7.dart';
import '../local/dao/contact_dao.dart';
import '../remote/contact_api.dart';
import 'contact_repository.dart';

/// SQLite is authoritative until the contact sync contract is ready.
class CachedContactRepository
    implements
        ContactManagementRepository,
        ContactSettingsRepository,
        EmergencyContactRepository {
  const CachedContactRepository(this._dao, this.remote);

  final ContactDao _dao;
  // Retain the existing transport for a future explicit sync workflow.
  // Local reads and writes must never invoke it or import remote defaults.
  final ContactApi remote;

  void _checkSession(bool Function() current) {
    if (!current()) {
      throw const AppFailure(
        FailureKind.unauthorized,
        'Vui lòng đăng nhập lại.',
      );
    }
  }

  @override
  Future<List<ContactModel>> getCachedEmergencyContacts(String ownerUserId) =>
      _dao.getByOwner(ownerUserId);

  @override
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async {
    _checkSession(isCurrentSession);
    final result = await _dao.getSettings(user);
    _checkSession(isCurrentSession);
    return result;
  }

  @override
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  }) async =>
      (await getSettings(user, isCurrentSession: isCurrentSession)).contacts;

  @override
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  }) => _dao.changeSettings(user, (current) {
    final expected = body['settingsUpdatedAt'];
    if (expected != current.settingsUpdatedAt?.toUtc().toIso8601String()) {
      throw const AppFailure(
        FailureKind.conflict,
        'Cài đặt đã thay đổi. Hãy tải lại.',
      );
    }
    final existing = {
      for (final item in current.contacts) item.contactId: item,
    };
    final drafts = body['contacts'] as List;
    final ids = <String>{};
    final contacts = <ContactModel>[];
    for (final value in drafts) {
      final draft = Map<String, dynamic>.from(value as Map);
      final id = draft['contactId'] as String?;
      final old = id == null ? null : existing[id];
      if (id != null && old == null) {
        throw const AppFailure(
          FailureKind.notFound,
          'Liên hệ không còn tồn tại.',
        );
      }
      final contactId = id ?? UuidV7.generate();
      if (!ids.add(contactId)) {
        throw const AppFailure(FailureKind.validation, 'Liên hệ bị trùng.');
      }
      contacts.add(
        ContactModel(
          contactId: contactId,
          contactName:
              (draft['contactName'] as String? ?? old?.contactName ?? '')
                  .trim(),
          phoneNumber: draft.containsKey('phoneNumber')
              ? draft['phoneNumber'] as String?
              : old?.phoneNumber,
          email: old?.email,
          notifyOnSos: old?.notifyOnSos ?? true,
          smsEnabled: draft['smsEnabled'] as bool? ?? old?.smsEnabled ?? true,
          callEnabled:
              draft['callEnabled'] as bool? ?? old?.callEnabled ?? false,
          shareLocation:
              draft['shareLocation'] as bool? ?? old?.shareLocation ?? false,
          priorityOrder:
              draft['priorityOrder'] as int? ??
              old?.priorityOrder ??
              contacts.length + 1,
          updatedAt: old?.updatedAt ?? DateTime.now().toUtc(),
        ),
      );
    }
    return _validate(
      contacts,
      body['smsContent'] as String? ?? current.smsContent,
    );
  }, isCurrentSession: isCurrentSession);

  @override
  Future<ContactModel> createContact(
    UserModel user,
    String name,
    String phone, {
    required bool Function() isCurrentSession,
  }) async {
    final id = UuidV7.generate();
    final saved = await _dao.changeSettings(
      user,
      (current) => _validate(
        [
          ...current.contacts,
          ContactModel(
            contactId: id,
            contactName: name.trim(),
            phoneNumber: phone,
            notifyOnSos: true,
            smsEnabled: true,
            priorityOrder: current.contacts.length + 1,
            updatedAt: DateTime.now().toUtc(),
          ),
        ],
        current.smsContent,
        normalize: true,
      ),
      isCurrentSession: isCurrentSession,
    );
    return saved.contacts.firstWhere((item) => item.contactId == id);
  }

  @override
  Future<ContactModel> updateContact(
    UserModel user,
    String id,
    String name,
    String phone, {
    required bool Function() isCurrentSession,
  }) async {
    final saved = await _dao.changeSettings(user, (current) {
      _requireContact(current, id);
      return _validate(
        current.contacts
            .map(
              (item) => item.contactId != id
                  ? item
                  : ContactModel(
                      contactId: id,
                      contactName: name.trim(),
                      phoneNumber: phone,
                      email: item.email,
                      notifyOnSos: item.notifyOnSos,
                      smsEnabled: item.smsEnabled,
                      callEnabled: item.callEnabled,
                      shareLocation: item.shareLocation,
                      priorityOrder: item.priorityOrder,
                      updatedAt: item.updatedAt,
                    ),
            )
            .toList(),
        current.smsContent,
      );
    }, isCurrentSession: isCurrentSession);
    return saved.contacts.firstWhere((item) => item.contactId == id);
  }

  @override
  Future<void> deleteContact(
    UserModel user,
    String id, {
    required bool Function() isCurrentSession,
  }) async {
    await _dao.changeSettings(user, (current) {
      _requireContact(current, id);
      return _validate(
        current.contacts.where((item) => item.contactId != id).toList(),
        current.smsContent,
        normalize: true,
      );
    }, isCurrentSession: isCurrentSession);
  }

  void _requireContact(ContactSettings current, String id) {
    if (!current.contacts.any((item) => item.contactId == id)) {
      throw const AppFailure(
        FailureKind.notFound,
        'Liên hệ không còn tồn tại.',
      );
    }
  }

  ContactSettings _validate(
    List<ContactModel> contacts,
    String content, {
    bool normalize = false,
  }) {
    final phones = <String>{};
    final priorities = <int>{};
    if (content.length > 2000) {
      throw const AppFailure(
        FailureKind.validation,
        'Nội dung SMS tối đa 2000 ký tự.',
      );
    }
    final result = <ContactModel>[];
    for (final item in contacts) {
      final phone = item.phoneNumber == null
          ? null
          : DeviceContactsService.normalizePhone(item.phoneNumber!);
      if (item.contactName.isEmpty ||
          item.contactName.length > 150 ||
          (item.phoneNumber != null && phone == null) ||
          (phone == null && (item.smsEnabled || item.callEnabled))) {
        throw const AppFailure(
          FailureKind.validation,
          'Tên hoặc số điện thoại không hợp lệ.',
        );
      }
      if (phone != null && !phones.add(phone)) {
        throw const AppFailure(
          FailureKind.validation,
          'Số điện thoại đã có trong danh sách.',
        );
      }
      final priority = normalize ? result.length + 1 : item.priorityOrder;
      if (priority < 1 || !priorities.add(priority)) {
        throw const AppFailure(
          FailureKind.validation,
          'Thứ tự ưu tiên phải dương và không trùng.',
        );
      }
      result.add(item.copyWith(priorityOrder: priority));
    }
    return ContactSettings(result, content, null);
  }
}
