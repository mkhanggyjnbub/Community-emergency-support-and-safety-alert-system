import '../../models/app_failure.dart';
import '../../models/contact_model.dart';
import '../../models/contact_settings.dart';
import '../../models/user_model.dart';
import '../../services/device_contacts_service.dart';
import '../../utils/uuid_v7.dart';
import '../local/dao/contact_dao.dart';
import 'contact_repository.dart';

/// SQLite-backed contact settings for the authenticated device account.
class CachedContactRepository
    implements
        ContactManagementRepository,
        ContactSettingsRepository,
        EmergencyContactRepository {
  const CachedContactRepository(this._dao);

  final ContactDao _dao;

  void _checkSession(bool Function() current) {
    if (!current()) {
      throw const AppFailure(FailureKind.unauthorized, 'Please sign in again.');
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
    final local = await _dao.getSettings(user);
    _checkSession(isCurrentSession);
    return local;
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
  }) async {
    final revisionValue = body['settingsUpdatedAt'];
    final expectedRevision = revisionValue == null
        ? null
        : DateTime.tryParse(revisionValue as String)?.toUtc();
    if (revisionValue != null && expectedRevision == null) {
      throw const AppFailure(
        FailureKind.validation,
        'Settings revision is invalid.',
      );
    }
    return _dao.changeSettings(user, (current) {
      final currentRevision = current.settingsUpdatedAt?.toUtc();
      final revisionMatches = currentRevision == null
          ? expectedRevision == null
          : expectedRevision != null &&
                currentRevision.isAtSameMomentAs(expectedRevision);
      if (!revisionMatches) {
        throw const AppFailure(
          FailureKind.conflict,
          'Settings have changed. Please reload before saving.',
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
            'This contact no longer exists.',
          );
        }
        final contactId = id ?? UuidV7.generate();
        if (!ids.add(contactId)) {
          throw const AppFailure(
            FailureKind.validation,
            'This contact already exists.',
          );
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
            shareLocation: true,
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
        normalize: true,
      );
    }, isCurrentSession: isCurrentSession);
  }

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
            shareLocation: true,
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
                      shareLocation: true,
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
        'This contact no longer exists.',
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
        'SMS content must not exceed 2,000 characters.',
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
          'Enter a valid contact name and phone number.',
        );
      }
      if (phone != null && !phones.add(phone)) {
        throw const AppFailure(
          FailureKind.validation,
          'This phone number is already in your contact list.',
        );
      }
      final priority = normalize ? result.length + 1 : item.priorityOrder;
      if (priority < 1 || !priorities.add(priority)) {
        throw const AppFailure(
          FailureKind.validation,
          'Contact priorities must be positive and unique.',
        );
      }
      result.add(
        ContactModel(
          contactId: item.contactId,
          contactName: item.contactName,
          phoneNumber: item.phoneNumber,
          email: item.email,
          notifyOnSos: item.notifyOnSos,
          shareLocation: true,
          smsEnabled: item.smsEnabled,
          callEnabled: item.callEnabled,
          priorityOrder: priority,
          updatedAt: item.updatedAt,
        ),
      );
    }
    return ContactSettings(result, content, null);
  }
}
