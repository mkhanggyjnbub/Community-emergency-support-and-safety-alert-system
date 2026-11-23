import { test } from "vitest";
import assert from "node:assert/strict";

import {
  isSafetyVerificationDue,
  selectNearestSafetyTarget,
} from "../js/components/mapSafetyVerification.js";

test("newly approved warning is not eligible before its verification window", () => {
  const now = Date.parse("2026-11-04T10:00:00Z");
  assert.equal(isSafetyVerificationDue({
    status: "approved",
    visibility: "public",
    verificationEligibleAt: "2026-11-04T18:00:00Z",
    expiresAt: "2026-11-04T20:00:00Z",
  }, now), false);
});

test("warning past half of its lifetime is eligible within ten metres", () => {
  const now = Date.parse("2026-11-04T19:00:00Z");
  const target = selectNearestSafetyTarget({
    now,
    location: { latitude: 10, longitude: 106 },
    checkpoints: [{
      checkpointId: "near",
      checkpointName: "Flooded crossing",
      latitude: 10.00005,
      longitude: 106,
      status: "approved",
      visibility: "public",
      verificationEligibleAt: "2026-11-04T18:00:00Z",
      expiresAt: "2026-11-04T20:00:00Z",
    }],
  });
  assert.equal(target?.id, "near");
});

test("warning farther than ten metres is not selected", () => {
  const target = selectNearestSafetyTarget({
    now: Date.parse("2026-11-04T19:00:00Z"),
    location: { latitude: 10, longitude: 106 },
    checkpoints: [{
      checkpointId: "far",
      latitude: 10.0002,
      longitude: 106,
      status: "approved",
      visibility: "public",
      verificationEligibleAt: "2026-11-04T15:00:00Z",
      expiresAt: "2026-11-04T20:00:00Z",
    }],
  });
  assert.equal(target, null);
});

test("user inside an eligible danger zone is prompted", () => {
  const target = selectNearestSafetyTarget({
    now: Date.parse("2026-11-04T19:00:00Z"),
    location: { latitude: 10, longitude: 106 },
    dangerZones: [{
      zoneId: "zone",
      zoneName: "Flood zone",
      boundary: [
        { latitude: 9.9999, longitude: 105.9999 },
        { latitude: 9.9999, longitude: 106.0001 },
        { latitude: 10.0001, longitude: 106.0001 },
        { latitude: 10.0001, longitude: 105.9999 },
      ],
      status: "approved",
      verificationEligibleAt: "2026-11-04T15:00:00Z",
      expiresAt: "2026-11-04T20:00:00Z",
    }],
  });
  assert.equal(target?.type, "danger_zone");
});

test("already submitted warning is not prompted again", () => {
  const target = selectNearestSafetyTarget({
    now: Date.parse("2026-11-04T19:00:00Z"),
    location: { latitude: 10, longitude: 106 },
    submitted: new Set(["checkpoint:near"]),
    checkpoints: [{
      checkpointId: "near",
      latitude: 10,
      longitude: 106,
      status: "approved",
      visibility: "public",
      verificationEligibleAt: "2026-11-04T18:00:00Z",
      expiresAt: "2026-11-04T20:00:00Z",
    }],
  });
  assert.equal(target, null);
});
