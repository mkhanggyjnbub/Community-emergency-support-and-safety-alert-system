import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/connectivity_repository.dart';

class ConnectivityProvider extends ChangeNotifier {
  ConnectivityProvider([ConnectivityRepository? repository])
    : _repository = repository ?? DeviceConnectivityRepository();

  final ConnectivityRepository _repository;
  final StreamController<bool> _statusController =
      StreamController<bool>.broadcast(sync: true);
  StreamSubscription<bool>? _subscription;
  bool _disposed = false;

  bool isOnline = true;
  Stream<bool> get statusChanges => _statusController.stream;

  Future<void> initialize() async {
    _setOnline(await _repository.checkIsOnline());
    if (_disposed) return;
    _subscription ??= _repository.statusChanges.listen(_setOnline);
  }

  void _setOnline(bool value) {
    if (_disposed || value == isOnline) return;
    isOnline = value;
    _statusController.add(value);
    notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    unawaited(_subscription?.cancel());
    unawaited(_statusController.close());
    super.dispose();
  }
}
