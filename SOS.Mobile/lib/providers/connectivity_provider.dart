import 'dart:async';

<<<<<<< HEAD
import 'package:flutter/foundation.dart';

import '../data/repositories/connectivity_repository.dart';

class ConnectivityProvider extends ChangeNotifier {
  ConnectivityProvider(this._repository);

  final ConnectivityRepository _repository;
  StreamSubscription<bool>? _subscription;
  bool _disposed = false;
=======
import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/foundation.dart';

class ConnectivityProvider extends ChangeNotifier {
  ConnectivityProvider({Connectivity? connectivity})
    : _connectivity = connectivity ?? Connectivity();

  final Connectivity _connectivity;
  StreamSubscription<List<ConnectivityResult>>? _subscription;
>>>>>>> origin/develop

  bool isOnline = true;

  Future<void> initialize() async {
<<<<<<< HEAD
    _setOnline(await _repository.checkIsOnline());
    if (_disposed) return;
    _subscription ??= _repository.statusChanges.listen(_setOnline);
  }

  void _setOnline(bool value) {
    if (_disposed || value == isOnline) return;
    isOnline = value;
=======
    _setResults(await _connectivity.checkConnectivity());
    _subscription ??= _connectivity.onConnectivityChanged.listen(_setResults);
  }

  void _setResults(List<ConnectivityResult> results) {
    final next = results.any((result) => result != ConnectivityResult.none);
    if (next == isOnline) return;
    isOnline = next;
>>>>>>> origin/develop
    notifyListeners();
  }

  @override
  void dispose() {
<<<<<<< HEAD
    _disposed = true;
=======
>>>>>>> origin/develop
    unawaited(_subscription?.cancel());
    super.dispose();
  }
}
