import 'api_client.dart';

class SupportAssignmentApi {
  const SupportAssignmentApi(this.client);
  final ApiClient client;
  Future<Object?> pending() => client.get('/support-assignments/me');
  Future<Object?> respond(String id, bool accept) => client.post(
    '/support-assignments/${Uri.encodeComponent(id)}/respond',
    body: {'accept': accept},
  );
}
