import 'api_client.dart';

class EvidenceAccessApi {
  const EvidenceAccessApi(this.client);
  final ApiClient client;
  Future<Object?> requests() => client.get('/evidence-access/requests');
  Future<Object?> grants() => client.get('/evidence-access/grants');
  Future<Object?> sendOtp(String requestId) =>
      client.post('/evidence-access/requests/$requestId/send-otp');
  Future<Object?> approve(String requestId, String otp) => client.post(
    '/evidence-access/requests/$requestId/approve',
    body: {'otp': otp},
  );
  Future<Object?> reject(String requestId) =>
      client.post('/evidence-access/requests/$requestId/reject');
  Future<Object?> revoke(String grantId) =>
      client.post('/evidence-access/grants/$grantId/revoke');
}
