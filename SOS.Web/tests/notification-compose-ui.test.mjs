import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "vitest";

const html = readFileSync(new URL("../pages/notification/notification.html", import.meta.url), "utf8");
const css = readFileSync(new URL("../css/pages/notification.css", import.meta.url), "utf8");
const page = readFileSync(new URL("../js/pages/notificationPage.js", import.meta.url), "utf8");

test("staff notification composer keeps the existing form contract in the upgraded layout", () => {
  for (const name of ["title", "content", "audience", "recipientScope", "provinceSearch", "communeSearch", "delivery", "scheduledAt"]) {
    assert.match(html, new RegExp(`name="${name}"`));
  }
  assert.equal((html.match(/notification-compose__section"/g) ?? []).length, 4);
  assert.match(html, /data-compose-submit/);
  assert.match(html, /data-compose-error/);
});

test("composer exposes responsive choice cards and a scrollable content region", () => {
  assert.match(css, /\.notification-compose__body\s*\{[^}]*overflow-y:\s*auto/s);
  assert.match(css, /\.notification-compose__choice:has\(input:checked\)/);
  assert.match(css, /@media \(max-width: 720px\)/);
  assert.match(css, /\.notification-compose__actions/);
});

test("composer distinguishes emergency notifications and updates character counts", () => {
  assert.match(page, /notification-compose--emergency/);
  assert.match(page, /updateComposeCharacterCounts/);
  assert.match(page, /data-title-count/);
  assert.match(page, /data-content-count/);
});
