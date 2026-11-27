import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:provider/provider.dart';

import '../../../app/theme.dart';
import '../../../providers/iot_devices_provider.dart';
import '../../../services/iot_ble_gateway.dart';

class IotDevicesScreen extends StatefulWidget {
  const IotDevicesScreen({super.key, this.gateway});
  final IotBleGateway? gateway;

  @override
  State<IotDevicesScreen> createState() => _IotDevicesScreenState();
}

class _IotDevicesScreenState extends State<IotDevicesScreen>
    with WidgetsBindingObserver {
  late final IotDevicesProvider _devices;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _devices = IotDevicesProvider(widget.gateway ?? AndroidIotBleGateway());
    unawaited(_devices.initialize());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) unawaited(_devices.refresh());
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _devices.dispose();
    super.dispose();
  }

  Future<void> _forget(IotDevice device) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Remove device?'),
        content: Text(
          '${device.name} will be disconnected and removed from saved devices. You can scan to add it again.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          TextButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Remove'),
          ),
        ],
      ),
    );
    if (confirmed == true && mounted) await _devices.forget(device);
  }

  @override
  Widget build(BuildContext context) => ChangeNotifierProvider.value(
    value: _devices,
    child: Consumer<IotDevicesProvider>(
      builder: (context, devices, _) {
        final nearby =
            devices.discovered.values
                .where(
                  (device) => !devices.saved.any(
                    (saved) => saved.address == device.address,
                  ),
                )
                .toList()
              ..sort((a, b) => (b.rssi ?? -100).compareTo(a.rssi ?? -100));
        return Scaffold(
          backgroundColor: AppPalette.ground,
          appBar: AppBar(
            flexibleSpace: const AppHeaderBackground(),
            title: const Text('IoT devices'),
          ),
          body: Center(
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 640),
              child: ListView(
                padding: const EdgeInsets.all(20),
                children: [
                  Text(
                    'Connect your SOS button',
                    style: Theme.of(context).textTheme.headlineSmall,
                  ),
                  const SizedBox(height: 8),
                  const Text(
                    'For first pairing, hold the device button while powering on for 2 seconds, release it, then connect within 1 minute and accept Bluetooth pairing. Keep the device near your phone. One device can be connected at a time.',
                  ),
                  const SizedBox(height: 20),
                  FilledButton.icon(
                    key: const Key('iot-scan'),
                    onPressed: !devices.supported || devices.controlsBusy
                        ? null
                        : devices.scanning
                        ? devices.stopScan
                        : devices.scan,
                    icon: Icon(
                      devices.scanning ? Icons.stop : Icons.bluetooth_searching,
                    ),
                    label: Text(
                      devices.scanning ? 'Stop scanning' : 'Scan for devices',
                    ),
                  ),
                  if (devices.loading ||
                      devices.scanning ||
                      devices.connecting) ...[
                    const SizedBox(height: 12),
                    const LinearProgressIndicator(),
                    const SizedBox(height: 8),
                    Text(
                      devices.connecting
                          ? 'Connecting and enabling notifications…'
                          : devices.scanning
                          ? 'Searching for nearby BLE devices…'
                          : 'Loading saved devices…',
                    ),
                  ],
                  if (devices.error != null) ...[
                    const SizedBox(height: 16),
                    Semantics(
                      liveRegion: true,
                      child: Text(
                        devices.error!,
                        style: const TextStyle(color: AppPalette.emergency),
                      ),
                    ),
                  ],
                  const SizedBox(height: 28),
                  Text(
                    'Saved devices',
                    style: Theme.of(context).textTheme.titleLarge,
                  ),
                  const SizedBox(height: 12),
                  if (devices.saved.isEmpty && !devices.loading)
                    const Text(
                      'No saved devices yet. Scan and connect to your ESP32 to save it on this phone.',
                    ),
                  for (final device in devices.saved)
                    _deviceTile(devices, device, saved: true),
                  const SizedBox(height: 28),
                  Text(
                    'Nearby devices',
                    style: Theme.of(context).textTheme.titleLarge,
                  ),
                  const SizedBox(height: 12),
                  if (nearby.isEmpty)
                    Text(
                      devices.scanning
                          ? 'Waiting for devices…'
                          : 'Scan to find nearby Bluetooth LE devices.',
                    ),
                  for (final device in nearby)
                    _deviceTile(devices, device, saved: false),
                  const SizedBox(height: 28),
                  Container(
                    padding: const EdgeInsets.all(16),
                    color: AppPalette.surfaceMuted,
                    child: const Text(
                      'While signed in, ACTIVE starts SOS with your configured countdown. RESET cancels the countdown or asks you to confirm stopping an active SOS. Unlock your phone to confirm. Disconnect keeps the device saved; Remove forgets it on this phone.',
                    ),
                  ),
                ],
              ),
            ),
          ),
        );
      },
    ),
  );

  Widget _deviceTile(
    IotDevicesProvider devices,
    IotDevice device, {
    required bool saved,
  }) {
    final current = devices.address == device.address;
    final connected = current && devices.status == 'connected';
    final connecting = current && devices.connecting;
    final battery = connected ? devices.batteryPercentage : null;
    return Container(
      key: ValueKey('iot-device-${device.address}'),
      margin: const EdgeInsets.only(bottom: 12),
      padding: const EdgeInsets.all(16),
      color: AppPalette.surface,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(device.name, style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 4),
          Text(
            device.address,
            style: const TextStyle(color: AppPalette.textMuted),
          ),
          const SizedBox(height: 8),
          Text(
            connected
                ? 'Connected · receiving signals'
                : connecting
                ? 'Connecting…'
                : saved
                ? 'Disconnected'
                : 'Available${device.rssi == null ? '' : ' · ${device.rssi} dBm'}',
          ),
          if (battery != null) ...[
            const SizedBox(height: 8),
            Text('Battery: $battery%'),
          ],
          if (current && devices.signal != null) ...[
            const SizedBox(height: 8),
            Semantics(
              liveRegion: true,
              child: Text('Last signal: ${devices.signal}'),
            ),
          ],
          if (current && devices.sosMessage != null) ...[
            const SizedBox(height: 8),
            Semantics(liveRegion: true, child: Text(devices.sosMessage!)),
          ],
          const SizedBox(height: 8),
          Wrap(
            spacing: 12,
            children: [
              TextButton.icon(
                onPressed: devices.controlsBusy || !devices.supported
                    ? null
                    : connected
                    ? devices.disconnect
                    : () => devices.connect(device),
                icon: Icon(
                  connected ? Icons.link_off : Icons.bluetooth_connected,
                ),
                label: Text(connected ? 'Disconnect' : 'Connect'),
              ),
              if (saved)
                TextButton.icon(
                  onPressed: devices.controlsBusy
                      ? null
                      : () => _forget(device),
                  icon: const Icon(
                    Icons.delete_outline,
                    color: AppPalette.emergency,
                  ),
                  label: const Text(
                    'Remove',
                    style: TextStyle(color: AppPalette.emergency),
                  ),
                ),
            ],
          ),
        ],
      ),
    );
  }
}
