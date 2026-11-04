export const UNKNOWN_LIVE_LOCATION_ADDRESS = "Không xác định được địa chỉ";

export function formatLiveLocationAge(capturedAt, now = Date.now()) {
  const elapsedSeconds = Math.max(0, Math.floor((now - Date.parse(capturedAt)) / 1000));
  if (elapsedSeconds < 5) return "just updated";
  if (elapsedSeconds < 60) return `${elapsedSeconds} ${elapsedSeconds === 1 ? "second" : "seconds"} ago`;
  const elapsedMinutes = Math.floor(elapsedSeconds / 60);
  if (elapsedMinutes < 60) return `${elapsedMinutes} ${elapsedMinutes === 1 ? "minute" : "minutes"} ago`;
  const elapsedHours = Math.floor(elapsedMinutes / 60);
  if (elapsedHours < 24) return `${elapsedHours} ${elapsedHours === 1 ? "hour" : "hours"} ago`;
  const elapsedDays = Math.floor(elapsedHours / 24);
  return `${elapsedDays} ${elapsedDays === 1 ? "day" : "days"} ago`;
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
