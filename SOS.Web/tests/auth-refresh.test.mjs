const registrationValues = new Map();
globalThis.sessionStorage = { getItem: key => registrationValues.get(key) ?? null, setItem: (key, value) => registrationValues.set(key, value), removeItem: key => registrationValues.delete(key) };
import { test } from "vitest";
import assert from "node:assert/strict";

const values = new Map();
globalThis.window = { location: new URL("http://localhost:8080/"), localStorage: {
  getItem: key => values.get(key) ?? null,
  setItem: (key, value) => values.set(key, value),
  removeItem: key => values.delete(key),
} };
const { ApiClient, clearAuthSession } = await import("../js/api/apiClient.js");
const { authService } = await import("../js/services/authService.js");
const json = (body, status = 200, headers = {}) => new Response(JSON.stringify(body), {
  status, headers: { "Content-Type": "application/json", ...headers },
});
function session() {
  values.clear();
  for (const [key, value] of Object.entries({ accessToken: "expired", refreshToken: "refresh",
    authUserId: "user", authLoginType: "USER" })) values.set(key, value);
}
const refreshed = () => json({ success: true, data: {
  token: "new-access", refreshToken: "new-refresh", userId: "user", loginType: "USER",
  expiresAt: new Date(Date.now() + 60_000).toISOString(),
} });

test("UT073-01 concurrent protected requests share one refresh and replay their original payload once", async () => {
  session();
  const client = new ApiClient("http://api.test");
  let refreshCalls = 0;
  const payloads = [];
  globalThis.fetch = async (url, options) => {
    if (url.endsWith("/auth/refresh")) {
      refreshCalls++;
      await new Promise(resolve => setTimeout(resolve, 10));
      return refreshed();
    }
    if (options.headers.Authorization === "Bearer expired") return json({}, 401);
    payloads.push(JSON.parse(options.body));
    return json({ success: true });
  };
  await Promise.all([client.post("/contacts", { name: "A" }), client.post("/contacts", { name: "B" })]);
  assert.equal(refreshCalls, 1);
  assert.deepEqual(payloads, [{ name: "A" }, { name: "B" }]);
  assert.equal(values.get("refreshToken"), "new-refresh");
});

test("UT073-02 rejected refresh clears credentials and never loops", async () => {
  session();
  let calls = 0;
  globalThis.fetch = async () => { calls++; return json({ message: "Invalid token" }, 401); };
  await assert.rejects(new ApiClient("http://api.test").get("/contacts"));
  assert.equal(calls, 2);
  assert.equal(values.size, 0);
});

test("UT073-03 a transient refresh error preserves the token for a later attempt", async () => {
  session();
  globalThis.fetch = async url => json({}, url.endsWith("/auth/refresh") ? 503 : 401);
  await assert.rejects(new ApiClient("http://api.test").get("/contacts"), error => error.status === 503);
  assert.equal(values.get("refreshToken"), "refresh");
});

test("UT073-04 a refresh finishing after logout cannot restore the session", async () => {
  session();
  let finish;
  let began;
  const started = new Promise(resolve => { began = resolve; });
  globalThis.fetch = async url => {
    if (url.endsWith("/auth/refresh")) {
      began();
      return new Promise(resolve => { finish = () => resolve(refreshed()); });
    }
    return json({}, 401);
  };
  const pending = new ApiClient("http://api.test").get("/contacts");
  await started;
  clearAuthSession();
  finish();
  await assert.rejects(pending);
  assert.equal(values.size, 0);
});

test("UT072-06 a retried request returning 401 stops after one refresh", async () => {
  session();
  let calls = 0;
  globalThis.fetch = async url => { calls++; return url.endsWith("/auth/refresh") ? refreshed() : json({}, 401); };
  await assert.rejects(new ApiClient("http://api.test").get("/contacts"));
  assert.equal(calls, 3);
  assert.equal(values.size, 0);
});

test("UT073-05 refreshSession rejects a response for another user and clears credentials", async () => {
  session();
  globalThis.fetch = async () => json({ success: true, data: {
    token: "new-access",
    refreshToken: "new-refresh",
    userId: "another-user",
    loginType: "USER",
    expiresAt: new Date(Date.now() + 60_000).toISOString(),
  } });
  await assert.rejects(new ApiClient("http://api.test").refreshSession(), /refresh response is invalid/i);
  assert.equal(values.size, 0);
});

test("UT073-06 refreshSession rejects before fetch when no refresh token exists", async () => {
  values.clear();
  let called = false;
  globalThis.fetch = async () => { called = true; return refreshed(); };
  await assert.rejects(new ApiClient("http://api.test").refreshSession(), /Please sign in again/);
  assert.equal(called, false);
});

for (const [id, overrides] of [
  ["UT073-07", { token: "" }],
  ["UT073-08", { loginType: "STAFF" }],
  ["UT073-09", { expiresAt: new Date(Date.now() - 1).toISOString() }],
]) {
  test(`${id} refreshSession rejects an invalid refresh response and clears credentials`, async () => {
    session();
    globalThis.fetch = async () => json({ success: true, data: {
      token: "new-access",
      refreshToken: "new-refresh",
      userId: "user",
      loginType: "USER",
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
      ...overrides,
    } });
    await assert.rejects(new ApiClient("http://api.test").refreshSession(), /refresh response is invalid/i);
    assert.equal(values.size, 0);
  });
}

test("UT073-10 refreshSession skips the request when another context already rotated the token", async () => {
  session();
  const navigatorDescriptor = Object.getOwnPropertyDescriptor(globalThis, "navigator");
  let releaseLock;
  let fetchCalled = false;
  try {
    Object.defineProperty(globalThis, "navigator", {
      configurable: true,
      value: { locks: { request: async (_name, callback) => {
        await new Promise(resolve => { releaseLock = resolve; });
        return callback();
      } } },
    });
    globalThis.fetch = async () => {
      fetchCalled = true;
      return refreshed();
    };
    const pending = new ApiClient("http://api.test").refreshSession();
    values.set("refreshToken", "already-rotated");
    releaseLock();
    await pending;
    assert.equal(fetchCalled, false);
    assert.equal(values.get("refreshToken"), "already-rotated");
  } finally {
    if (navigatorDescriptor) Object.defineProperty(globalThis, "navigator", navigatorDescriptor);
    else delete globalThis.navigator;
  }
});

test("rate limiting exposes Retry-After without retrying", async () => {
  values.clear();
  globalThis.fetch = async () => json({ message: "Wait" }, 429, { "Retry-After": "42" });
  await assert.rejects(authService.resendRegistrationOtp({ email: "user@example.com" }),
    error => error.status === 429 && error.retryAfter === 42);
});

test("reset rejects weak or mismatched passwords before calling API and sends confirmation", async () => {
  session();
  let sent;
  globalThis.fetch = async (url, options) => { sent = { url, body: JSON.parse(options.body) }; return json({ success: true }); };
  const request = { email: "user@example.com", loginType: "USER", resetToken: "reset",
    newPassword: "aaaaaaaa", confirmPassword: "aaaaaaaa" };
  await assert.rejects(authService.resetPassword(request));
  request.newPassword = "Str0ng!Pass";
  await assert.rejects(authService.resetPassword(request));
  assert.equal(sent, undefined);
  request.confirmPassword = request.newPassword;
  await authService.resetPassword(request);
  assert.ok(sent.url.endsWith("/auth/reset-password"));
  assert.equal(sent.body.confirmPassword, "Str0ng!Pass");
  assert.equal(values.size, 0);
});

test("resend registration uses the API and logout clears both tokens on failure", async () => {
  session();
  let sent;
  globalThis.fetch = async (url, options) => { sent = { url, body: JSON.parse(options.body) }; return json({ success: true, data: { challengeId: "renewed-id" } }); };
  sessionStorage.setItem("registration_challenge_id", "previous-id");
  await authService.resendRegistrationOtp({ email: " user@example.com " });
  assert.ok(sent.url.endsWith("/auth/resend-registration-otp"));
  assert.deepEqual(sent.body, { email: "user@example.com", challengeId: "previous-id" });
  assert.equal(sessionStorage.getItem("registration_challenge_id"), "renewed-id");
  globalThis.fetch = async () => json({}, 503);
  await assert.rejects(authService.logout());
  assert.equal(values.size, 0);
});


for (const path of ["/auth/login_user", "/auth/login_staff"]) {
  test(`${path} treats invalid credentials as a public authentication failure without refreshing`, async () => {
    session();
    const calls = [];
    globalThis.fetch = async url => { calls.push(url); return json({ message: "Invalid credentials." }, 401); };
    const client = new ApiClient("http://localhost:5080/api", 1000);
    await assert.rejects(client.post(path, { username: "a", password: "wrong" }), error => error.status === 401);
    assert.deepEqual(calls, [`http://localhost:5080/api${path}`]);
    assert.equal(values.get("accessToken"), "expired");
    assert.equal(values.get("refreshToken"), "refresh");
  });
}
