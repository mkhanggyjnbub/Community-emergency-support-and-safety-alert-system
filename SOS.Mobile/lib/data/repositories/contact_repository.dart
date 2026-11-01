import '../../models/contact_model.dart';
import '../../models/user_model.dart';
import '../../models/contact_settings.dart';

abstract class ContactRepository {
  Future<List<ContactModel>> getContacts(
    UserModel user, {
    required bool Function() isCurrentSession,
  });
}

abstract interface class EmergencyContactRepository {
  Future<List<ContactModel>> getCachedEmergencyContacts(String ownerUserId);
}

abstract class ContactManagementRepository extends ContactRepository {
  Future<ContactModel> createContact(
    UserModel user,
    String name,
    String phone, {
    required bool Function() isCurrentSession,
  });
  Future<ContactModel> updateContact(
    UserModel user,
    String id,
    String name,
    String phone, {
    required bool Function() isCurrentSession,
  });
  Future<void> deleteContact(
    UserModel user,
    String id, {
    required bool Function() isCurrentSession,
  });
}

abstract class ContactSettingsRepository {
  Future<ContactSettings> getSettings(
    UserModel user, {
    required bool Function() isCurrentSession,
  });

  /// Saves the complete desired contact list; omitted contacts are removed.
  /// Existing contacts may omit unchanged fields. settingsUpdatedAt is the
  /// local revision returned by getSettings (null before the first local save).
  Future<ContactSettings> saveSettings(
    UserModel user,
    Map<String, dynamic> body, {
    required bool Function() isCurrentSession,
  });
}
