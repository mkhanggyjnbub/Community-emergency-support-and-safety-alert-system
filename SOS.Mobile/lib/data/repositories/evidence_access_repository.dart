import '../../models/app_failure.dart';
import '../../models/evidence_access.dart';
import '../remote/evidence_access_api.dart';

abstract interface class EvidenceAccessRepository {
  Future<List<EvidenceAccessRequestModel>> requests();
  Future<List<EvidenceAccessGrantModel>> grants();
  Future<void> sendOtp(String requestId);
  Future<void> approve(String requestId, String otp);
  Future<void> reject(String requestId);
  Future<void> revoke(String grantId);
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
  Future<List<EvidenceAccessRequestModel>> requests() async => _list(
    await api.requests(),
  ).map(EvidenceAccessRequestModel.fromJson).toList();
  @override
  Future<List<EvidenceAccessGrantModel>> grants() async =>
      _list(await api.grants()).map(EvidenceAccessGrantModel.fromJson).toList();
  @override
  Future<void> sendOtp(String requestId) async {
    _data(await api.sendOtp(requestId));
  }

  @override
  Future<void> approve(String requestId, String otp) async {
    _data(await api.approve(requestId, otp));
  }

  @override
  Future<void> reject(String requestId) async {
    await api.reject(requestId);
  }

  @override
  Future<void> revoke(String grantId) async {
    await api.revoke(grantId);
  }
}
