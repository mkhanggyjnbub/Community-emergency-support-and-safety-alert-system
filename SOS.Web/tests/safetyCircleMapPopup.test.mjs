import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "location is Live only while fresh, active, and realtime is connected": "[UT592-04] MemberLocationPopupFreshnessAndDetails_LocationIsLiveOnlyWhileFreshActiveAndRealtimeIsConnected_LocationIsLiveOnlyWhileFreshActiveAndRealtimeIsConnected",
  "popup formats friendly relative update times": "[UT592-05] MemberLocationPopupFreshnessAndDetails_Times_UpdateTimes",
  "address fallback is presented in English": "[UT592-01] MemberLocationPopupFreshnessAndDetails_AddressFallbackIsPresentedInEnglish_AddressFallbackIsPresentedInEnglish",
  "device details require fresh battery data": "[UT592-02] MemberLocationPopupFreshnessAndDetails_FreshBatteryData_RequireFreshBatteryData",
  "legacy, null, and invalid readings remain unavailable": "[UT592-03] MemberLocationPopupFreshnessAndDetails_LegacyNullAndInvalidReadingsRemainUnavailable_LegacyNullAndInvalidReadingsRemainUnavailable"
};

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

test(reportCaseTitle("location is Live only while fresh, active, and realtime is connected", reportTitles), () => {
  expect(isLocationLive(location, true, now)).toBe(true);
  expect(isLocationLive(location, false, now)).toBe(false);
  expect(isLocationLive(location, true, now + 16_000)).toBe(false);
  expect(isLocationLive({ ...location, expiresAt: "2026-11-04T12:00:00Z" }, true, now)).toBe(false);
});

test(reportCaseTitle("popup formats friendly relative update times", reportTitles), () => {
  expect(formatLiveLocationAge(location.capturedAt, now)).toBe("15 seconds ago");
  expect(formatLiveLocationAge("2026-11-04T11:58:00Z", now)).toBe("2 minutes ago");
  expect(formatLiveLocationAge("2026-11-04T11:00:00Z", now)).toBe("1 hour ago");
});

test(reportCaseTitle("address fallback is presented in English", reportTitles), () => {
  expect(UNKNOWN_LIVE_LOCATION_ADDRESS).toBe("Address unavailable");
});

test(reportCaseTitle("device details require fresh battery data", reportTitles), () => {
  const sample = { ...location, speed: 3, accuracy: 5, device: {
    capturedAt: new Date(now).toISOString(), batteryPercentage: 65, networkType: "wifi",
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

test(reportCaseTitle("legacy, null, and invalid readings remain unavailable", reportTitles), () => {
  expect(memberLocationDetails({ ...location, speed: -1, accuracy: null }, true, null, now)).toMatchObject({
    battery: "Unavailable", accuracy: "Unavailable", distance: "Unavailable",
  });
});
