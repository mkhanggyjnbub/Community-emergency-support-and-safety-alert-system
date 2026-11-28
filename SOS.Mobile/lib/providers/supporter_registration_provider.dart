import 'dart:async';
import 'package:flutter/foundation.dart';
import '../services/signalr_service.dart';
import '../data/repositories/supporter_registration_repository.dart';
import '../models/supporter_registration.dart';
import '../models/app_failure.dart';
import 'session_provider.dart';

class SupporterRegistrationProvider extends ChangeNotifier {
  SupporterRegistrationProvider(
    this.repository,
    this.session, {
    SignalRService? realtime,
  }) {
    version = session.sessionVersion;
    session.addListener(_changed);
    if (realtime != null) {
      _subscriptions.add(
        realtime.onSupporterRegistrationChanged((_) => _queueRefresh()),
      );
      _subscriptions.add(realtime.onDomainReconnected(_queueRefresh));
    }
  }
  final List<void Function()> _subscriptions = [];
  Timer? _refreshTimer;
  bool _refreshPending = false;
  void _queueRefresh() {
    if (disposed || !session.canUseRemoteServices) return;
    _refreshPending = true;
    _refreshTimer?.cancel();
    _refreshTimer = Timer(const Duration(milliseconds: 250), () {
      if (disposed || busy || !session.canUseRemoteServices) return;
      _refreshPending = false;
      unawaited(load());
    });
  }

  final SupporterRegistrationRepository repository;
  final SessionProvider session;
  SupporterRegistrationState? state;
  String? error;
  bool busy = false, disposed = false;
  int version = 0, generation = 0;
  void _notify() {
    if (!disposed) notifyListeners();
  }

  void _changed() {
    if (version == session.sessionVersion) return;
    version = session.sessionVersion;
    _refreshTimer?.cancel();
    _refreshPending = false;
    generation++;
    state = null;
    error = null;
    busy = false;
    _notify();
  }

  Future<bool> load({String? reason}) async {
    if (busy) return false;
    final request = ++generation, ownerVersion = session.sessionVersion;
    bool current() =>
        !disposed &&
        request == generation &&
        ownerVersion == session.sessionVersion;
    busy = true;
    error = null;
    _notify();
    try {
      if (!session.canUseRemoteServices) {
        throw const AppFailure(
          FailureKind.unauthorized,
          'Sign in online before applying.',
        );
      }
      if (reason != null) {
        if (state?.canApply != true) return false;
        if (reason.trim().length > 1000) {
          throw const AppFailure(
            FailureKind.validation,
            'Your reason must be no longer than 1000 characters.',
          );
        }
        await repository.create(reason);
        if (!current()) return false;
      }
      final result = await repository.state();
      if (!current()) return false;
      state = result;
      return true;
    } catch (e) {
      if (current()) {
        error = e is AppFailure
            ? e.message
            : 'The request could not be completed. Refresh your application status before retrying.';
      }
      return false;
    } finally {
      if (current()) {
        busy = false;
        _notify();
        if (_refreshPending) _queueRefresh();
      }
    }
  }

  @override
  void dispose() {
    disposed = true;
    _refreshTimer?.cancel();
    for (final unsubscribe in _subscriptions) {
      unsubscribe();
    }
    generation++;
    session.removeListener(_changed);
    super.dispose();
  }
}
