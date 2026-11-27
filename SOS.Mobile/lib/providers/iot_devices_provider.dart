import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

import '../services/iot_ble_gateway.dart';

class IotDevice {
  const IotDevice(this.address, this.name, {this.rssi});
  final String address;
  final String name;
  final int? rssi;
}

class IotDevicesProvider extends ChangeNotifier {
  IotDevicesProvider(this._gateway);
  final IotBleGateway _gateway;
  StreamSubscription<Map<Object?, Object?>>? _subscription;
  bool _disposed = false;
  bool loading = true;
  bool busy = false;
  bool supported = true;
  String status = 'disconnected';
  String? address;
  String? signal;
  int? batteryPercentage;
  String? sosMessage;
  String? error;
  bool scanning = false;
  List<IotDevice> saved = const [];
  final Map<String, IotDevice> discovered = {};

  bool get connecting => status == 'connecting';
  bool get controlsBusy => loading || busy || connecting;

  Future<void> initialize() async {
    try {
      _subscription = _gateway.events.listen(_receive, onError: _fail);
      await refresh();
    } catch (e) {
      _fail(e);
    } finally {
      loading = false;
      _notify();
    }
  }

  Future<void> refresh() async {
    try {
      final state = await _gateway.invoke('getState');
      if (!_disposed) _receive(state);
    } catch (e) {
      _fail(e);
    }
  }

  Future<void> scan() => _run(() async {
    await _gateway.invoke('ensurePermissions');
    discovered.clear();
    _receive(await _gateway.invoke('scan'));
  });

  Future<void> connect(IotDevice device) => _run(() async {
    await _gateway.invoke('ensurePermissions');
    _receive(
      await _gateway.invoke('connect', {
        'address': device.address,
        'name': device.name,
      }),
    );
  });

  Future<void> disconnect() => _run(() async {
    _receive(await _gateway.invoke('disconnect'));
  });

  Future<void> forget(IotDevice device) => _run(() async {
    _receive(await _gateway.invoke('forget', {'address': device.address}));
  });

  Future<void> stopScan() => _run(() async {
    _receive(await _gateway.invoke('stopScan'));
  });

  Future<void> _run(Future<void> Function() action) async {
    if (_disposed || controlsBusy) return;
    busy = true;
    error = null;
    _notify();
    try {
      await action();
    } catch (e) {
      _fail(e);
    } finally {
      busy = false;
      _notify();
    }
  }

  void _receive(Map<Object?, Object?> event) {
    if (_disposed) return;
    if (event['type'] == 'device') {
      final id = event['address'] as String?;
      if (id != null) {
        discovered[id] = IotDevice(
          id,
          event['name'] as String? ?? 'BLE device',
          rssi: event['rssi'] as int?,
        );
      }
    } else if (event['type'] == 'state') {
      status = event['status'] as String? ?? 'disconnected';
      scanning = event['scanning'] == true;
      address = event['address'] as String?;
      signal = event['signal'] as String?;
      final battery = event['batteryPercentage'];
      batteryPercentage =
          status == 'connected' &&
              address != null &&
              battery is int &&
              battery >= 0 &&
              battery <= 100
          ? battery
          : null;
      sosMessage = event['sosMessage'] as String?;
      error = event['error'] as String?;
      saved = [
        for (final item in event['saved'] as List? ?? const [])
          if (item is Map && item['address'] is String)
            IotDevice(
              item['address'] as String,
              item['name'] as String? ?? 'ESP32',
            ),
      ];
    }
    _notify();
  }

  void _fail(Object e) {
    if (_disposed) return;
    if (e is MissingPluginException) {
      supported = false;
      error = 'IoT Bluetooth is currently supported on Android only.';
    } else {
      error = e is PlatformException
          ? e.message ?? e.code
          : 'Unable to access Bluetooth. Please retry.';
    }
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    unawaited(_subscription?.cancel());
    super.dispose();
  }
}
