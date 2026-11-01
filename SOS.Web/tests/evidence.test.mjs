import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([
  ["accessToken", "test-token"],
  ["authSessionId", "session-id"],
]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { evidenceApi } = await import("../js/api/evidenceApi.js");
const { evidenceService } = await import("../js/services/evidenceService.js");

test("Evidence list unwraps the API envelope for the signed-in user", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: [{ evidenceGroupId: "group-1" }] }));
  };

  const items = await evidenceService.getAll("user-1");

  assert.equal(request.url, "http://localhost:5080/api/evidence?userId=user-1");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer test-token");
  assert.equal(items[0].evidenceGroupId, "group-1");
});

test("Evidence web clients expose viewing operations only", () => {
  assert.deepEqual(Object.keys(evidenceApi), ["getAccess", "getAll", "getDetail", "verifyPin", "download"]);
  assert.deepEqual(Object.keys(evidenceService), ["getAccess", "getAll", "getDetail", "verifyPin", "download"]);
});

test("Evidence page contains no create, edit, delete or PIN management controls", async () => {
  const source = await readFile(new URL("../pages/evidence/evidence.html", import.meta.url), "utf8");
  for (const marker of [
    "data-evidence-create",
    "data-evidence-settings",
    "data-editor-dialog",
    "data-edit",
    "data-delete",
    "data-change-pin-form",
    "data-disable-access",
  ]) {
    assert.equal(source.includes(marker), false, marker);
  }
  assert.match(source, /data-pin-dialog/);
  assert.match(source, /data-detail-dialog/);
});

test("Evidence rejects an invalid PIN before a request", async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };
  await assert.rejects(evidenceService.verifyPin("user-1", "123"), /6 digits/);
  assert.equal(called, false);
});

test("a wrong Evidence PIN does not clear the authenticated web session", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Evidence PIN is invalid." }), { status: 401 });
  await assert.rejects(evidenceService.verifyPin("user-1", "000000"), /invalid/i);
  assert.equal(values.get("accessToken"), "test-token");
});
