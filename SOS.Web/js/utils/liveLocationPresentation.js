export const UNKNOWN_LIVE_LOCATION_ADDRESS = "Không xác định được địa chỉ";

export function formatLiveLocationAge(capturedAt, now = Date.now()) {
  const elapsedSeconds = Math.max(0, Math.floor((now - Date.parse(capturedAt)) / 1000));
  if (elapsedSeconds < 5) return "vừa cập nhật";
  if (elapsedSeconds < 60) return `${elapsedSeconds} giây trước`;
  const elapsedMinutes = Math.floor(elapsedSeconds / 60);
  if (elapsedMinutes < 60) return `${elapsedMinutes} phút trước`;
  const elapsedHours = Math.floor(elapsedMinutes / 60);
  if (elapsedHours < 24) return `${elapsedHours} giờ trước`;
  return `${Math.floor(elapsedHours / 24)} ngày trước`;
}

export function isLocationLive(location, realtimeConnected = true, now = Date.now()) {
  const freshUntil = Date.parse(location?.freshUntil);
  const expiresAt = location?.expiresAt
    ? Date.parse(location.expiresAt)
    : Number.POSITIVE_INFINITY;
  return realtimeConnected
    && Number.isFinite(freshUntil)
    && now <= freshUntil
    && now < expiresAt;
}
