import { test } from "vitest";
import assert from "node:assert/strict";

import { createSupportAvailabilityService } from "../js/services/supportAvailabilityService.js";

function position(latitude = 10.7769, longitude = 106.7009, timestamp = 1_762_320_000_000) {
  return { coords: { latitude, longitude }, timestamp };
}

test("enabling Rescue Mode requires GPS, updates availability, and sends location", async () => {
  const calls = [];
  const profiles = {
    updateSupportAvailability: async (value) => {
      calls.push(["availability", value]);
      return { isAvailableForSupport: value };
    },
    updateSupportLocation: async (sample) => calls.push(["location", sample]),
  };
  const geolocation = {
    getCurrentPosition: (success) => success(position()),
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
});

test("UT156-C03 a location upload failure rolls Rescue Mode back to off", async () => {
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

test("UT156-C02 a denied location permission does not enable Rescue Mode", async () => {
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

test("a failed disable keeps location refresh active for the server-side enabled mode", async () => {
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

test("UT156-C04 enabled Rescue Mode renews a stationary Supporter location on a heartbeat", async () => {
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
