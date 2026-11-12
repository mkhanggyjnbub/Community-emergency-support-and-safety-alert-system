import 'dart:async';

import 'package:connectivity_plus/connectivity_plus.dart';
import 'package:flutter/services.dart';

import '../models/live_device_status.dart';

/// Uses public OS APIs without requesting additional runtime permissions.
class LiveDeviceStatusService {
  static const channel = MethodChannel('community_emergency_sos/live_location');
  final Connectivity _connectivity = Connectivity();
  LiveDeviceStatus? _cached;

  Future<LiveDeviceStatus?> capture({required bool shareWifiSsid}) async {
    final now = DateTime.now();
    final cached = _cached;
    if (cached != null &&
        cached.wifiSsidConsent == shareWifiSsid &&
        now.difference(cached.capturedAt) < const Duration(seconds: 15)) {
      return cached;
    }
    Map<String, dynamic> native = {};
    try {
      native =
          await channel
              .invokeMapMethod<String, dynamic>('deviceStatus', {
                'shareWifiSsid': shareWifiSsid,
              })
              .timeout(const Duration(seconds: 3)) ??
          {};
    } on MissingPluginException {
      native = {'wifiSsidStatus': 'unsupported'};
    } on PlatformException {
      native = {'wifiSsidStatus': 'unavailable'};
    } on TimeoutException {
      native = {'wifiSsidStatus': 'unavailable'};
    }
    String? network;
    try {
      final connections = await _connectivity.checkConnectivity().timeout(
        const Duration(seconds: 2),
      );
      network = connections.contains(ConnectivityResult.wifi)
          ? 'wifi'
          : connections.contains(ConnectivityResult.mobile)
          ? 'mobile'
          : connections.contains(ConnectivityResult.ethernet)
          ? 'ethernet'
          : connections.contains(ConnectivityResult.none)
          ? 'none'
          : 'other';
    } on PlatformException {
      network = null;
    } on MissingPluginException {
      network = null;
    } on TimeoutException {
      network = null;
    }
    return _cached = LiveDeviceStatus.fromJson({
      ...native,
      'capturedAt': now.toUtc().toIso8601String(),
      'networkType': network,
      'wifiSsidConsent': shareWifiSsid,
      'wifiSsidStatus': !shareWifiSsid
          ? 'notShared'
          : network != 'wifi'
          ? 'notConnected'
          : native['wifiSsidStatus'] ?? 'unavailable',
    });
  }

  void clear() => _cached = null;
}
