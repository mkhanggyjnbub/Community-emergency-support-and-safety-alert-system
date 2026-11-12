// @vitest-environment jsdom
import { expect, test } from "vitest";
import {
  UNKNOWN_LIVE_LOCATION_ADDRESS,
  formatLiveLocationAge,
  isLocationLive,
  memberLocationDetails,
} from "../js/utils/liveLocationPresentation.js";

const now = Date.parse("2026-11-04T12:00:00Z");
const location = {
  capturedAt: "2026-11-04T11:59:45Z",
  freshUntil: "2026-11-04T12:00:15Z",
  expiresAt: "2026-11-04T13:00:00Z",
};

test("location is Live only while fresh, active, and realtime is connected", () => {
  expect(isLocationLive(location, true, now)).toBe(true);
  expect(isLocationLive(location, false, now)).toBe(false);
  expect(isLocationLive(location, true, now + 16_000)).toBe(false);
  expect(isLocationLive({ ...location, expiresAt: "2026-11-04T12:00:00Z" }, true, now)).toBe(false);
});

test("popup formats friendly relative update times", () => {
  expect(formatLiveLocationAge(location.capturedAt, now)).toBe("15 seconds ago");
  expect(formatLiveLocationAge("2026-11-04T11:58:00Z", now)).toBe("2 minutes ago");
  expect(formatLiveLocationAge("2026-11-04T11:00:00Z", now)).toBe("1 hour ago");
});

test("Vietnamese address fallback remains localized", () => {
  expect(UNKNOWN_LIVE_LOCATION_ADDRESS).toBe("Không xác định được địa chỉ");
});

test("device details require fresh data and separate SSID consent", () => {
  const sample = { ...location, speed: 3, accuracy: 5, device: {
    capturedAt: new Date(now).toISOString(), batteryPercentage: 65, isCharging: true,
    networkType: "wifi", wifiSsidConsent: false, wifiSsid: "Private Wi-Fi", wifiSsidStatus: "available",
  } };
  expect(memberLocationDetails(sample, true, 1200, now)).toMatchObject({
    battery: "65%", accuracy: "±5 m", distance: "1.2 km",
  });
  expect(memberLocationDetails(sample, false, null, now)).toMatchObject({
    battery: "Unavailable", distance: "Unavailable",
  });
  expect(memberLocationDetails({ ...sample, freshUntil: new Date(now + 60_000).toISOString() }, true, null, now + 30_000).battery)
    .toBe("Unavailable");
});

test("legacy, null, and invalid readings remain unavailable", () => {
  expect(memberLocationDetails({ ...location, speed: -1, accuracy: null }, true, null, now)).toMatchObject({
    battery: "Unavailable", accuracy: "Unavailable", distance: "Unavailable",
  });
});
