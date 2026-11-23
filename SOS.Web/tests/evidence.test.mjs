import { test } from "node:test";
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

test("Evidence web clients expose PIN management and viewing operations", () => {
  assert.deepEqual(Object.keys(evidenceApi), ["getAccess", "createPin", "changePin", "getAll", "getDetail", "verifyPin", "download"]);
  assert.deepEqual(Object.keys(evidenceService), ["getAccess", "createPin", "changePin", "getAll", "getDetail", "verifyPin", "download"]);
});

test("Evidence page contains PIN management but no Evidence mutation controls", async () => {
  const source = await readFile(new URL("../pages/evidence/evidence.html", import.meta.url), "utf8");
  for (const marker of [
    "data-evidence-create",
    "data-evidence-settings",
    "data-editor-dialog",
    "data-edit",
    "data-delete",
    "data-disable-access",
  ]) {
    assert.equal(source.includes(marker), false, marker);
  }
  assert.match(source, /data-pin-dialog/);
  assert.match(source, /data-pin-manage-form/);
  assert.match(source, /name="currentPin"/);
  assert.match(source, /name="newPin"/);
  assert.match(source, /name="confirmPin"/);
  assert.match(source, /data-detail-dialog/);
  assert.equal(source.includes("data-lock"), false);
});

test("Evidence page requires a fresh PIN for every detail view", async () => {
  const source = await readFile(new URL("../js/pages/evidencePage.js", import.meta.url), "utf8");
  assert.equal(source.includes("let currentPin"), false);
  assert.equal(source.includes("ensureUnlocked"), false);
  assert.match(source, /const pin = await openPin\(\)/);
  assert.match(source, /getDetail\(session\.userId, groupId, pin\)/);
  assert.match(source, /renderMedia\(evidence\.attachments \|\| \[\], pin\)/);
});

test("Evidence PIN can be created from the web", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { hasPin: true, isEnabled: true } }));
  };

  const access = await evidenceService.createPin("user-1", "123456", "123456");

  assert.equal(request.url, "http://localhost:5080/api/evidence/pin");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), {
    userId: "user-1",
    pin: "123456",
    confirmPin: "123456",
  });
  assert.equal(access.hasPin, true);
});

test("Evidence PIN can be changed without clearing the session on a wrong current PIN", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ message: "Current Evidence PIN is invalid." }), { status: 401 });
  };

  await assert.rejects(
    evidenceService.changePin("user-1", "123456", "654321", "654321"),
    /invalid/i,
  );

  assert.equal(request.url, "http://localhost:5080/api/evidence/pin");
  assert.equal(request.options.method, "PUT");
  assert.deepEqual(JSON.parse(request.options.body), {
    userId: "user-1",
    currentPin: "123456",
    newPin: "654321",
    confirmNewPin: "654321",
  });
  assert.equal(values.get("accessToken"), "test-token");
});

test("Evidence rejects an invalid PIN before a request", async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };
  await assert.rejects(evidenceService.verifyPin("user-1", "123"), /6 digits/);
  assert.equal(called, false);
});

test("Evidence rejects mismatched or unchanged replacement PINs before a request", async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return new Response(); };

  await assert.rejects(evidenceService.createPin("user-1", "123456", "654321"), /does not match/i);
  await assert.rejects(
    evidenceService.changePin("user-1", "123456", "123456", "123456"),
    /must be different/i,
  );
  assert.equal(called, false);
});

test("a wrong Evidence PIN does not clear the authenticated web session", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Evidence PIN is invalid." }), { status: 401 });
  await assert.rejects(evidenceService.verifyPin("user-1", "000000"), /invalid/i);
  assert.equal(values.get("accessToken"), "test-token");
});
