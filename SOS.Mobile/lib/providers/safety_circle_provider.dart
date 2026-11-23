import 'package:flutter/foundation.dart';

import '../data/repositories/cached_safety_circle_repository.dart';
import '../data/repositories/safety_circle_repository.dart';
import '../models/app_failure.dart';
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
  bool _disposed = false;
  bool _verified = false;
  DateTime? fetchedAt;
  String? error;
  int _revision = 0;
  Future<void>? _loadFuture;
  final Set<String> _consentPending = {};
  SafetyCircleDisplayCache? get _cache =>
      _repository is SafetyCircleDisplayCache
      ? _repository as SafetyCircleDisplayCache
      : null;
  bool get verified => _verified && (_cache?.isFresh(fetchedAt) ?? true);
  bool consentPending(String circleId) => _consentPending.contains(circleId);
  bool _current(int revision) => !_disposed && revision == _revision;
  void _notify() {
    if (!_disposed) notifyListeners();
  }

  Future<void> load({bool force = false}) {
    if (_disposed || busy) return Future.value();
    if (_loadFuture != null) return _loadFuture!;
    if (!force && verified) return Future.value();
    final pending = _load();
    _loadFuture = pending;
    return pending.whenComplete(() {
      if (identical(_loadFuture, pending)) _loadFuture = null;
    });
  }

  Future<void> refreshFromRealtime() async {
    if (_disposed) return;
    final currentLoad = _loadFuture;
    if (currentLoad != null) await currentLoad;
    if (_disposed || busy) return;
    await load(force: true);
  }

  Future<void> _load() async {
    final revision = _revision;
    loading = true;
    error = null;
    _notify();
    try {
      if (ownCircle == null && _cache != null) {
        try {
          final snapshot = await _cache!.readDisplayCache();
          if (!_current(revision)) return;
          if (snapshot != null) {
            ownCircle = snapshot.own;
            memberships = snapshot.memberships;
            fetchedAt = snapshot.fetchedAt;
            _notify();
          }
        } catch (_) {
          // Local storage failure must not prevent a remote refresh.
          error = 'Local cache is unavailable. Refreshing from the server.';
        }
      }
      if (!_current(revision)) return;
      OwnSafetyCircle? own;
      List<SafetyCircleMembership>? joined;
      Object? failure;
      void recordFailure(Object e) {
        // Do not hide access revocation behind another request's timeout/cancellation.
        if (failure is AppFailure &&
            (failure as AppFailure).kind == FailureKind.unauthorized) {
          return;
        }
        failure = e;
      }

      await Future.wait([
        () async {
          try {
            own = await _repository.getOwnCircle();
          } catch (e) {
            recordFailure(e);
          }
        }(),
        () async {
          try {
            joined = await _repository.getMemberships();
          } catch (e) {
            recordFailure(e);
          }
        }(),
      ]);
      if (!_current(revision)) return;
      if (own != null) ownCircle = own;
      if (joined != null) memberships = joined!;
      _verified = failure == null;
      if (failure is AppFailure &&
          (failure as AppFailure).kind == FailureKind.unauthorized) {
        // Revoked access is not a usable offline snapshot.
        ownCircle = null;
        memberships = const [];
        await _cache?.invalidateDisplayCache();
        if (!_current(revision)) return;
      }
      error = failure == null || failure is BackgroundReadDeferred
          ? null
          : _updateError;
      if (failure == null && own != null && joined != null) {
        fetchedAt = DateTime.now();
        _notify();
        try {
          await _cache?.saveDisplayCache(
            SafetyCircleSnapshot(own!, joined!, fetchedAt!),
            () => _current(revision),
          );
        } catch (_) {
          if (_current(revision)) {
            error = 'Updated online, but unable to save the offline cache.';
          }
        }
      }
    } catch (_) {
      if (_current(revision)) error = _updateError;
    } finally {
      if (_current(revision)) {
        loading = false;
        _notify();
      }
    }
  }

  Future<void> changeConsent(String circleId, bool consent) async {
    if (busy || !_consentPending.add(circleId)) return;
    final mutationRevision = _revision + 1;
    try {
      await _mutate(
        () async {
          final confirmed = await _repository.updateConsent(circleId, consent);
          return confirmed;
        },
        apply: (value) {
          memberships = memberships
              .map(
                (item) => item.id == circleId
                    ? item.withConsent(value as bool)
                    : item,
              )
              .toList();
        },
      );
    } catch (_) {
      // _mutate exposes the failure through provider state for the consent UI.
    } finally {
      if (_current(mutationRevision)) {
        _consentPending.remove(circleId);
        _notify();
      }
    }
  }

  Future<SafetyCircleMemberPreview> previewCode(String code) =>
      _repository.previewCode(code);
  Future<void> addMemberByCode(String code) =>
      _mutate(() => _repository.addMemberByCode(code));
  Future<SafetyCircleJoinPreview> getJoinPreview(String code) =>
      _repository.getJoinPreview(code);
  Future<void> requestToJoin(String code) =>
      _mutate(() => _repository.requestToJoin(code));
  Future<void> updateName(String memberId, String name) => _mutate(
    () => _repository.updateName(memberId, name),
    apply: (_) {
      _changeOwnMembers(
        (members) => members
            .map(
              (person) => person.memberId != memberId
                  ? person
                  : CirclePerson(
                      id: person.id,
                      name: person.name,
                      memberId: person.memberId,
                      evocativeName: name,
                      userType: person.userType,
                      phoneNumber: person.phoneNumber,
                      dateOfBirth: person.dateOfBirth,
                      gender: person.gender,
                      address: person.address,
                      status: person.status,
                      locationSharingConsent: person.locationSharingConsent,
                      avatarUrl: person.avatarUrl,
                    ),
            )
            .toList(),
      );
    },
  );
  Future<void> deleteMember(String memberId) => _mutate(
    () => _repository.deleteMember(memberId),
    apply: (_) {
      _changeOwnMembers(
        (members) =>
            members.where((person) => person.memberId != memberId).toList(),
      );
    },
  );
  Future<void> reviewRequest(String memberId, bool approve) =>
      _mutate(() => _repository.reviewRequest(memberId, approve));

  void _changeOwnMembers(
    List<CirclePerson> Function(List<CirclePerson>) change,
  ) {
    final own = ownCircle;
    if (own == null) return;
    ownCircle = OwnSafetyCircle(
      id: own.id,
      name: own.name,
      owner: own.owner,
      connectionCode: own.connectionCode,
      members: change(own.members),
    );
  }

  Future<void> _mutate(
    Future<Object?> Function() action, {
    void Function(Object?)? apply,
  }) async {
    if (_disposed || busy) {
      throw StateError('A Safety Circle change is already in progress.');
    }
    final previousVerified = _verified;
    final previousFetchedAt = fetchedAt;
    final previousError = error;
    final revision = ++_revision;
    _loadFuture = null;
    loading = false;
    busy = true;
    error = null;
    _notify();
    try {
      final value = await action();
      if (!_current(revision)) throw StateError('Session changed.');
      await _cache?.invalidateDisplayCache();
      if (!_current(revision)) throw StateError('Session changed.');
      _verified = false;
      fetchedAt = null;
      apply?.call(value);
      // Publish confirmed changes before fetching a fresh, complete snapshot.
      _notify();
      await _load();
      if (!_current(revision)) throw StateError('Session changed.');
    } catch (_) {
      if (_current(revision)) {
        _verified = previousVerified;
        fetchedAt = previousFetchedAt;
        error = previousError;
      }
      rethrow;
    } finally {
      if (_current(revision)) {
        busy = false;
        _notify();
      }
    }
  }

  void clearSession() {
    _revision++;
    _loadFuture = null;
    _verified = false;
    fetchedAt = null;
    ownCircle = null;
    memberships = const [];
    loading = false;
    busy = false;
    _consentPending.clear();
    error = null;
    _notify();
  }

  @override
  void dispose() {
    _disposed = true;
    _revision++;
    super.dispose();
  }
}
