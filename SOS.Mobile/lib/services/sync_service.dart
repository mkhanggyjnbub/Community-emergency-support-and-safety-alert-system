import 'dart:async';

class SyncService {
  SyncService({
    this.connectivityChanges,
    this.retryDelay = const Duration(seconds: 6),
  });

  final Stream<bool>? connectivityChanges;
  final Duration retryDelay;
  Future<void> Function()? _operation;
  bool Function()? _shouldSynchronize;
  StreamSubscription<bool>? _connectivitySubscription;
  Timer? _retryTimer;
  Future<void>? _inFlight;
  int _generation = 0;
  bool _disposed = false;

  void start({
    required Future<void> Function() operation,
    required bool Function() shouldSynchronize,
  }) {
    _operation = operation;
    _shouldSynchronize = shouldSynchronize;
    _connectivitySubscription ??= connectivityChanges?.listen((online) {
      if (online) unawaited(synchronize());
    });
  }

  Future<void> synchronize() {
    if (_disposed || !(_shouldSynchronize?.call() ?? false)) {
      return Future.value();
    }
    final running = _inFlight;
    if (running != null) return running;
    _retryTimer?.cancel();
    _retryTimer = null;
    final generation = _generation;
    final pending = _run(generation);
    _inFlight = pending;
    return pending;
  }

  Future<void> _run(int generation) async {
    try {
      await _operation?.call();
    } finally {
      if (generation == _generation) _inFlight = null;
    }
  }

  void scheduleRetry({Duration? delay}) {
    _retryTimer?.cancel();
    if (_disposed || !(_shouldSynchronize?.call() ?? false)) return;
    _retryTimer = Timer(delay ?? retryDelay, () => unawaited(synchronize()));
  }

  void cancelRetry() {
    _retryTimer?.cancel();
    _retryTimer = null;
  }

  void invalidate() {
    _generation++;
    _inFlight = null;
    cancelRetry();
  }

  void dispose() {
    _disposed = true;
    cancelRetry();
    unawaited(_connectivitySubscription?.cancel());
  }
}
