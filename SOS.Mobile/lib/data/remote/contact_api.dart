import 'api_client.dart';

class ContactApi {
  const ContactApi(this._client);

  final ApiClient _client;

  Future<Object?> getSettings() => _client.get('/contacts/settings');

  Future<Object?> saveSettings(Map<String, Object?> body) =>
      _client.put('/contacts/settings', body: body);
}
