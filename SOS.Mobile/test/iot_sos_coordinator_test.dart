import 'dart:async';

import 'package:community_emergency_sos/data/repositories/sos_repository.dart';
import 'package:community_emergency_sos/models/sos_close_reason.dart';
import 'package:community_emergency_sos/providers/sos_provider.dart';
import 'package:community_emergency_sos/services/iot_ble_gateway.dart';
import 'package:community_emergency_sos/services/iot_sos_coordinator.dart';
import 'package:community_emergency_sos/services/location_service.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';

class _Repository extends Mock implements SosRepository {}

class _Location extends Mock implements LocationService {}

class _Sos extends SosProvider {
  _Sos() : super(_Repository(), _Location()) {
    readyForPrefetch = true;
  }
  String? owner = 'user-a';
  int starts = 0;
  int stops = 0;
  int cancels = 0;
  Completer<void>? activation;
  String? closeCode;
  @override
  String? get initializedOwnerUserId => owner;
  @override
  Future<void> startTrigger({
    String? shortcut,
    bool? notifyContacts,
    bool? notifySafetyCircle,
    bool? useContactSettings,
    bool? autoRecordEvidence,
    int? countdownSecondsOverride,
  }) async {
    starts++;
    triggerState = SosTriggerState.countingDown;
    notifyListeners();
    if (activation != null) await activation!.future;
    if (triggerState != SosTriggerState.countingDown) return;
    isSosActive = true;
    lastSosId = 'sos-$starts';
    triggerState = SosTriggerState.saved;
    notifyListeners();
  }

  @override
  void cancelCountdown() {
    cancels++;
    triggerState = SosTriggerState.idle;
    notifyListeners();
  }

  @override
  Future<void> stopActiveSos({
    String reasonCode = 'safe',
    String? reasonDetail,
  }) async {
    stops++;
    closeCode = reasonCode;
    isSosActive = false;
    triggerState = SosTriggerState.idle;
    notifyListeners();
  }
}

class _Gateway implements IotBleGateway {
  final controller = StreamController<Map<Object?, Object?>>.broadcast(
    sync: true,
  );
  final reports = <String>[];
  final syncStates = <bool>[];
  @override
  Stream<Map<Object?, Object?>> get events => controller.stream;
  @override
  Future<Map<Object?, Object?>> invoke(
    String method, [
    Map<String, Object?>? args,
  ]) async {
    if (method == 'reportSosStatus') reports.add(args!['message'] as String);
    if (method == 'syncSosState') syncStates.add(args!['active'] as bool);
    return {};
  }

  void signal(
    String command, {
    String id = 'event-1',
    String tag = 'session-a',
  }) => controller.add({
    'type': 'signal',
    'id': id,
    'command': command,
    'sessionTag': tag,
  });
}

Future<void> _flush() async {
  await Future<void>.delayed(Duration.zero);
}

void main() {
  late _Sos sos;
  late _Gateway gateway;
  late IotSosCoordinator coordinator;
  late Completer<SosCloseReason?> confirmation;
  int dialogs = 0;

  setUp(() {
    sos = _Sos();
    gateway = _Gateway();
    dialogs = 0;
    confirmation = Completer<SosCloseReason?>();
    coordinator = IotSosCoordinator(
      gateway: gateway,
      sos: sos,
      confirmStop: () {
        dialogs++;
        return confirmation.future;
      },
    )..start();
    coordinator.bindSession('session-a', 'user-a');
  });
  tearDown(() async {
    coordinator.dispose();
    sos.dispose();
    await gateway.controller.close();
  });

  test(
    'ACTIVE starts once; duplicate signals and snapshots never create another SOS',
    () async {
      gateway.signal('ACTIVE');
      gateway.signal('ACTIVE');
      await _flush();
      gateway.signal('ACTIVE', id: 'event-2');
      gateway.controller.add({'type': 'state', 'signal': 'ACTIVE'});
      await _flush();
      expect(sos.starts, 1);
      expect(sos.isSosActive, isTrue);
    },
  );

  test(
    'RESET cancels an in-progress countdown without a close dialog',
    () async {
      sos.activation = Completer<void>();
      gateway.signal('ACTIVE');
      gateway.signal('RESET', id: 'event-2');
      expect(sos.cancels, 1);
      expect(dialogs, 0);
      sos.activation!.complete();
      await _flush();
      expect(sos.isSosActive, isFalse);
      expect(sos.stops, 0);
    },
  );

  test(
    'RESET waits during local save, then confirms the resulting SOS',
    () async {
      sos.triggerState = SosTriggerState.saving;
      gateway.signal('RESET');
      expect(dialogs, 0);
      sos.isSosActive = true;
      sos.lastSosId = 'saved-sos';
      sos.triggerState = SosTriggerState.saved;
      sos.notifyListeners();
      expect(dialogs, 1);
      confirmation.complete(SosCloseReason.accidental);
      await _flush();
      expect(sos.stops, 1);
      expect(sos.closeCode, 'accidental');
    },
  );

  test(
    'locked-screen RESET defers stop until foreground and user confirmation',
    () async {
      gateway.signal('ACTIVE');
      await _flush();
      coordinator.setForeground(false);
      gateway.signal('RESET', id: 'event-2');
      gateway.signal('RESET', id: 'event-3');
      expect(dialogs, 0);
      expect(sos.isSosActive, isTrue);
      coordinator.setForeground(true);
      expect(dialogs, 1);
      confirmation.complete(SosCloseReason.safe);
      await _flush();
      expect(sos.stops, 1);
    },
  );

  test('rejecting confirmation keeps SOS active', () async {
    gateway.signal('ACTIVE');
    await _flush();
    gateway.signal('RESET', id: 'event-2');
    confirmation.complete(null);
    await _flush();
    expect(sos.stops, 0);
    expect(sos.isSosActive, isTrue);
  });

  test(
    'logout invalidates a pending confirmation and ignores old-session signals',
    () async {
      gateway.signal('ACTIVE');
      await _flush();
      gateway.signal('RESET', id: 'event-2');
      coordinator.bindSession(null, null);
      confirmation.complete(SosCloseReason.safe);
      gateway.signal('ACTIVE', id: 'event-3');
      await _flush();
      expect(sos.starts, 1);
      expect(sos.stops, 0);
    },
  );

  test('new ACTIVE supersedes a stop awaiting confirmation', () async {
    gateway.signal('ACTIVE');
    await _flush();
    gateway.signal('RESET', id: 'event-2');
    gateway.signal('ACTIVE', id: 'event-3');
    confirmation.complete(SosCloseReason.safe);
    await _flush();
    expect(sos.stops, 0);
    expect(sos.starts, 1);
  });

  test('signals wait for matching SOS session initialization', () async {
    sos.readyForPrefetch = false;
    gateway.signal('ACTIVE');
    expect(sos.starts, 0);
    sos.readyForPrefetch = true;
    sos.notifyListeners();
    await _flush();
    expect(sos.starts, 1);
  });

  test('confirmation cannot stop a replacement SOS', () async {
    gateway.signal('ACTIVE');
    await _flush();
    gateway.signal('RESET', id: 'event-2');
    sos.lastSosId = 'replacement';
    sos.notifyListeners();
    confirmation.complete(SosCloseReason.safe);
    await _flush();
    expect(sos.stops, 0);
  });

  test('phone countdown cancellation rearms the device', () async {
    sos.activation = Completer<void>();
    gateway.signal('ACTIVE');
    sos.cancelCountdown();
    sos.activation!.complete();
    await _flush();
    expect(gateway.syncStates, [true, false]);
  });

  test('stopping SOS on the phone synchronizes RESET to the device', () async {
    gateway.signal('ACTIVE');
    await _flush();
    await sos.stopActiveSos();
    await _flush();
    expect(gateway.syncStates, [true, false]);
  });

  test(
    'declining device RESET restores ACTIVE without starting another SOS',
    () async {
      gateway.signal('ACTIVE');
      await _flush();
      gateway.signal('RESET', id: 'reset');
      confirmation.complete(null);
      await _flush();
      expect(gateway.syncStates.last, isTrue);
      expect(sos.starts, 1);
      expect(sos.stops, 0);
    },
  );

  test(
    'recovered ACTIVE after reconnect does not duplicate an active SOS',
    () async {
      gateway.signal('ACTIVE');
      await _flush();
      gateway.signal('ACTIVE', id: 'reconnect-read');
      await _flush();
      expect(sos.starts, 1);
    },
  );
}
