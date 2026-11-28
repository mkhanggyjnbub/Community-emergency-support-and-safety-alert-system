import '../models/safety_circle_model.dart';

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
