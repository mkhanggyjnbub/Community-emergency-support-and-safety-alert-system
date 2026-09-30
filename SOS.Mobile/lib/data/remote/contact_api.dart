import '../../constants/api_constants.dart';
import '../../models/contact_model.dart';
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
}
