import 'api_client.dart';

class EvidenceAccessApi {
  const EvidenceAccessApi(this.client);
  final ApiClient client;
  Future<Object?> reviewRequests() => client.get('/evidence-access/reviews');
  Future<Object?> reviewedGrants() =>
      client.get('/evidence-access/reviews/grants');
  Future<Object?> issueReviewOtp(String requestId) =>
      client.post('/evidence-access/reviews/$requestId/otp');
  Future<Object?> approveReview(String requestId, String otp) => client.post(
    '/evidence-access/reviews/$requestId/approve',
    body: {'otp': otp},
  );
  Future<Object?> rejectReview(String requestId) =>
      client.post('/evidence-access/reviews/$requestId/reject');
  Future<Object?> revokeReviewedGrant(String grantId) =>
      client.post('/evidence-access/reviews/grants/$grantId/revoke');
}
