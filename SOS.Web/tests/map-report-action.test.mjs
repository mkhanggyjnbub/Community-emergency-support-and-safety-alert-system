// @vitest-environment jsdom
import { test } from "vitest";
import assert from "node:assert/strict";
import { appendMapReportAction } from "../js/pages/mapPage.js";

test.each(["checkpoint", "danger_zone", "dangerous_route"])(
  "pending %s shows a reference notice until approved",
  targetType => {
    const container = document.createElement("article");
    const session = { loginType: "USER", role: "Customer" };
    const target = { targetType, targetId: "map-item" };

    appendMapReportAction(container, session, "pending", target);
    assert.match(container.textContent, /For reference only/);
    assert.equal(container.querySelector("button"), null);

    container.replaceChildren();
    appendMapReportAction(container, session, "approved", target);
    assert.ok(container.querySelector("button"));
    assert.doesNotMatch(container.textContent, /For reference only/);
  },
);
