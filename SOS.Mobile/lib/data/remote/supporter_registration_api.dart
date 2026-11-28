import 'api_client.dart';

class SupporterRegistrationApi {
  const SupporterRegistrationApi(this.client);
  final ApiClient client;
  Future<Object?> state() => client.get('/supporter-registrations/me');
  Future<Object?> create(String reason) => client.post(
    '/supporter-registrations',
    body: {'reason': reason.trim().isEmpty ? null : reason.trim()},
  );
}
