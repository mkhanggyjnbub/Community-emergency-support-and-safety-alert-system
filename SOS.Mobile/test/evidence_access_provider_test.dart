import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/data/repositories/evidence_access_repository.dart';
import 'package:community_emergency_sos/models/evidence_access.dart';
import 'package:community_emergency_sos/providers/evidence_access_provider.dart';

void main() {
  test(
    'loads pending requests and active grants from the backend source',
    () async {
      final repository = _FakeRepository();
      final provider = EvidenceAccessProvider(repository);

      expect(await provider.load(), isTrue);

      expect(provider.requests.single.status, 'pending');
      expect(provider.grants.single.status, 'active');
      expect(provider.error, isNull);
    },
  );

  test(
    'approval sends the user-entered OTP and refreshes authoritative state',
    () async {
      final repository = _FakeRepository();
      final provider = EvidenceAccessProvider(repository);

      expect(await provider.approveReview('request-1', '123456'), isTrue);

      expect(repository.approvedOtp, '123456');
      expect(repository.requestLoads, 1);
      expect(repository.grantLoads, 1);
    },
  );

  test('approval OTP is delivered directly to the authenticated app', () async {
    final provider = EvidenceAccessProvider(_FakeRepository());

    expect(await provider.issueReviewOtp('request-1'), '654321');
    expect(provider.error, isNull);
  });
}

class _FakeRepository implements EvidenceAccessRepository {
  String? approvedOtp;
  int requestLoads = 0;
  int grantLoads = 0;

  @override
  Future<List<EvidenceAccessRequestModel>> reviewRequests() async {
    requestLoads++;
    return [
      EvidenceAccessRequestModel(
        id: 'request-1',
        adminName: 'Admin',
        reason: 'Incident review',
        permissions: const ['view'],
        evidenceIds: const ['evidence-1'],
        status: 'pending',
        createdAt: DateTime.utc(2026, 11, 23),
        expiresAt: DateTime.utc(2026, 11, 24),
      ),
    ];
  }

  @override
  Future<List<EvidenceAccessGrantModel>> reviewedGrants() async {
    grantLoads++;
    return [
      EvidenceAccessGrantModel(
        id: 'grant-1',
        requestId: 'request-1',
        adminName: 'Admin',
        permissions: const ['view'],
        evidenceIds: const ['evidence-1'],
        grantedAt: DateTime.utc(2026, 11, 23),
        expiresAt: DateTime.utc(2026, 11, 23, 0, 15),
        status: 'active',
      ),
    ];
  }

  @override
  Future<void> approveReview(String requestId, String otp) async {
    approvedOtp = otp;
  }

  @override
  Future<void> rejectReview(String requestId) async {}

  @override
  Future<void> revokeReviewedGrant(String grantId) async {}

  @override
  Future<String> issueReviewOtp(String requestId) async => '654321';
}
