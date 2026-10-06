import 'package:flutter/foundation.dart';

import '../data/repositories/safety_circle_repository.dart';
import '../models/safety_circle_model.dart';
import '../services/live_location_sharing_service.dart';

class SafetyCircleProvider extends ChangeNotifier {
  SafetyCircleProvider(this._repository, this.liveSharing);

  static const _updateError =
      'Unable to update Safety Circle. Please try again.';

  final SafetyCircleRepository _repository;
  final LiveLocationSharingService liveSharing;
  OwnSafetyCircle? ownCircle;
  List<SafetyCircleMembership> memberships = const [];
  bool loading = false;
  bool busy = false;
  String? error;
  int _revision = 0;
  final Set<String> _consentPending = {};

  bool consentPending(String circleId) => _consentPending.contains(circleId);

  Future<void> load() async {
    if (loading) return;
    loading = true;
    final revision = _revision;
    error = null;
    notifyListeners();
    OwnSafetyCircle? refreshedOwnCircle;
    List<SafetyCircleMembership>? refreshedMemberships;
    var overviewFailed = false;
    var membershipsFailed = false;

    Future<void> refreshOverview() async {
      try {
        refreshedOwnCircle = await _repository.getOwnCircle();
      } catch (_) {
        overviewFailed = true;
      }
    }

    Future<void> refreshMemberships() async {
      try {
        refreshedMemberships = await _repository.getMemberships();
      } catch (_) {
        membershipsFailed = true;
      }
    }

    try {
      await Future.wait<void>([refreshOverview(), refreshMemberships()]);
      if (revision == _revision) {
        if (refreshedOwnCircle != null) ownCircle = refreshedOwnCircle;
        if (refreshedMemberships != null) memberships = refreshedMemberships!;
        error = overviewFailed
            ? 'Unable to update your Safety Circle. Please try again.'
            : membershipsFailed
                ? 'Unable to update other Safety Circles. Please try again.'
                : null;
      }
    } catch (_) {
      if (revision == _revision) {
        error = _updateError;
      }
    } finally {
      if (revision == _revision) {
        loading = false;
        notifyListeners();
      }
    }
  }

  Future<void> changeConsent(String circleId, bool consent) async {
    if (!_consentPending.add(circleId)) return;
    final revision = _revision;
    error = null;
    notifyListeners();
    try {
      final confirmed = await _repository.updateConsent(circleId, consent);
      if (revision != _revision) return;
      memberships = memberships
          .map(
            (item) => item.id == circleId ? item.withConsent(confirmed) : item,
          )
          .toList();
    } catch (_) {
      if (revision == _revision) {
        error = _updateError;
      }
    } finally {
      if (revision == _revision) {
        _consentPending.remove(circleId);
        notifyListeners();
      }
    }
  }

  Future<SafetyCircleMemberPreview> previewCode(String code) =>
      _repository.previewCode(code);

  Future<void> addMemberByCode(String code) =>
      _mutate(() => _repository.addMemberByCode(code));
  Future<void> updateName(String memberId, String name) =>
      _mutate(() => _repository.updateName(memberId, name));
  Future<void> deleteMember(String memberId) =>
      _mutate(() => _repository.deleteMember(memberId));
  Future<void> reviewRequest(String memberId, bool approve) =>
      _mutate(() => _repository.reviewRequest(memberId, approve));

  Future<void> _mutate(Future<void> Function() action) async {
    if (busy) {
      throw StateError('A Safety Circle change is already in progress.');
    }
    busy = true;
    final revision = _revision;
    error = null;
    notifyListeners();
    try {
      await action();
      final own = await _repository.getOwnCircle();
      final joined = await _repository.getMemberships();
      if (revision != _revision) throw StateError('Session changed.');
      ownCircle = own;
      memberships = joined;
    } catch (_) {
      if (revision == _revision) {
        error = _updateError;
      }
      rethrow;
    } finally {
      if (revision == _revision) {
        busy = false;
        notifyListeners();
      }
    }
  }

  void clearSession() {
    _revision++;
    ownCircle = null;
    memberships = const [];
    loading = false;
    busy = false;
    _consentPending.clear();
    error = null;
    notifyListeners();
  }
}
