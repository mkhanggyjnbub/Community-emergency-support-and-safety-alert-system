import 'package:flutter/foundation.dart';
import '../data/repositories/evidence_access_repository.dart';
import '../models/app_failure.dart';
import '../models/evidence_access.dart';

class EvidenceAccessProvider extends ChangeNotifier {
  EvidenceAccessProvider(this.repository);
  final EvidenceAccessRepository repository;
  List<EvidenceAccessRequestModel> requests = const [];
  List<EvidenceAccessGrantModel> grants = const [];
  bool busy = false;
  String? error;

  Future<bool> load() async => _run(() async {
    final values = await Future.wait([
      repository.reviewRequests(),
      repository.reviewedGrants(),
    ]);
    requests = values[0] as List<EvidenceAccessRequestModel>;
    grants = values[1] as List<EvidenceAccessGrantModel>;
  });

  Future<String?> issueReviewOtp(String requestId) async {
    if (busy) return null;
    busy = true;
    error = null;
    notifyListeners();
    try {
      return await repository.issueReviewOtp(requestId);
    } catch (e) {
      error = e is AppFailure
          ? e.message
          : 'The Evidence access request could not be completed.';
      return null;
    } finally {
      busy = false;
      notifyListeners();
    }
  }

  Future<bool> approveReview(String requestId, String otp) => _run(() async {
    await repository.approveReview(requestId, otp);
    await _reload();
  });
  Future<bool> rejectReview(String requestId) => _run(() async {
    await repository.rejectReview(requestId);
    await _reload();
  });
  Future<bool> revokeReviewedGrant(String grantId) => _run(() async {
    await repository.revokeReviewedGrant(grantId);
    await _reload();
  });

  Future<void> _reload() async {
    requests = await repository.reviewRequests();
    grants = await repository.reviewedGrants();
  }

  Future<bool> _run(Future<void> Function() action) async {
    if (busy) return false;
    busy = true;
    error = null;
    notifyListeners();
    try {
      await action();
      return true;
    } catch (e) {
      error = e is AppFailure
          ? e.message
          : 'The Evidence access request could not be completed.';
      return false;
    } finally {
      busy = false;
      notifyListeners();
    }
  }

  void clear() {
    requests = const [];
    grants = const [];
    error = null;
    busy = false;
    notifyListeners();
  }
}
