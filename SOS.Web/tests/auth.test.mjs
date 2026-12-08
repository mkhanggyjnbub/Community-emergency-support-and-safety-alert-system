const registrationValues = new Map();
globalThis.sessionStorage = { getItem: key => registrationValues.get(key) ?? null, setItem: (key, value) => registrationValues.set(key, value), removeItem: key => registrationValues.delete(key) };
import { test } from "vitest";
import assert from "node:assert/strict";

const values = new Map();
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { authService, roleDestination, loginPage } = await import("../js/services/authService.js");

function json(body, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function unsignedToken(claims) {
  const encode = value => Buffer.from(JSON.stringify(value)).toString("base64url");
  return `${encode({ alg: "none", typ: "JWT" })}.${encode(claims)}.`;
}

const roleDestinations = [
  ["USER", "Customer", "index.html"],
  ["USER", "Supporter", "pages/rescue/rescue-management.html"],
  ["STAFF", "Administrator", "pages/dashboard/dashboard.html"],
  ["STAFF", "MapModerator", "pages/dashboard/dashboard.html"],
  ["STAFF", "Dispatcher", "pages/dashboard/dashboard.html"],
];

test("UT074-01 password login stores a valid Customer session without a browser device identifier", async () => {
  values.clear();
  const calls = [];
  globalThis.fetch = async (url, options) => {
    calls.push({ url, options });
    if (url.endsWith("/auth/login")) {
      return json({ success: true, data: {
        token: "test-token", refreshToken: "refresh-token", userId: "user-id", loginType: "USER",
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
      } });
    }
    return json({ success: true, data: { userId: "user-id", loginType: "USER", role: "Customer" } });
  };

  const session = await authService.login({ username: "a@example.test", password: "secret", loginType: "USER" });
  const request = JSON.parse(calls[0].options.body);
  assert.equal(session.role, "Customer");
  assert.equal(calls[0].url, "http://localhost:5080/api/auth/login");
  assert.equal(calls[1].url, "http://localhost:5080/api/auth/session");
  assert.equal(calls[1].options.headers.Authorization, "Bearer test-token");
  assert.deepEqual(request, {
    username: "a@example.test",
    password: "secret",
    loginType: "USER",
    platform: "web",
  });
  assert.equal(values.has("loginDeviceIdentifier"), false);
  assert.equal(values.get("accessToken"), "test-token");
  assert.equal(values.get("refreshToken"), "refresh-token");
  assert.equal(values.get("authUserId"), "user-id");
  assert.equal(values.get("authLoginType"), "USER");
  assert.ok(values.get("authSessionId"));
});

test.each([["USER", "Customer"], ["STAFF", "Dispatcher"]])(
  "UT074-02 Google login for %s removes the legacy browser device identifier",
  async (loginType, role) => {
    values.clear();
    values.set("loginDeviceIdentifier", "known-device");
    const calls = [];
    globalThis.fetch = async (url, options) => {
      calls.push({ url, options });
      if (url.endsWith("/auth/google")) {
        return json({ success: true, data: {
          token: "google-session", refreshToken: "refresh", userId: "existing-user", loginType,
          expiresAt: new Date(Date.now() + 60_000).toISOString(),
        } });
      }
      return json({ success: true, data: { userId: "existing-user", loginType, role } });
    };

    const result = await authService.googleLogin("google-id-token", undefined, loginType);
    assert.equal(result.userId, "existing-user");
    assert.equal(calls[0].url, "http://localhost:5080/api/auth/google");
    assert.deepEqual(JSON.parse(calls[0].options.body), {
      idToken: "google-id-token",
      loginType,
      platform: "web",
    });
    assert.equal(values.has("loginDeviceIdentifier"), false);
    assert.equal(values.get("authUserId"), "existing-user");
  },
);

test("loginPage resolves user and staff login paths at both Web roots", () => {
  for (const base of ["http://localhost:8080/", "http://localhost:8080/SOS.Web/"]) {
    assert.equal(loginPage("USER", base), `${base}pages/auth/user_login.html`);
    assert.equal(loginPage("STAFF", base), `${base}pages/auth/staff_login.html`);
  }
});

for (const [index, [loginType, role, destination]] of roleDestinations.entries()) {
  const id = `UT091-${String(index + 1).padStart(2, "0")}`;
  test(`${id} roleDestination resolves ${role} for ${loginType}`, () => {
    for (const base of ["http://localhost:8080/", "http://localhost:8080/SOS.Web/"]) {
      assert.equal(roleDestination({ loginType, role }, base), `${base}${destination}`);
    }
  });
}

test("UT091-06 roleDestination rejects a USER role with STAFF login type", () => {
  assert.equal(roleDestination({ role: "Customer", loginType: "STAFF" }), null);
});

test("UT091-07 roleDestination rejects a STAFF role with USER login type", () => {
  assert.equal(roleDestination({ role: "Administrator", loginType: "USER" }), null);
});

test("UT091-08 roleDestination rejects an unknown role", () => {
  assert.equal(roleDestination({ role: "Unknown", loginType: "USER" }), null);
});

test("UT091-09 roleDestination rejects a missing session", () => {
  assert.equal(roleDestination(null), null);
});

test("UT074-03 failed backend login clears the previous session", async () => {
  values.clear();
  values.set("accessToken", "old-token");
  values.set("refreshToken", "old-refresh");
  globalThis.fetch = async () => json({ success: false, message: "Invalid username or password." }, 401);
  await assert.rejects(authService.login({ username: "bad", password: "bad", loginType: "USER" }),
    /Invalid username or password/);
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

for (const [id, overrides] of [
  ["UT074-04", { token: "" }],
  ["UT074-05", { loginType: "STAFF" }],
  ["UT074-06", { userId: "" }],
  ["UT074-07", { expiresAt: new Date(Date.now() - 60_000).toISOString() }],
]) {
  test(`${id} login rejects an invalid authentication response`, async () => {
    values.clear();
    let calls = 0;
    globalThis.fetch = async () => {
      calls++;
      return json({ success: true, data: {
        token: "token",
        refreshToken: "refresh-token",
        userId: "id",
        loginType: "USER",
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        ...overrides,
      } });
    };
    await assert.rejects(
      authService.login({ username: "a", password: "b", loginType: "USER" }),
      /The login response is invalid/,
    );
    assert.equal(calls, 1);
    assert.equal(values.has("accessToken"), false);
    assert.equal(values.has("refreshToken"), false);
  });
}

test("UT074-08 login rejects an unsupported role and clears the created session", async () => {
  values.clear();
  globalThis.fetch = async (url) => url.endsWith("/auth/login")
    ? json({ success: true, data: { token: "token", refreshToken: "refresh-token", userId: "id", loginType: "USER",
      expiresAt: new Date(Date.now() + 60_000).toISOString() } })
    : json({ success: true, data: { userId: "id", loginType: "USER", role: "Administrator" } });
  await assert.rejects(
    authService.login({ username: "a", password: "b", loginType: "USER" }),
    /The account role is not supported/,
  );
  assert.equal(values.has("accessToken"), false);
});

test("UT074-09 login rejects a session belonging to another user and clears credentials", async () => {
  values.clear();
  globalThis.fetch = async url => url.endsWith("/auth/login")
    ? json({ success: true, data: {
      token: "token", refreshToken: "refresh-token", userId: "id", loginType: "USER",
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    } })
    : json({ success: true, data: { userId: "other-id", loginType: "USER", role: "Customer" } });
  await assert.rejects(
    authService.login({ username: "a", password: "b", loginType: "USER" }),
    /The account role is not supported/,
  );
  assert.equal(values.has("accessToken"), false);
});

test("login form shows API errors without navigating", async () => {
  values.clear();
  const { mountLogin } = await import("../js/pages/auth/login.js");
  let submit;
  let destination;
  window.location.assign = (url) => { destination = url; };
  const button = { disabled: false };
  const feedback = { hidden: true, textContent: "", focus() {} };
  const form = {
    dataset: { loginType: "STAFF" },
    elements: { username: { value: " staff@example.test " }, password: { value: "bad" } },
    querySelector: (selector) => selector === '[data-login-error]' ? feedback : button,
    addEventListener: (_name, handler) => { submit = handler; },
  };
  mountLogin(form);
  globalThis.fetch = async () => json({ success: false, message: "Invalid username or password." }, 401);
  await submit({ preventDefault() {} });
  assert.equal(feedback.hidden, false);
  assert.match(feedback.textContent, /Invalid username or password/);
  assert.equal(destination, undefined);
  assert.equal(button.disabled, false);
});

test("UT077-03 getSession clears credentials and rethrows a 401 response", async () => {
  values.clear();
  values.set("accessToken", "revoked");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: false, message: "Unauthorized" }, 401);
  await assert.rejects(authService.getSession(), error => error.status === 401 && error.message === "Unauthorized");
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

test("UT075-01 register validates locally and posts a normalized camelCase payload", async () => {
  values.clear();
  registrationValues.delete("registration_challenge_id");
  const calls = [];
  globalThis.fetch = async (url, options) => {
    calls.push({ url, options });
    return json({ success: true, data: { challengeId: "registration-id" }, message: "OTP sent successfully." });
  };

  const message = await authService.register({
    fullName: " An ", phone: "091 876 5432", email: " an@example.test ",
    password: "Str0ng!Pass", confirmPassword: "Str0ng!Pass",
  });

  assert.equal(message, "OTP sent successfully.");
  assert.equal(calls[0].url, "http://localhost:5080/api/auth/register");
  assert.deepEqual(JSON.parse(calls[0].options.body), {
    fullName: "An", phone: "091 876 5432", email: "an@example.test", password: "Str0ng!Pass",
  });
  assert.equal(sessionStorage.getItem("registration_challenge_id"), "registration-id");
});

test("UT075-02 register rejects a weak password without calling the API", async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return json({}); };
  const base = { fullName: "An", phone: "0918765432", email: "an@example.test" };

  await assert.rejects(
    authService.register({ ...base, password: "weak", confirmPassword: "weak" }),
    error => error.message === "Password must be at least 8 characters with upper and lower case letters, a number and a special character.",
  );
  assert.equal(called, false);
});

test("UT075-03 register rejects a password confirmation mismatch without calling the API", async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return json({}); };
  const base = { fullName: "An", phone: "0918765432", email: "an@example.test" };

  await assert.rejects(
    authService.register({ ...base, password: "Str0ng!Pass", confirmPassword: "Other!Pass1" }),
    error => error.message === "Passwords do not match.",
  );
  assert.equal(called, false);
});

for (const [id, request, message] of [
  ["UT075-04", { fullName: " ", phone: "0918765432", email: "an@example.test" }, "Full name is required."],
  ["UT075-05", { fullName: "An", phone: "123", email: "an@example.test" }, "Phone number is not valid."],
  ["UT075-06", { fullName: "An", phone: "0918765432", email: "invalid" }, "Email is not valid."],
]) {
  test(`${id} register rejects invalid required identity fields before the API`, async () => {
    let called = false;
    globalThis.fetch = async () => { called = true; return json({}); };
    await assert.rejects(authService.register({
      ...request,
      password: "Str0ng!Pass",
      confirmPassword: "Str0ng!Pass",
    }), error => error.message === message);
    assert.equal(called, false);
  });
}

test("UT075-07 register rejects a successful response without a challenge identifier", async () => {
  registrationValues.delete("registration_challenge_id");
  globalThis.fetch = async () => json({ success: true, data: {}, message: "OTP sent successfully." });
  await assert.rejects(
    authService.register({
      fullName: "An",
      phone: "0918765432",
      email: "an@example.test",
      password: "Str0ng!Pass",
      confirmPassword: "Str0ng!Pass",
    }),
    error => error instanceof Error && error.message === "The registration response is invalid.",
  );
  assert.equal(sessionStorage.getItem("registration_challenge_id"), null);
});

test("UT075-08 register propagates a backend rejection without storing a challenge", async () => {
  registrationValues.delete("registration_challenge_id");
  globalThis.fetch = async () => json({ success: false, message: "Email is already registered." }, 409);
  await assert.rejects(
    authService.register({
      fullName: "An",
      phone: "0918765432",
      email: "an@example.test",
      password: "Str0ng!Pass",
      confirmPassword: "Str0ng!Pass",
    }),
    error => error.status === 409 && error.message === "Email is already registered.",
  );
  assert.equal(sessionStorage.getItem("registration_challenge_id"), null);
});

test("UT076-01 verifyEmail submits the stored challenge and removes it after success", async () => {
  registrationValues.set("registration_challenge_id", "challenge-1");
  let request;
  globalThis.fetch = async (_url, options) => {
    request = JSON.parse(options.body);
    return json({ success: true, data: true });
  };
  await authService.verifyEmail({ email: "an@example.test", otp: "123456" });
  assert.deepEqual(request, {
    email: "an@example.test",
    otp: "123456",
    challengeId: "challenge-1",
  });
  assert.equal(sessionStorage.getItem("registration_challenge_id"), null);
});

for (const [id, otp] of [
  ["UT076-02", "12345"],
  ["UT076-03", "1234567"],
  ["UT076-04", "12a456"],
]) {
  test(`${id} verifyEmail rejects an OTP outside the six ASCII digit contract`, async () => {
    registrationValues.set("registration_challenge_id", "challenge-1");
    let called = false;
    globalThis.fetch = async () => { called = true; return json({}); };
    await assert.rejects(
      authService.verifyEmail({ email: "an@example.test", otp }),
      error => error instanceof Error && error.message === "Please enter exactly 6 digits.",
    );
    assert.equal(called, false);
    assert.equal(sessionStorage.getItem("registration_challenge_id"), "challenge-1");
  });
}

test("UT076-05 verifyEmail preserves the challenge when the backend rejects verification", async () => {
  registrationValues.set("registration_challenge_id", "challenge-1");
  globalThis.fetch = async () => json({ success: false, message: "Email is already registered." }, 409);
  await assert.rejects(
    authService.verifyEmail({ email: "an@example.test", otp: "123456" }),
    error => error.status === 409 && error.message === "Email is already registered.",
  );
  assert.equal(sessionStorage.getItem("registration_challenge_id"), "challenge-1");
});

test("UT077-01 getSession returns a supported authenticated session", async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("authUserId", "user-id");
  values.set("authLoginType", "USER");
  globalThis.fetch = async () => json({
    success: true,
    data: { userId: "user-id", loginType: "USER", role: "Customer" },
  });
  assert.deepEqual(await authService.getSession(), {
    userId: "user-id",
    loginType: "USER",
    role: "Customer",
  });
  assert.equal(values.get("accessToken"), "token");
});

test("UT077-02 getSession returns null without making a request when no access token exists", async () => {
  values.clear();
  let called = false;
  globalThis.fetch = async () => { called = true; return json({}); };
  assert.equal(await authService.getSession(), null);
  assert.equal(called, false);
});

test("UT077-04 getSession clears credentials for an invalid successful response", async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: true, data: { userId: "user-id", loginType: "USER", role: "Unknown" } });
  assert.equal(await authService.getSession(), null);
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

test("UT077-05 getSession preserves credentials and rethrows a 403 response", async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: false, message: "Forbidden" }, 403);
  await assert.rejects(authService.getSession(), error => error.status === 403 && error.message === "Forbidden");
  assert.equal(values.get("accessToken"), "token");
  assert.equal(values.get("refreshToken"), "refresh");
});

test("UT077-06 getSession preserves credentials for a non-authentication server error", async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: false, message: "Service unavailable" }, 503);
  await assert.rejects(authService.getSession(), error => error.status === 503 && error.message === "Service unavailable");
  assert.equal(values.get("accessToken"), "token");
  assert.equal(values.get("refreshToken"), "refresh");
});

test("UT077-07 getSession clears credentials for an unsuccessful 200 response envelope", async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({
    success: false,
    data: { userId: "user-id", loginType: "USER", role: "Customer" },
  });
  assert.equal(await authService.getSession(), null);
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

test("UT077-08 getSession clears credentials when the successful envelope has no user identifier", async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({
    success: true,
    data: { userId: "", loginType: "USER", role: "Customer" },
  });
  assert.equal(await authService.getSession(), null);
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

test("UT077-09 getSession reuses a valid cached session without another API request", async () => {
  values.clear();
  values.set("accessToken", unsignedToken({
    sub: "cached-user",
    role: "Customer",
    login_type: "USER",
    jti: "cache-token-id",
    exp: Math.floor(Date.now() / 1000) + 3600,
  }));
  values.set("authUserId", "cached-user");
  values.set("authLoginType", "USER");
  values.set("authSessionId", "cache-session");
  let calls = 0;
  globalThis.fetch = async () => {
    calls++;
    return json({
      success: true,
      data: { userId: "cached-user", loginType: "USER", role: "Customer" },
    });
  };

  const first = await authService.getSession({ force: true });
  const second = await authService.getSession();

  assert.deepEqual(second, first);
  assert.equal(calls, 1);
});

test("UT077-10 getSession deduplicates concurrent verification for the same identity", async () => {
  values.clear();
  values.set("accessToken", "concurrent-token");
  values.set("authUserId", "concurrent-user");
  values.set("authLoginType", "USER");
  values.set("authSessionId", "concurrent-session");
  let calls = 0;
  let releaseRequest;
  const responseReady = new Promise(resolve => { releaseRequest = resolve; });
  globalThis.fetch = async () => {
    calls++;
    await responseReady;
    return json({
      success: true,
      data: { userId: "concurrent-user", loginType: "USER", role: "Customer" },
    });
  };

  const first = authService.getSession({ force: true });
  const second = authService.getSession({ force: true });
  releaseRequest();

  assert.deepEqual(await first, await second);
  assert.equal(calls, 1);
});

test("UT077-11 getSession throttles an immediate retry after a 429 response", async () => {
  values.clear();
  values.set("accessToken", "rate-token");
  values.set("refreshToken", "rate-refresh");
  values.set("authUserId", "rate-user");
  values.set("authLoginType", "USER");
  values.set("authSessionId", "rate-session");
  let calls = 0;
  globalThis.fetch = async () => {
    calls++;
    return json({ success: false, message: "Too many requests" }, 429);
  };

  await assert.rejects(authService.getSession({ force: true }), error => error.status === 429);
  await assert.rejects(
    authService.getSession({ force: true }),
    error => error.status === 429 && error.retryAfter > 0,
  );
  assert.equal(calls, 1);
  assert.equal(values.get("accessToken"), "rate-token");
  assert.equal(values.get("refreshToken"), "rate-refresh");
});

test("UT077-12 getSession preserves a replacement session when identity changes in flight", async () => {
  values.clear();
  values.set("accessToken", "old-token");
  values.set("authUserId", "old-user");
  values.set("authLoginType", "USER");
  values.set("authSessionId", "old-session");
  let releaseRequest;
  const responseReady = new Promise(resolve => { releaseRequest = resolve; });
  globalThis.fetch = async () => {
    await responseReady;
    return json({
      success: true,
      data: { userId: "old-user", loginType: "USER", role: "Customer" },
    });
  };

  const pending = authService.getSession({ force: true });
  values.set("accessToken", "new-token");
  values.set("refreshToken", "new-refresh");
  values.set("authUserId", "new-user");
  values.set("authLoginType", "USER");
  values.set("authSessionId", "new-session");
  releaseRequest();

  await assert.rejects(pending, error => error.sessionChanged === true);
  assert.equal(values.get("accessToken"), "new-token");
  assert.equal(values.get("refreshToken"), "new-refresh");
  assert.equal(values.get("authUserId"), "new-user");
});


test("password spaces remain unchanged in registration and reset requests", async () => {
  const password = " Aa1! xyz ";
  const sent = [];
  globalThis.fetch = async (url, options) => {
    sent.push(JSON.parse(options.body));
    return json({ success: true, data: { challengeId: "challenge" } });
  };
  await authService.register({ fullName: "User", phone: "0912345678", email: "u@example.com", password, confirmPassword: password });
  await authService.resetPassword({ email: "u@example.com", resetToken: "reset", loginType: "USER", newPassword: password, confirmPassword: password });
  assert.equal(sent[0].password, password);
  assert.equal(sent[1].newPassword, password);
});


test("reset page restarts OTP only for an expired reset session", async () => {
  const originalDocument = globalThis.document;
  const originalAlert = globalThis.alert;
  const originalLocation = window.location;
  try {
    const cases = [
      [400, () => import("../js/pages/auth/reset_password.js?status-400")],
      [410, () => import("../js/pages/auth/reset_password.js?status-410")],
      [503, () => import("../js/pages/auth/reset_password.js?status-503")],
    ];
    for (const [status, loadPage] of cases) {
      registrationValues.set("temp_register_email", "u@example.com");
      registrationValues.set("reset_token", "reset");
      let submit;
      let destination;
      const button = { disabled: false };
      const form = { dataset: { loginType: "USER" }, querySelector: () => button, addEventListener: (_, callback) => { submit = callback; } };
      globalThis.document = { getElementById: id => id === "resetPasswordForm" ? form : { value: "Str0ng! Pass" } };
      globalThis.alert = () => {};
      window.location = { assign: value => { destination = value; } };
      globalThis.fetch = async () => json({ success: false, message: "Request failed" }, status);
      await loadPage();
      await submit({ preventDefault() {} });
      assert.equal(destination, status === 410 ? "./user_forgot_password.html" : undefined);
      assert.equal(registrationValues.has("reset_token"), status !== 410);
      assert.equal(button.disabled, false);
    }
  } finally {
    globalThis.document = originalDocument;
    globalThis.alert = originalAlert;
    window.location = originalLocation;
  }
});

test("Google login rejects the opposite account domain before storing tokens", async () => {
  for (const loginType of ['USER', 'STAFF']) {
    globalThis.fetch = async () => json({ success: true, data: { token: 'other-token', refreshToken: 'other-refresh', loginType: loginType === 'USER' ? 'STAFF' : 'USER', userId: 'id', expiresAt: new Date(Date.now() + 60000).toISOString() } });
    await assert.rejects(authService.googleLogin('google-test-token', undefined, loginType), /You do not have permission to access this application/);
    assert.equal(values.has('accessToken'), false);
  }
});
