import 'package:connectivity_plus/connectivity_plus.dart';

abstract interface class ConnectivityRepository {
  Future<bool> checkIsOnline();

  Stream<bool> get statusChanges;
}

class DeviceConnectivityRepository implements ConnectivityRepository {
  DeviceConnectivityRepository({Connectivity? connectivity})
    : _connectivity = connectivity ?? Connectivity();

  final Connectivity _connectivity;

  @override
  Future<bool> checkIsOnline() async =>
      _isOnline(await _connectivity.checkConnectivity());

  @override
  Stream<bool> get statusChanges =>
      _connectivity.onConnectivityChanged.map(_isOnline).distinct();

  static bool _isOnline(List<ConnectivityResult> results) =>
      results.any((result) => result != ConnectivityResult.none);
}
