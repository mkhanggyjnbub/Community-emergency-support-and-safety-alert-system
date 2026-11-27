import 'dart:async';

import 'package:community_emergency_sos/app/theme.dart';
import 'package:community_emergency_sos/presentation/screens/settings/iot_devices_screen.dart';
import 'package:community_emergency_sos/providers/iot_devices_provider.dart';
import 'package:community_emergency_sos/services/iot_ble_gateway.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

class FakeIotGateway implements IotBleGateway {
  final controller = StreamController<Map<Object?, Object?>>.broadcast();
  final calls = <String>[];
  String status = 'connected';
  bool removed = false;
  bool denyPermissions = false;
  Object? batteryPercentage;

  Map<Object?, Object?> get state => {
    'type': 'state',
    'status': status,
    'address': status == 'connected' ? 'AA:BB:CC:DD:EE:FF' : null,
    'batteryPercentage': batteryPercentage,
    'saved': removed
        ? []
        : [
            {'address': 'AA:BB:CC:DD:EE:FF', 'name': 'ESP32-SUPER-MINI'},
          ],
  };

  @override
  Stream<Map<Object?, Object?>> get events => controller.stream;

  @override
  Future<Map<Object?, Object?>> invoke(
    String method, [
    Map<String, Object?>? args,
  ]) async {
    calls.add(method);
    if (method == 'ensurePermissions' && denyPermissions) {
      throw PlatformException(
        code: 'permission_denied',
        message: 'Bluetooth permission is required.',
      );
    }
    if (method == 'disconnect') status = 'disconnected';
    if (method == 'forget') {
      removed = true;
      status = 'disconnected';
    }
    return state;
  }
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  test(
    'screen and SOS coordinator share one native event subscription',
    () async {
      final messenger =
          TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
      const channel = MethodChannel('community_sos/iot/events');
      var listens = 0;
      var cancels = 0;
      messenger.setMockMethodCallHandler(channel, (call) async {
        if (call.method == 'listen') listens++;
        if (call.method == 'cancel') cancels++;
        return null;
      });
      final first = AndroidIotBleGateway().events.listen((_) {});
      final second = AndroidIotBleGateway().events.listen((_) {});
      await Future<void>.delayed(Duration.zero);
      expect(listens, 1);
      await first.cancel();
      expect(cancels, 0);
      await second.cancel();
      expect(cancels, 1);
      messenger.setMockMethodCallHandler(channel, null);
    },
  );

  test('disconnect preserves saved device; forget removes it', () async {
    final gateway = FakeIotGateway();
    final provider = IotDevicesProvider(gateway);
    await provider.initialize();
    expect(provider.status, 'connected');
    await provider.disconnect();
    expect(provider.status, 'disconnected');
    expect(provider.saved.single.name, 'ESP32-SUPER-MINI');
    await provider.forget(provider.saved.single);
    expect(provider.saved, isEmpty);
    provider.dispose();
    await gateway.controller.close();
  });

  test(
    'battery data is optional and only accepts connected percentages',
    () async {
      final gateway = FakeIotGateway();
      final provider = IotDevicesProvider(gateway);
      await provider.initialize();
      for (final value in [null, -1, 101, '85', 0, 100]) {
        gateway.batteryPercentage = value;
        await provider.refresh();
        expect(
          provider.batteryPercentage,
          value == 0 || value == 100 ? value : null,
        );
      }
      await provider.disconnect();
      expect(provider.batteryPercentage, isNull);
      provider.dispose();
      await gateway.controller.close();
    },
  );

  test(
    'live SOS signal events do not reset connection or saved devices',
    () async {
      final gateway = FakeIotGateway();
      final provider = IotDevicesProvider(gateway);
      await provider.initialize();
      gateway.controller.add({
        'type': 'signal',
        'command': 'ACTIVE',
        'id': 'event-1',
      });
      await Future<void>.delayed(Duration.zero);
      expect(provider.status, 'connected');
      expect(provider.saved.single.name, 'ESP32-SUPER-MINI');
      provider.dispose();
      await gateway.controller.close();
    },
  );

  test(
    'permission denial does not start scanning and remains retryable',
    () async {
      final gateway = FakeIotGateway()..denyPermissions = true;
      final provider = IotDevicesProvider(gateway);
      await provider.initialize();
      await provider.scan();
      expect(gateway.calls, isNot(contains('scan')));
      expect(provider.error, contains('permission'));
      expect(provider.busy, isFalse);
      gateway.denyPermissions = false;
      await provider.scan();
      expect(gateway.calls, contains('scan'));
      expect(provider.error, isNull);
      provider.dispose();
      await gateway.controller.close();
    },
  );

  test('scan deduplicates discoveries and preserves connected state', () async {
    final gateway = FakeIotGateway();
    final provider = IotDevicesProvider(gateway);
    await provider.initialize();
    gateway.controller.add({
      ...gateway.state,
      'scanning': true,
      'signal': 'ACTIVE',
    });
    for (final rssi in [-70, -40]) {
      gateway.controller.add({
        'type': 'device',
        'address': '11:22:33:44:55:66',
        'name': 'ESP32',
        'rssi': rssi,
      });
    }
    await Future<void>.delayed(Duration.zero);
    expect(provider.status, 'connected');
    expect(provider.scanning, isTrue);
    expect(provider.signal, 'ACTIVE');
    expect(provider.discovered.values.single.rssi, -40);
    provider.dispose();
    await gateway.controller.close();
  });

  testWidgets(
    'screen confirms removal and allows disconnect without forgetting',
    (tester) async {
      final gateway = FakeIotGateway();
      await tester.pumpWidget(
        MaterialApp(
          theme: AppTheme.light,
          home: IotDevicesScreen(gateway: gateway),
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('ESP32-SUPER-MINI'), findsOneWidget);
      expect(find.textContaining('Battery:'), findsNothing);
      gateway.batteryPercentage = 82;
      gateway.controller.add(gateway.state);
      await tester.pumpAndSettle();
      expect(find.text('Battery: 82%'), findsOneWidget);
      await tester.tap(find.text('Disconnect'));
      await tester.pumpAndSettle();
      expect(find.text('ESP32-SUPER-MINI'), findsOneWidget);
      expect(find.text('Disconnected'), findsOneWidget);
      expect(find.textContaining('Battery:'), findsNothing);
      await tester.tap(find.text('Remove'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Cancel'));
      await tester.pumpAndSettle();
      expect(gateway.removed, isFalse);
      await tester.tap(find.text('Remove'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(TextButton, 'Remove').last);
      await tester.pumpAndSettle();
      expect(gateway.removed, isTrue);
      expect(find.text('ESP32-SUPER-MINI'), findsNothing);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
      await gateway.controller.close();
    },
  );
}
