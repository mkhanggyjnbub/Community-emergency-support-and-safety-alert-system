import 'package:flutter/foundation.dart';

import '../data/repositories/violation_behavior_repository.dart';
import '../models/app_failure.dart';
import '../models/violation_behavior_model.dart';
import '../services/signalr_service.dart';

enum ViolationBehaviorStatus { idle, loading, ready, error }

class ViolationBehaviorProvider extends ChangeNotifier {
  ViolationBehaviorProvider(this._repository, {SignalRService? realtime}) {
    if (realtime != null) {
      _realtimeSubscriptions.add(
        realtime.onViolationCatalogChanged((_) => _refreshIfLoaded()),
      );
      _realtimeSubscriptions.add(
        realtime.onDomainReconnected(_refreshIfLoaded),
      );
    }
  }

  final ViolationBehaviorRepository _repository;
  final List<RealtimeSubscription> _realtimeSubscriptions = [];
  int _requestId = 0;
  bool _disposed = false;

  ViolationBehaviorStatus status = ViolationBehaviorStatus.idle;
  List<ViolationBehaviorModel> items = const [];
  String? errorMessage;
  String? search;
  String? severity;
  String? audience;

  Future<void> load({
    String? search,
    String? severity,
    String? audience,
  }) async {
    final normalizedSearch = search?.trim();
    final normalizedSeverity = severity?.trim().toLowerCase();
    final requestId = ++_requestId;
    this.search = normalizedSearch?.isEmpty == true ? null : normalizedSearch;
    this.severity = normalizedSeverity?.isEmpty == true
        ? null
        : normalizedSeverity;
    this.audience = audience?.trim().toLowerCase();
    status = ViolationBehaviorStatus.loading;
    errorMessage = null;
    _notify();

    try {
      final result = await _repository.list(
        search: this.search,
        severity: this.severity,
        audience: this.audience,
      );
      if (_disposed || requestId != _requestId) return;
      items = result.items
          .where((item) => item.isActive)
          .toList(growable: false);
      status = ViolationBehaviorStatus.ready;
    } on AppFailure catch (failure) {
      if (_disposed || requestId != _requestId) return;
      items = const [];
      errorMessage = failure.message;
      status = ViolationBehaviorStatus.error;
    } catch (_) {
      if (_disposed || requestId != _requestId) return;
      items = const [];
      errorMessage = 'Unable to load violation behaviors.';
      status = ViolationBehaviorStatus.error;
    }
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _refreshIfLoaded() {
    if (_disposed || status == ViolationBehaviorStatus.idle) return;
    load(search: search, severity: severity, audience: audience);
  }

  @override
  void dispose() {
    _disposed = true;
    _requestId++;
    for (final unsubscribe in _realtimeSubscriptions) {
      unsubscribe();
    }
    _realtimeSubscriptions.clear();
    super.dispose();
  }
}
