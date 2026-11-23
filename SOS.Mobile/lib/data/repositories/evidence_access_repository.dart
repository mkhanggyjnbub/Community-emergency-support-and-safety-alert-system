import '../../models/app_failure.dart';
import '../../models/evidence_access.dart';
import '../remote/evidence_access_api.dart';

abstract interface class EvidenceAccessRepository {
  Future<List<EvidenceAccessRequestModel>> reviewRequests();
  Future<List<EvidenceAccessGrantModel>> reviewedGrants();
  Future<String> issueReviewOtp(String requestId);
  Future<void> approveReview(String requestId, String otp);
  Future<void> rejectReview(String requestId);
  Future<void> revokeReviewedGrant(String grantId);
}

class RemoteEvidenceAccessRepository implements EvidenceAccessRepository {
  const RemoteEvidenceAccessRepository(this.api);
  final EvidenceAccessApi api;
  Object? _data(Object? value) {
    if (value is Map<String, dynamic> && value['success'] == true) {
      return value['data'];
    }
    throw const AppFailure(
      FailureKind.server,
      'The Evidence access request could not be completed.',
    );
  }

  List<Map<String, dynamic>> _list(Object? value) {
    final data = _data(value);
    if (data is! List) {
      throw const AppFailure(
        FailureKind.server,
        'The Evidence access response is invalid.',
      );
    }
    return data.map((e) => Map<String, dynamic>.from(e as Map)).toList();
  }

  @override
  Future<List<EvidenceAccessRequestModel>> reviewRequests() async => _list(
    await api.reviewRequests(),
  ).map(EvidenceAccessRequestModel.fromJson).toList();
  @override
  Future<List<EvidenceAccessGrantModel>> reviewedGrants() async => _list(
    await api.reviewedGrants(),
  ).map(EvidenceAccessGrantModel.fromJson).toList();
  @override
  Future<String> issueReviewOtp(String requestId) async {
    final data = _data(await api.issueReviewOtp(requestId));
    if (data is Map && data['otp'] is String) return data['otp'] as String;
    throw const AppFailure(
      FailureKind.server,
      'The in-app approval code response is invalid.',
    );
  }

  @override
  Future<void> approveReview(String requestId, String otp) async {
    _data(await api.approveReview(requestId, otp));
  }

  @override
  Future<void> rejectReview(String requestId) async {
    await api.rejectReview(requestId);
  }

  @override
  Future<void> revokeReviewedGrant(String grantId) async {
    await api.revokeReviewedGrant(grantId);
  }
}
