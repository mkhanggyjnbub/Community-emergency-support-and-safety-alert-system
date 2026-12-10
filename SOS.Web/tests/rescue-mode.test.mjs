import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  // Thiết kế nghiệm thu: UTD-15.07-02.
  "[UT156-05] UpdateRescueModeStatus_ValidGps_TogglesAvailabilityAndLocation": "[UT580-04] EnableDisableInitialize_ValidGps_TogglesAvailabilityAndLocation",
  // Thiết kế nghiệm thu: UTD-15.07-04.
  "[UT156-03] UpdateRescueModeStatus_LocationUploadFails_RollsBackAvailability": "[UT580-02] EnableDisableInitialize_LocationUploadFails_RollsBackAvailability",
  // Thiết kế nghiệm thu: UTD-15.07-03.
  "[UT156-02] UpdateRescueModeStatus_GpsPermissionDenied_DoesNotEnable": "[UT580-01] EnableDisableInitialize_GpsPermissionDenied_DoesNotEnable",
  "[UT156-06] UpdateRescueModeStatus_DisableFails_KeepsLocationRefresh": "[UT580-05] EnableDisableInitialize_DisableFails_KeepsLocationRefresh",
  // Thiết kế nghiệm thu: UTD-15.07-05.
  "[UT156-04] UpdateRescueModeStatus_StationaryHeartbeat_RenewsLocation": "[UT580-03] EnableDisableInitialize_StationaryHeartbeat_RenewsLocation"
};

import { test } from "vitest";
import assert from "node:assert/strict";

import { createSupportAvailabilityService } from "../js/services/supportAvailabilityService.js";

function position(latitude = 10.7769, longitude = 106.7009, timestamp = 1_762_320_000_000) {
  return { coords: { latitude, longitude }, timestamp };
}

// Chức năng và mục đích: bật rồi tắt Rescue Mode cùng vị trí GPS.
// Arrange: GPS và API hồ sơ giả lập. Act: bật rồi tắt. Assert: sẵn sàng, tọa độ và dừng theo dõi đúng thứ tự.
test(reportCaseTitle("[UT156-05] UpdateRescueModeStatus_ValidGps_TogglesAvailabilityAndLocation", reportTitles), async () => {
  const calls = [];
  let gpsReads = 0;
  const profiles = {
    updateSupportAvailability: async (value) => {
      calls.push(["availability", value]);
      return { isAvailableForSupport: value };
    },
    updateSupportLocation: async (sample) => calls.push(["location", sample]),
  };
  const geolocation = {
    getCurrentPosition: (success) => {
      gpsReads++;
      success(position());
    },
    watchPosition: () => 7,
    clearWatch: (id) => calls.push(["clear", id]),
  };
  const service = createSupportAvailabilityService({ profiles, geolocation });

  const enabled = await service.enable();

  assert.equal(enabled.isAvailableForSupport, true);
  assert.deepEqual(calls.slice(0, 2).map(([kind]) => kind), ["availability", "location"]);
  assert.deepEqual(calls[1][1], {
    latitude: 10.7769,
    longitude: 106.7009,
    capturedAt: "2025-11-05T05:20:00.000Z",
  });

  const disabled = await service.disable();
  assert.equal(disabled.isAvailableForSupport, false);
  assert.deepEqual(calls.slice(-2), [["clear", 7], ["availability", false]]);
  assert.equal(gpsReads, 1);
});

// Chức năng và mục đích: lỗi tải vị trí không được để Rescue Mode bật sai.
// Arrange: API vị trí lỗi. Act: bật. Assert: trả lỗi và hoàn trạng thái off.
test(reportCaseTitle("[UT156-03] UpdateRescueModeStatus_LocationUploadFails_RollsBackAvailability", reportTitles), async () => {
  const availability = [];
  const profiles = {
    updateSupportAvailability: async (value) => {
      availability.push(value);
      return { isAvailableForSupport: value };
    },
    updateSupportLocation: async () => { throw new Error("Location upload failed."); },
  };
  const geolocation = {
    getCurrentPosition: (success) => success(position()),
    watchPosition: () => 8,
    clearWatch: () => {},
  };
  const service = createSupportAvailabilityService({ profiles, geolocation });

  await assert.rejects(service.enable(), /Location upload failed/);
  assert.deepEqual(availability, [true, false]);
});

// Chức năng và mục đích: quyền GPS bị từ chối thì không bật Rescue Mode.
// Arrange: GPS trả lỗi quyền. Act: bật. Assert: không gọi API thay đổi sẵn sàng.
test(reportCaseTitle("[UT156-02] UpdateRescueModeStatus_GpsPermissionDenied_DoesNotEnable", reportTitles), async () => {
  let availabilityCalls = 0;
  const profiles = {
    updateSupportAvailability: async () => { availabilityCalls++; },
    updateSupportLocation: async () => {},
  };
  const geolocation = {
    getCurrentPosition: (_success, failure) => failure({ code: 1 }),
    watchPosition: () => 9,
    clearWatch: () => {},
  };
  const service = createSupportAvailabilityService({ profiles, geolocation });

  await assert.rejects(service.enable(), /permission was denied/i);
  assert.equal(availabilityCalls, 0);
});

// Chức năng và mục đích: tắt thất bại vẫn duy trì làm mới vị trí cho chế độ đang bật trên server.
// Arrange: server từ chối tắt. Act: tắt. Assert: theo dõi vị trí được khởi động lại.
test(reportCaseTitle("[UT156-06] UpdateRescueModeStatus_DisableFails_KeepsLocationRefresh", reportTitles), async () => {
  const cleared = [];
  let watchCalls = 0;
  const profiles = {
    updateSupportAvailability: async (value) => {
      if (!value) throw new Error("Could not disable.");
      return { isAvailableForSupport: value };
    },
    updateSupportLocation: async () => {},
  };
  const geolocation = {
    getCurrentPosition: (success) => success(position()),
    watchPosition: () => ++watchCalls,
    clearWatch: (id) => cleared.push(id),
  };
  const service = createSupportAvailabilityService({ profiles, geolocation });
  service.initialize({ isAvailableForSupport: true });

  await assert.rejects(service.disable(), /Could not disable/);

  assert.deepEqual(cleared, [1]);
  assert.equal(watchCalls, 2);
  service.dispose();
});

// Chức năng và mục đích: Supporter đứng yên vẫn gửi heartbeat vị trí.
// Arrange: Rescue Mode bật và tọa độ không đổi. Act: heartbeat. Assert: gửi hai mẫu và dọn interval khi dispose.
test(reportCaseTitle("[UT156-04] UpdateRescueModeStatus_StationaryHeartbeat_RenewsLocation", reportTitles), async () => {
  const samples = [];
  const clearedIntervals = [];
  let heartbeat;
  const currentTime = 1_762_320_120_000;
  const profiles = {
    updateSupportLocation: async (sample) => samples.push(sample),
  };
  const geolocation = {
    getCurrentPosition: (success) => success(position()),
    watchPosition: () => 11,
    clearWatch: () => {},
  };
  const service = createSupportAvailabilityService({
    profiles,
    geolocation,
    now: () => currentTime,
    setIntervalFn: (callback) => { heartbeat = callback; return 12; },
    clearIntervalFn: (id) => clearedIntervals.push(id),
  });

  service.initialize({ isAvailableForSupport: true });
  await new Promise((resolve) => setImmediate(resolve));
  heartbeat();
  await new Promise((resolve) => setImmediate(resolve));

  assert.equal(samples.length, 2);
  assert.equal(samples[0].capturedAt, "2025-11-05T05:22:00.000Z");
  assert.equal(samples[1].capturedAt, "2025-11-05T05:22:00.000Z");
  service.dispose();
  assert.deepEqual(clearedIntervals, [12]);
});
