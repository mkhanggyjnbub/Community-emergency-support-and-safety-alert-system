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
    && now < freshUntil
    && now < expiresAt;
}

export function memberLocationDetails(location, realtimeConnected, distance, now = Date.now()) {
  const live = isLocationLive(location, realtimeConnected, now);
  const capturedAt = Date.parse(location?.device?.capturedAt);
  const device = live && Number.isFinite(capturedAt)
    && capturedAt > now - 30_000 && capturedAt <= now + 5_000 ? location.device : null;
  const validNumber = (value) => typeof value === "number" && Number.isFinite(value) && value >= 0;
  const battery = device?.batteryPercentage;
  return {
    accuracy: validNumber(location.accuracy) ? `±${Math.round(location.accuracy)} m` : "Unavailable",
    distance: validNumber(distance) ? distance >= 1000 ? `${(distance / 1000).toFixed(1)} km` : `${Math.round(distance)} m` : "Unavailable",
    battery: Number.isInteger(battery) && battery >= 0 && battery <= 100 ? `${battery}%` : "Unavailable",
  };
}
