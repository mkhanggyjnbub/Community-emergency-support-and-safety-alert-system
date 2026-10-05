import 'package:flutter/foundation.dart';

import '../data/repositories/safety_circle_repository.dart';
import '../models/safety_circle_model.dart';
import '../services/live_location_sharing_service.dart';

class SafetyCircleProvider extends ChangeNotifier {
  SafetyCircleProvider(this._repository, this.liveSharing);

  final SafetyCircleRepository _repository;
  final LiveLocationSharingService liveSharing;
  OwnSafetyCircle? ownCircle;
  List<SafetyCircleMembership> memberships = const [];
  bool loading = false;
  String? error;
  final Set<String> _consentPending = {};

  bool consentPending(String circleId) => _consentPending.contains(circleId);

  Future<void> load() async {
    if (loading) return;
    loading = true;
    error = null;
    notifyListeners();
    try {
      ownCircle = await _repository.getOwnCircle();
      memberships = await _repository.getMemberships();
    } catch (failure) {
      error = failure.toString();
    } finally {
      loading = false;
      notifyListeners();
    }
  }

  Future<void> changeConsent(String circleId, bool consent) async {
    if (!_consentPending.add(circleId)) return;
    error = null;
    notifyListeners();
    try {
      final confirmed = await _repository.updateConsent(circleId, consent);
      memberships = memberships.map((item) =>
          item.id == circleId ? item.withConsent(confirmed) : item).toList();
    } catch (failure) {
      error = failure.toString();
    } finally {
      _consentPending.remove(circleId);
      notifyListeners();
    }
  }

  void clearSession() {
    ownCircle = null;
    memberships = const [];
    error = null;
    notifyListeners();
  }
}
