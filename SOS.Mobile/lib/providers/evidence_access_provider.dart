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
      repository.requests(),
      repository.grants(),
    ]);
    requests = values[0] as List<EvidenceAccessRequestModel>;
    grants = values[1] as List<EvidenceAccessGrantModel>;
  });

  Future<bool> sendOtp(String requestId) =>
      _run(() => repository.sendOtp(requestId), refresh: false);
  Future<bool> approve(String requestId, String otp) => _run(() async {
    await repository.approve(requestId, otp);
    await _reload();
  });
  Future<bool> reject(String requestId) => _run(() async {
    await repository.reject(requestId);
    await _reload();
  });
  Future<bool> revoke(String grantId) => _run(() async {
    await repository.revoke(grantId);
    await _reload();
  });

  Future<void> _reload() async {
    requests = await repository.requests();
    grants = await repository.grants();
  }

  Future<bool> _run(
    Future<void> Function() action, {
    bool refresh = true,
  }) async {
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
