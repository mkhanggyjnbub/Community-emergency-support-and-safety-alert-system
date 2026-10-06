import '../../constants/api_constants.dart';
import '../../models/contact_model.dart';
import '../../models/contact_settings.dart';
import 'api_client.dart';

class ContactApi {
  const ContactApi(this._client);

  final ApiClient _client;

  Future<List<ContactModel>> getContacts() async {
    final response = await _client.get(ApiConstants.contacts);
    if (response is! List) {
      throw const FormatException('Unexpected contacts response.');
    }
    return response
        .map(
          (item) =>
              ContactModel.fromJson(Map<String, dynamic>.from(item as Map)),
        )
        .toList();
  }

  Future<ContactModel> createContact(String name, String phone) async =>
      ContactModel.fromJson(
        Map<String, dynamic>.from(
          await _client.post(
                ApiConstants.contacts,
                body: {'contactName': name, 'phoneNumber': phone},
              )
              as Map,
        ),
      );

  Future<ContactModel> updateContact(
    String id,
    String name,
    String phone,
  ) async => ContactModel.fromJson(
    Map<String, dynamic>.from(
      await _client.put(
            '${ApiConstants.contacts}/$id',
            body: {'contactName': name, 'phoneNumber': phone},
          )
          as Map,
    ),
  );

  Future<void> deleteContact(String id) async {
    await _client.delete('${ApiConstants.contacts}/$id');
  }

  Future<ContactSettings> getSettings() async => ContactSettings.fromJson(
    Map<String, dynamic>.from(
      await _client.get('${ApiConstants.contacts}/settings') as Map,
    ),
  );

  Future<ContactSettings> saveSettings(Map<String, dynamic> body) async =>
      ContactSettings.fromJson(
        Map<String, dynamic>.from(
          await _client.put('${ApiConstants.contacts}/settings', body: body)
              as Map,
        ),
      );
}
