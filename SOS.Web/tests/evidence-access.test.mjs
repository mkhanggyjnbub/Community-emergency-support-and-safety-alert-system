import { test } from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([["accessToken", "admin-token"], ["authSessionId", "session-1"]]);
globalThis.window = { location: new URL("http://localhost:8080/"), localStorage: {
  getItem: (key) => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: (key) => values.delete(key),
} };

const { evidenceAccessService } = await import("../js/services/evidenceAccessService.js");

test("Admin Evidence access request sends only selected scope and permissions", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { requestId: "request-1" } }));
  };
  const body = { targetUserId: "user-1", targetSosRequestId: "sos-1", reason: "Incident review",
    allEvidenceForSos: false, evidenceIds: ["evidence-1"], permissions: ["view"] };
  await evidenceAccessService.create(body);
  assert.equal(request.url, "http://localhost:5080/api/evidence-access/requests");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), body);
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
});

test("Evidence access page never asks the Admin for an approval OTP", async () => {
  const source = await readFile(new URL("../pages/evidence/evidence-access.html", import.meta.url), "utf8");
  assert.match(source, /data-request-form/);
  assert.match(source, /data-request-list/);
  assert.doesNotMatch(source, /name="otp"/i);
});

test("Evidence access page delegates HTTP to its service and API layers", async () => {
  const source = await readFile(new URL("../js/pages/evidenceAccessPage.js", import.meta.url), "utf8");
  assert.doesNotMatch(source, /\bfetch\s*\(/);
  assert.match(source, /evidenceAccessService/);
});
