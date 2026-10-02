import 'dart:async';

import 'package:flutter/foundation.dart';

import '../data/repositories/connectivity_repository.dart';

class ConnectivityProvider extends ChangeNotifier {
  ConnectivityProvider(this._repository);

  final ConnectivityRepository _repository;
  StreamSubscription<bool>? _subscription;
  bool _disposed = false;

  bool isOnline = true;

  Future<void> initialize() async {
    _setOnline(await _repository.checkIsOnline());
    if (_disposed) return;
    _subscription ??= _repository.statusChanges.listen(_setOnline);
  }

  void _setOnline(bool value) {
    if (_disposed || value == isOnline) return;
    isOnline = value;
    notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    unawaited(_subscription?.cancel());
    super.dispose();
  }
}
