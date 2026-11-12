import '../models/safety_circle_model.dart';
import '../models/live_device_status.dart';

const unknownLiveLocationAddress = 'Không xác định được địa chỉ';

bool isLiveLocation(
  CircleLiveLocation location, {
  DateTime? now,
  bool realtimeConnected = true,
}) {
  final current = now ?? DateTime.now();
  return realtimeConnected &&
      current.isBefore(location.freshUntil) &&
      (location.expiresAt == null || current.isBefore(location.expiresAt!));
}

String liveWifiLabel(LiveDeviceStatus? device) {
  if (device == null) return 'Unavailable';
  if (!device.wifiSsidConsent) return 'Not shared';
  if (device.networkType != 'wifi') return 'Wi-Fi not connected';
  return switch (device.wifiSsidStatus) {
    'available' => device.wifiSsid ?? 'Unavailable',
    'permissionDenied' => 'Permission unavailable',
    'unsupported' => 'Unsupported on this device',
    _ => 'Unavailable from OS',
  };
}

String formatLiveLocationAge(DateTime capturedAt, {DateTime? now}) {
  final elapsed = (now ?? DateTime.now()).difference(capturedAt.toLocal());
  if (elapsed.isNegative || elapsed.inSeconds < 5) return 'just updated';
  if (elapsed.inSeconds < 60) {
    return '${elapsed.inSeconds} ${elapsed.inSeconds == 1 ? 'second' : 'seconds'} ago';
  }
  if (elapsed.inMinutes < 60) {
    return '${elapsed.inMinutes} ${elapsed.inMinutes == 1 ? 'minute' : 'minutes'} ago';
  }
  if (elapsed.inHours < 24) {
    return '${elapsed.inHours} ${elapsed.inHours == 1 ? 'hour' : 'hours'} ago';
  }
  return '${elapsed.inDays} ${elapsed.inDays == 1 ? 'day' : 'days'} ago';
}
