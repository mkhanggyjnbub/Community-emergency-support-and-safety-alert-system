import 'package:flutter/foundation.dart';

import '../data/repositories/penalty_repository.dart';
import '../models/app_failure.dart';
import '../models/penalty_model.dart';
import '../services/signalr_service.dart';

enum PenaltyStatus { idle, loading, ready, error }

class PenaltyProvider extends ChangeNotifier {
  PenaltyProvider(this._repository, {SignalRService? realtime}) {
    if (realtime != null) {
      _realtimeSubscriptions.add(
        realtime.onPenaltyCatalogChanged((_) => _refreshIfLoaded()),
      );
      _realtimeSubscriptions.add(
        realtime.onViolationCatalogChanged((_) => _refreshIfLoaded()),
      );
      _realtimeSubscriptions.add(
        realtime.onDomainReconnected(_refreshIfLoaded),
      );
    }
  }

  final PenaltyRepository _repository;
  final List<RealtimeSubscription> _realtimeSubscriptions = [];
  int _requestId = 0;
  bool _disposed = false;

  PenaltyStatus status = PenaltyStatus.idle;
  List<PenaltyModel> items = const [];
  String? errorMessage;
  String? search;
  String? audience;

  Future<void> load({String? search, String? audience}) async {
    final normalized = search?.trim();
    final requestId = ++_requestId;
    this.search = normalized?.isEmpty == true ? null : normalized;
    this.audience = audience?.trim().toLowerCase();
    status = PenaltyStatus.loading;
    errorMessage = null;
    _notify();
    try {
      final result = await _repository.list(
        search: this.search,
        audience: this.audience,
      );
      if (_disposed || requestId != _requestId) return;
      items = result.items
          .where((item) => item.isActive)
          .toList(growable: false);
      status = PenaltyStatus.ready;
    } on AppFailure catch (failure) {
      if (_disposed || requestId != _requestId) return;
      items = const [];
      errorMessage = failure.message;
      status = PenaltyStatus.error;
    } catch (_) {
      if (_disposed || requestId != _requestId) return;
      items = const [];
      errorMessage = 'Unable to load penalties.';
      status = PenaltyStatus.error;
    }
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _refreshIfLoaded() {
    if (_disposed || status == PenaltyStatus.idle) return;
    load(search: search, audience: audience);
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
