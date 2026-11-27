import 'package:flutter/services.dart';

abstract interface class IotBleGateway {
  Stream<Map<Object?, Object?>> get events;
  Future<Map<Object?, Object?>> invoke(
    String method, [
    Map<String, Object?>? args,
  ]);
}

class AndroidIotBleGateway implements IotBleGateway {
  static const _methods = MethodChannel('community_sos/iot/methods');
  static const _events = EventChannel('community_sos/iot/events');
  // One native EventChannel subscription, shared by the app coordinator and UI.
  static final _sharedEvents = _events
      .receiveBroadcastStream()
      .where((event) => event is Map)
      .map((event) => Map<Object?, Object?>.from(event as Map));

  @override
  Stream<Map<Object?, Object?>> get events => _sharedEvents;

  @override
  Future<Map<Object?, Object?>> invoke(
    String method, [
    Map<String, Object?>? args,
  ]) async =>
      await _methods.invokeMapMethod<Object?, Object?>(method, args) ?? {};
}
