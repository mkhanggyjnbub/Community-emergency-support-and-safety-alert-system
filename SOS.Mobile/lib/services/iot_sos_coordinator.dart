import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';

import '../models/sos_close_reason.dart';
import '../providers/sos_provider.dart';
import 'iot_ble_gateway.dart';

/// App-owned listener: no dependency on the IoT screen or a BuildContext.
class IotSosCoordinator {
  IotSosCoordinator({
    required IotBleGateway gateway,
    required SosProvider sos,
    required Future<SosCloseReason?> Function() confirmStop,
  }) : _gateway = gateway,
       _sos = sos,
       _confirmStop = confirmStop;

  final IotBleGateway _gateway;
  final SosProvider _sos;
  final Future<SosCloseReason?> Function() _confirmStop;
  StreamSubscription<Map<Object?, Object?>>? _subscription;
  final Set<String> _seen = {};
  String? _sessionTag;
  String? _owner;
  String? _pendingCommand;
  String? _stopFor;
  bool _starting = false;
  bool _confirming = false;
  bool _foreground = true;
  bool _disposed = false;
  bool _bound = false;
  bool _workflowRunning = false;
  int _revision = 0;

  void start() {
    _sos.addListener(_onSosChanged);
    _subscription = _gateway.events.listen(
      _receive,
      onError: (Object error) {
        if (error is! MissingPluginException) {
          debugPrint('IoT SOS signal listener is unavailable.');
        }
      },
    );
  }

  void bindSession(String? tag, String? owner) {
    if (_disposed || _bound && tag == _sessionTag && owner == _owner) return;
    _bound = true;
    _sessionTag = tag;
    _owner = owner;
    _revision++;
    _pendingCommand = null;
    _stopFor = null;
    _seen.clear();
    _workflowRunning = false;
    unawaited(_invoke('bindSosSession', {'sessionTag': tag}));
  }

  void setForeground(bool foreground) {
    _foreground = foreground;
    if (foreground) _drain();
  }

  bool get _ready =>
      _owner != null &&
      _sos.initializedOwnerUserId == _owner &&
      _sos.readyForPrefetch;

  void _receive(Map<Object?, Object?> event) {
    if (_disposed ||
        event['type'] != 'signal' ||
        _sessionTag == null ||
        event['sessionTag'] != _sessionTag) {
      return;
    }
    final id = event['id'];
    final command = event['command'];
    if (id is! String ||
        command != 'ACTIVE' && command != 'RESET' ||
        !_seen.add(id)) {
      return;
    }
    if (_seen.length > 128) _seen.remove(_seen.first);
    _pendingCommand = command as String;
    if (command == 'ACTIVE') {
      // A new ON request supersedes a stop awaiting confirmation.
      _stopFor = null;
      _revision++;
    }
    _drain();
  }

  void _onSosChanged() {
    if (_ready) {
      final running =
          _sos.isSosActive ||
          _sos.canCancel ||
          _sos.triggerState == SosTriggerState.saving;
      if (running != _workflowRunning) {
        _workflowRunning = running;
        _syncDevice(running);
      }
    }
    if (_stopFor != null && (!_sos.isSosActive || _sos.lastSosId != _stopFor)) {
      _stopFor = null;
    }
    _drain();
  }

  void _drain() {
    if (_disposed || !_ready) return;
    final command = _pendingCommand;
    if (command == 'RESET') {
      if (_sos.canCancel) {
        _pendingCommand = null;
        _sos.cancelCountdown();
        _report('SOS countdown cancelled.');
      } else if (_sos.triggerState != SosTriggerState.saving &&
          !_sos.isStoppingSos) {
        _pendingCommand = null;
        if (_sos.isSosActive) {
          _stopFor = _sos.lastSosId;
          _report('Unlock the phone to confirm stopping SOS.');
        } else {
          _report('No active SOS to stop.');
        }
      }
    } else if (command == 'ACTIVE' && !_starting && !_sos.isStoppingSos) {
      _pendingCommand = null;
      if (_sos.isSosActive ||
          _sos.canCancel ||
          _sos.triggerState == SosTriggerState.saving) {
        // Ignore repeated ON while the shared SOS workflow is already running.
        _report('SOS is already active or starting.');
      } else {
        _starting = true;
        _report('Starting SOS…', releaseWake: false);
        unawaited(_activate(_sessionTag));
      }
    }
    if (_stopFor != null &&
        _foreground &&
        !_confirming &&
        !_sos.isStoppingSos) {
      _confirming = true;
      unawaited(_stop(_stopFor!, _sessionTag, _revision));
    }
  }

  Future<void> _activate(String? session) async {
    try {
      await _sos.startTrigger();
      if (_disposed || session != _sessionTag) return;
      _report(
        _stopFor != null
            ? 'Unlock the phone to confirm stopping SOS.'
            : _sos.isSosActive
            ? 'SOS saved on this phone. Check SOS tracking for delivery.'
            : _sos.errorMessage ?? 'SOS countdown cancelled.',
      );
    } catch (_) {
      if (!_disposed && session == _sessionTag) {
        _report('Unable to start SOS. Open the app and retry.');
      }
    } finally {
      _starting = false;
      _drain();
    }
  }

  Future<void> _stop(String id, String? session, int revision) async {
    try {
      final reason = await _confirmStop();
      if (_disposed ||
          session != _sessionTag ||
          revision != _revision ||
          _stopFor != id ||
          !_sos.isSosActive ||
          _sos.lastSosId != id) {
        return;
      }
      _stopFor = null;
      if (reason == null) {
        _syncDevice(true);
        _report('SOS remains active.');
        return;
      }
      await _sos.stopActiveSos(
        reasonCode: reason.code,
        reasonDetail: reason.detail,
      );
      if (_disposed || session != _sessionTag) return;
      _report(
        _sos.syncErrorMessage ??
            'SOS stop saved. Check SOS tracking for delivery.',
      );
    } catch (_) {
      if (!_disposed && session == _sessionTag) {
        _stopFor = null;
        _report('Unable to stop SOS. Open SOS tracking and retry.');
      }
    } finally {
      _confirming = false;
      _drain();
    }
  }

  void _report(String message, {bool releaseWake = true}) {
    unawaited(
      _invoke('reportSosStatus', {
        'sessionTag': _sessionTag,
        'message': message,
        'releaseWake': releaseWake,
      }),
    );
  }

  void _syncDevice(bool active) {
    unawaited(
      _invoke('syncSosState', {'sessionTag': _sessionTag, 'active': active}),
    );
  }

  Future<void> _invoke(String method, Map<String, Object?> args) async {
    try {
      await _gateway.invoke(method, args);
    } on MissingPluginException {
      // No native BLE implementation on non-Android targets.
    } catch (_) {
      debugPrint('Unable to update IoT SOS connection status.');
    }
  }

  void dispose() {
    _disposed = true;
    _sos.removeListener(_onSosChanged);
    unawaited(_subscription?.cancel());
  }
}
