import 'contact_model.dart';

class ContactSettings {
  const ContactSettings(
    this.contacts,
    this.smsContent,
    this.settingsUpdatedAt, {
    this.pendingSync = false,
  });
  final List<ContactModel> contacts;
  final String smsContent;
  final DateTime? settingsUpdatedAt;
  final bool pendingSync;

  factory ContactSettings.fromJson(Map<String, dynamic> json) =>
      ContactSettings(
        (json['contacts'] as List)
            .map(
              (item) =>
                  ContactModel.fromJson(Map<String, dynamic>.from(item as Map)),
            )
            .toList(),
        json['smsContent'] as String,
        DateTime.parse(json['settingsUpdatedAt'] as String),
      );
}
