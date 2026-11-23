import { test } from "vitest";
import assert from "node:assert/strict";

import {
  focusViewerLocationOnEntry,
  shouldAutoFocusViewerLocation,
} from "../js/pages/mapPage.js";

test("map auto-focuses the viewer for a normal map visit", () => {
  assert.equal(shouldAutoFocusViewerLocation("", ""), true);

  let triggerCount = 0;
  assert.equal(focusViewerLocationOnEntry({ trigger: () => { triggerCount += 1; } }, "", ""), true);
  assert.equal(triggerCount, 1);
});

test("map preserves an explicitly requested directions or report target", () => {
  assert.equal(
    shouldAutoFocusViewerLocation("?directionsLat=10.7769&directionsLng=106.7009", ""),
    false,
  );
  assert.equal(shouldAutoFocusViewerLocation("?reportId=report-123", ""), false);

  let triggerCount = 0;
  assert.equal(
    focusViewerLocationOnEntry(
      { trigger: () => { triggerCount += 1; } },
      "?directionsLat=10.7769&directionsLng=106.7009",
      "",
    ),
    false,
  );
  assert.equal(triggerCount, 0);
});
