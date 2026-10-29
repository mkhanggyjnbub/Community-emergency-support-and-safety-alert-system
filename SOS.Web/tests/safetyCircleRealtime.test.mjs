import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";

const read = (relativePath) => readFile(
  fileURLToPath(new URL(relativePath, import.meta.url)),
  "utf8",
);

test("Other Safety Circles relies on realtime sync instead of a Refresh button", async () => {
  const [html, pageSource] = await Promise.all([
    read("../pages/safety-circle/safety-circle.html"),
    read("../js/pages/safetyCirclePage.js"),
  ]);

  assert.doesNotMatch(html, /data-memberships-refresh/);
  assert.match(html, /update automatically/i);
  assert.match(pageSource, /sos:notification-received/);
  assert.match(pageSource, /sos:notification-sync/);
  assert.match(pageSource, /notificationType\.startsWith\("safety_circle_"\)/);
});

