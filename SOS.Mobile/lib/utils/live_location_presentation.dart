import '../models/safety_circle_model.dart';

const unknownLiveLocationAddress = 'Không xác định được địa chỉ';

bool isLiveLocation(
  CircleLiveLocation location, {
  DateTime? now,
  bool realtimeConnected = true,
}) {
  final current = now ?? DateTime.now();
  return realtimeConnected && current.isBefore(location.freshUntil);
}

String formatLiveLocationAge(DateTime capturedAt, {DateTime? now}) {
  final elapsed = (now ?? DateTime.now()).difference(capturedAt.toLocal());
  if (elapsed.isNegative || elapsed.inSeconds < 5) return 'vừa cập nhật';
  if (elapsed.inSeconds < 60) return '${elapsed.inSeconds} giây trước';
  if (elapsed.inMinutes < 60) return '${elapsed.inMinutes} phút trước';
  if (elapsed.inHours < 24) return '${elapsed.inHours} giờ trước';
  return '${elapsed.inDays} ngày trước';
}
