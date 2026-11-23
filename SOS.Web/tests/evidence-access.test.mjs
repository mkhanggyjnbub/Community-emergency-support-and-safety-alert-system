import { test } from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([["accessToken", "admin-token"], ["authSessionId", "session-1"]]);
globalThis.window = { location: new URL("http://localhost:8080/"), localStorage: {
  getItem: (key) => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: (key) => values.delete(key),
} };

const { evidenceAccessService } = await import("../js/services/evidenceAccessService.js");

test("Send Evidence Access sends only selected scope and permissions", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { requestId: "request-1" } }));
  };
  const body = { targetUserId: "user-1", targetSosRequestId: "sos-1", reason: "Incident review",
    allEvidenceForSos: false, evidenceIds: ["evidence-1"], permissions: ["view"] };
  await evidenceAccessService.send(body);
  assert.equal(request.url, "http://localhost:5080/api/evidence-access/send");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), body);
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
});

test("Send Evidence Access collects all active Evidence before sending", async () => {
  const calls = [];
  globalThis.fetch = async (url, options = {}) => {
    calls.push({ url, options });
    if (String(url).includes("/metadata?")) return new Response(JSON.stringify({ success: true, data: {
      evidence: [{ evidenceId: "evidence-1" }, { evidenceId: "evidence-2" }],
    } }));
    return new Response(JSON.stringify({ success: true, data: { requestId: "request-1" } }));
  };
  await evidenceAccessService.sendAllActive("user-1", "Incident review");
  assert.equal(calls.length, 2);
  assert.match(calls[0].url, /\/evidence-access\/send\/metadata\?/);
  assert.match(calls[0].url, /userId=user-1/);
  assert.deepEqual(JSON.parse(calls[1].options.body), {
    targetUserId: "user-1", targetSosRequestId: null, reason: "Incident review",
    allEvidenceForSos: false, evidenceIds: ["evidence-1", "evidence-2"], permissions: ["view", "export"],
  });
});

test("Evidence access page is request monitoring only", async () => {
  const source = await readFile(new URL("../pages/evidence/evidence-access.html", import.meta.url), "utf8");
  assert.match(source, /<title>View Evidence Accesses \| Community SOS<\/title>/);
  assert.match(source, /<h1 id="page-title">View Evidence Accesses<\/h1>/);
  assert.match(source, /data-request-list/);
  assert.doesNotMatch(source, /data-request-form/);
  assert.doesNotMatch(source, /Target User ID/);
  assert.doesNotMatch(source, /name="otp"/i);
});

test("Evidence access page delegates HTTP to its service and API layers", async () => {
  const source = await readFile(new URL("../js/pages/evidenceAccessPage.js", import.meta.url), "utf8");
  assert.doesNotMatch(source, /\bfetch\s*\(/);
  assert.match(source, /evidenceAccessService/);
  assert.match(source, /Export Evidence Access/);
  assert.doesNotMatch(source, /Open Evidence/);
});

test("Approved Evidence can be exported as one ZIP archive", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(new Blob(["PK-test"], { type: "application/zip" }));
  };

  const result = await evidenceAccessService.exportAccess("grant-1");

  assert.equal(request.url, "http://localhost:5080/api/evidence-access/exports/grant-1");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
  assert.equal(result.type, "application/zip");
});
