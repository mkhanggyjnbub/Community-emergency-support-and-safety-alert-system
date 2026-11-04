import 'api_client.dart';

class EkycApi {
  const EkycApi(this.client);
  final ApiClient client;
  Future<Object?> configuration() => client.get('/ekyc/configuration');
  Future<Object?> latest() => client.get('/ekyc/sessions/latest');
  Future<Object?> get(String id) =>
      client.get('/ekyc/sessions/${Uri.encodeComponent(id)}');
  Future<Object?> create(
    String requestId,
    String consentVersion,
    String expectedProvider,
  ) => client.post(
    '/ekyc/sessions',
    body: {
      'clientRequestId': requestId,
      'consent': true,
      'consentVersion': consentVersion,
      'expectedProvider': expectedProvider,
    },
  );
  Future<Object?> submit(String id, Map<String, List<int>> photos) =>
      client.postMultipartBytes(
        '/ekyc/sessions/${Uri.encodeComponent(id)}/images',
        files: photos,
      );
}
