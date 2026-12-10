import 'package:flutter_test/flutter_test.dart';
import 'package:community_emergency_sos/data/repositories/evidence_access_repository.dart';
import 'package:community_emergency_sos/models/evidence_access.dart';
import 'package:community_emergency_sos/providers/evidence_access_provider.dart';
import 'unit_case_titles.dart';

const reportTitles = {
  "[UT129-09] ViewEvidenceAccesses_LoadRequests_ReturnsPendingAndActiveGrants": "[UT444-01] Load_LoadRequests_ReturnsPendingAndActiveGrants",
  "[UT129-10] ReviewEvidenceAccess_EnteredOtp_RefreshesAuthoritativeState": "[UT442-01] ApproveReview_EnteredOtp_RefreshesAuthoritativeState",
  "[UT129-11] ReviewEvidenceAccess_IssueOtp_ReturnsCodeInApp": "[UT443-01] IssueReviewOtp_IssueOtp_ReturnsCodeInApp"
};


void main() {
  // Mục đích: tải danh sách yêu cầu và grant hiện hành từ repository.
  test(
    reportCaseTitle('[UT129-09] ViewEvidenceAccesses_LoadRequests_ReturnsPendingAndActiveGrants', reportTitles),
    () async {
      // Arrange: Repository giả lập có một yêu cầu pending và một grant active.
      final repository = _FakeRepository();
      final provider = EvidenceAccessProvider(repository);

      // Act: Tải dữ liệu quyền truy cập.
      expect(await provider.load(), isTrue);

      // Assert: Provider hiển thị đúng trạng thái và không có lỗi.
      expect(provider.requests.single.status, 'pending');
      expect(provider.grants.single.status, 'active');
      expect(provider.error, isNull);
    },
  );

  // Mục đích: duyệt quyền bằng OTP người dùng nhập và tải lại trạng thái từ backend.
  test(
    reportCaseTitle('[UT129-10] ReviewEvidenceAccess_EnteredOtp_RefreshesAuthoritativeState', reportTitles),
    () async {
      // Arrange: Repository giả lập ghi lại OTP và số lượt tải dữ liệu.
      final repository = _FakeRepository();
      final provider = EvidenceAccessProvider(repository);

      // Act: Duyệt yêu cầu bằng OTP đã nhập.
      expect(await provider.approveReview('request-1', '123456'), isTrue);

      // Assert: OTP được chuyển nguyên vẹn và cả yêu cầu lẫn grant được tải lại.
      expect(repository.approvedOtp, '123456');
      expect(repository.requestLoads, 1);
      expect(repository.grantLoads, 1);
    },
  );

  // Mục đích: nhận OTP duyệt quyền trực tiếp trong ứng dụng đã đăng nhập.
  test(reportCaseTitle('[UT129-11] ReviewEvidenceAccess_IssueOtp_ReturnsCodeInApp', reportTitles), () async {
    // Arrange: Repository giả lập trả OTP sáu chữ số.
    final provider = EvidenceAccessProvider(_FakeRepository());

    // Act: Yêu cầu phát OTP cho yêu cầu truy cập.
    expect(await provider.issueReviewOtp('request-1'), '654321');
    // Assert: Provider không lưu lỗi sau khi nhận OTP.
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
