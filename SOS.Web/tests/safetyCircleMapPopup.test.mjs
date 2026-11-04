// @vitest-environment jsdom
import { expect, test } from "vitest";
import {
  UNKNOWN_LIVE_LOCATION_ADDRESS,
  formatLiveLocationAge,
  isLocationLive,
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
  expect(formatLiveLocationAge(location.capturedAt, now)).toBe("15 giây trước");
  expect(formatLiveLocationAge("2026-11-04T11:58:00Z", now)).toBe("2 phút trước");
  expect(formatLiveLocationAge("2026-11-04T11:00:00Z", now)).toBe("1 giờ trước");
});

test("popup uses the required address fallback without reverse geocoding", () => {
  expect(UNKNOWN_LIVE_LOCATION_ADDRESS).toBe("Không xác định được địa chỉ");
});
