import 'package:flutter/foundation.dart';
import 'dart:async';
import '../services/signalr_service.dart';
import '../data/repositories/support_assignment_repository.dart';
import '../models/support_assignment.dart';
import '../models/app_failure.dart';
import 'session_provider.dart';

class SupportAssignmentProvider extends ChangeNotifier {
  SupportAssignmentProvider(
    this.repository,
    this.session, {
    SignalRService? realtime,
  }) {
    _version = session.sessionVersion;
    session.addListener(_sessionChanged);
    if (realtime != null) {
      _subscriptions.add(
        realtime.subscribeNotifications((arguments) {
          final value = arguments?.firstOrNull;
          if (value is Map &&
              value['notificationType'] == 'support_assignment') {
            unawaited(load());
          }
        }),
      );
      _subscriptions.add(
        realtime.subscribeRescueUpdates((_) => unawaited(load())),
      );
      _subscriptions.add(realtime.onDomainReconnected(() => unawaited(load())));
    }
  }
  final List<RealtimeSubscription> _subscriptions = [];
  final SupportAssignmentRepository repository;
  final SessionProvider session;
  List<SupportAssignment> requests = const [];
  String? error;
  bool loading = false, _disposed = false;
  int _generation = 0, _version = 0;
  final Set<String> responding = {};
  bool get online =>
      session.canUseRemoteServices &&
      session.currentUser?.userType == 'Supporter';
  void _notify() {
    if (!_disposed) notifyListeners();
  }

  void _sessionChanged() {
    if (_version == session.sessionVersion && online) return;
    _version = session.sessionVersion;
    _generation++;
    requests = const [];
    loading = false;
    responding.clear();
    error = null;
    _notify();
  }

  Future<void> load() async {
    if (loading || responding.isNotEmpty || !online) return;
    final generation = ++_generation;
    loading = true;
    error = null;
    _notify();
    try {
      final result = await repository.pending();
      if (!_disposed && generation == _generation) requests = result;
    } catch (e) {
      if (!_disposed && generation == _generation) {
        error = e is AppFailure
            ? e.message
            : 'Could not load Dispatcher requests. Please refresh.';
      }
    } finally {
      if (!_disposed && generation == _generation) {
        loading = false;
        _notify();
      }
    }
  }

  Future<bool> respond(String id, bool accept) async {
    if (!online || loading || !responding.add(id)) return false;
    final generation = _generation;
    error = null;
    _notify();
    try {
      await repository.respond(id, accept);
      if (_disposed || generation != _generation) return false;
      requests = requests.where((a) => a.id != id).toList(growable: false);
      return true;
    } catch (e) {
      if (!_disposed && generation == _generation) {
        error = e is AppFailure
            ? e.message
            : 'Could not answer this request. Refresh before retrying.';
      }
      return false;
    } finally {
      if (!_disposed && generation == _generation) {
        responding.remove(id);
        _notify();
      }
    }
  }

  @override
  void dispose() {
    _disposed = true;
    _generation++;
    session.removeListener(_sessionChanged);
    for (final unsubscribe in _subscriptions) {
      unsubscribe();
    }
    super.dispose();
  }
}
