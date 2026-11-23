import { test } from "vitest";
import assert from "node:assert/strict";

import { ensureFeatureAccess } from "../js/pages/mapPage.js";

test("map moderators do not require customer credibility access", () => {
  let alertCount = 0;
  globalThis.window = { alert: () => { alertCount += 1; } };

  assert.equal(ensureFeatureAccess({
    canManageCheckpoints: true,
    credibilityAccessLoaded: false,
    credibilityAccess: new Map(),
  }, "CHECKPOINT_CREATE", "create checkpoints"), true);
  assert.equal(alertCount, 0);
});

test("customer map actions remain blocked until credibility access loads", () => {
  let alertCount = 0;
  globalThis.window = { alert: () => { alertCount += 1; } };

  assert.equal(ensureFeatureAccess({
    canManageCheckpoints: false,
    credibilityAccessLoaded: false,
    credibilityAccess: new Map(),
  }, "CHECKPOINT_CREATE", "create checkpoints"), false);
  assert.equal(alertCount, 1);
});
