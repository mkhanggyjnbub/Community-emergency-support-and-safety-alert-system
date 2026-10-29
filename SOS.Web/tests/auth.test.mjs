const registrationValues = new Map();
globalThis.sessionStorage = { getItem: key => registrationValues.get(key) ?? null, setItem: (key, value) => registrationValues.set(key, value), removeItem: key => registrationValues.delete(key) };
import test from "node:test";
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

const roles = [
  ["USER", "Customer", "index.html"],
  ["USER", "Supporter", "pages/rescue/rescue-management.html"],
  ["STAFF", "Administrator", "pages/dashboard/dashboard.html"],
  ["STAFF", "MapModerator", "pages/map/map.html"],
  ["STAFF", "Dispatcher", "pages/sos/sos-monitoring.html"],
];

for (const [loginType, role, destination] of roles) {
  test(`${role} logs in with the API contract and reaches ${destination}`, async () => {
    values.clear();
    const calls = [];
    globalThis.fetch = async (url, options) => {
      calls.push({ url, options });
      if (url.endsWith("/auth/login")) {
        return json({ success: true, data: {
          token: "test-token", refreshToken: "refresh-token", userId: "user-id", loginType,
          expiresAt: new Date(Date.now() + 60_000).toISOString(),
        } });
      }
      return json({ success: true, data: { userId: "user-id", loginType, role } });
    };

    const session = await authService.login({ username: "a@example.test", password: "secret", loginType });
    assert.equal(roleDestination(session).endsWith(destination), true);
    assert.deepEqual(JSON.parse(calls[0].options.body), {
      username: "a@example.test", password: "secret", loginType,
      deviceIdentifier: values.get("loginDeviceIdentifier"), deviceName: "Web browser", platform: "web",
    });
    assert.equal(calls[0].url, "http://localhost:5080/api/auth/login");
    assert.equal(calls[1].url, "http://localhost:5080/api/auth/session");
    assert.equal(calls[1].options.headers.Authorization, "Bearer test-token");
    assert.equal(values.get("accessToken"), "test-token");
    assert.equal(values.get("refreshToken"), "refresh-token");
  });
}

test("Google login uses the existing user identity and session storage", async () => {
  values.clear();
  const calls = [];
  globalThis.fetch = async (url, options) => {
    calls.push({ url, options });
    return url.endsWith("/auth/google")
      ? json({ success: true, data: { token: "google-session", refreshToken: "refresh", userId: "existing-user", loginType: "USER", expiresAt: new Date(Date.now() + 60000).toISOString() } })
      : json({ success: true, data: { userId: "existing-user", loginType: "USER", role: "Customer" } });
  };
  const result = await authService.googleLogin("google-id-token");
  assert.equal(result.userId, "existing-user");
  assert.equal(calls[0].url, "http://localhost:5080/api/auth/google");
  assert.equal(JSON.parse(calls[0].options.body).idToken, "google-id-token");
  assert.equal(values.get("authUserId"), "existing-user");
});

test("login and role paths resolve at root and /SOS.Web/", () => {
  for (const base of ["http://localhost:8080/", "http://localhost:8080/SOS.Web/"]) {
    assert.equal(loginPage("USER", base), `${base}pages/auth/user_login.html`);
    assert.equal(loginPage("STAFF", base), `${base}pages/auth/staff_login.html`);
    for (const [loginType, role, destination] of roles) {
      assert.equal(roleDestination({ loginType, role }, base), `${base}${destination}`);
    }
  }
});

test("failed login keeps the user on the form without a session", async () => {
  values.set("accessToken", "old-token");
  globalThis.fetch = async () => json({ success: false, message: "Invalid username or password." }, 401);
  await assert.rejects(authService.login({ username: "bad", password: "bad", loginType: "USER" }),
    /Invalid username or password/);
  assert.equal(values.has("accessToken"), false);
});

test("invalid role never leaves a session", async () => {
  values.clear();
  globalThis.fetch = async (url) => url.endsWith("/auth/login")
    ? json({ success: true, data: { token: "token", refreshToken: "refresh-token", userId: "id", loginType: "USER",
      expiresAt: new Date(Date.now() + 60_000).toISOString() } })
    : json({ success: true, data: { userId: "id", loginType: "USER", role: "Administrator" } });
  await assert.rejects(authService.login({ username: "a", password: "b", loginType: "USER" }));
  assert.equal(values.has("accessToken"), false);
});

test("expired login response never leaves a session", async () => {
  values.clear();
  globalThis.fetch = async () => json({ success: true, data: {
    token: "token", refreshToken: "refresh-token", userId: "id", loginType: "USER",
    expiresAt: new Date(Date.now() - 60_000).toISOString(),
  } });
  await assert.rejects(authService.login({ username: "a", password: "b", loginType: "USER" }));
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

test("revoked session clears local token and logout clears it after server failure", async () => {
  values.set("accessToken", "revoked");
  globalThis.fetch = async () => json({ success: false, message: "Unauthorized" }, 401);
  await assert.rejects(authService.getSession());
  assert.equal(values.has("accessToken"), false);
  values.set("accessToken", "token");
  await assert.rejects(authService.logout());
  assert.equal(values.has("accessToken"), false);
});

test("register validates locally and posts camelCase payload through apiClient", async () => {
  values.clear();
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
});

test("register rejects weak password and mismatch without calling the API", async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return json({}); };
  const base = { fullName: "An", phone: "0918765432", email: "an@example.test" };

  await assert.rejects(authService.register({ ...base, password: "weak", confirmPassword: "weak" }));
  await assert.rejects(authService.register({ ...base, password: "Str0ng!Pass", confirmPassword: "Other!Pass1" }),
    /do not match/);
  assert.equal(called, false);
});

test("verifyEmail surfaces the backend error message on conflict", async () => {
  globalThis.fetch = async () => json({ success: false, message: "Email is already registered." }, 409);
  await assert.rejects(authService.verifyEmail({ email: "an@example.test", otp: "123456" }),
    (error) => error.status === 409 && error.message === "Email is already registered.");
});


test("registration challenge follows resend and is consumed after verification", async () => {
  const sent = [];
  globalThis.fetch = async (url, options) => {
    sent.push({ url, body: JSON.parse(options.body) });
    return json({ success: true, data: { challengeId: url.endsWith('/register') ? 'first-id' : 'renewed-id' } });
  };
  await authService.register({ fullName: 'User', phone: '0918765432', email: 'user@example.test', password: 'Str0ng!Pass', confirmPassword: 'Str0ng!Pass' });
  assert.equal(sessionStorage.getItem('registration_challenge_id'), 'first-id');
  await authService.resendRegistrationOtp({ email: 'user@example.test' });
  assert.equal(sent[1].body.challengeId, 'first-id');
  await authService.verifyEmail({ email: 'user@example.test', otp: '123456' });
  assert.equal(sent[2].body.challengeId, 'renewed-id');
  assert.equal(sessionStorage.getItem('registration_challenge_id'), null);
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
    for (const status of [400, 410, 503]) {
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
      await import(`../js/pages/auth/reset_password.js?status=${status}`);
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

for (const [role, destination] of [["Administrator", "pages/dashboard/dashboard.html"], ["Dispatcher", "pages/sos/sos-monitoring.html"], ["MapModerator", "pages/map/map.html"]]) {
  test(`Google staff login preserves ${role} identity and destination`, async () => {
    values.clear(); const calls = [];
    globalThis.fetch = async (url, options) => {
      calls.push({ url, options });
      return url.endsWith("/auth/google")
        ? json({ success: true, data: { token: "staff-google-token", refreshToken: "refresh", userId: "staff-id", loginType: "STAFF", expiresAt: new Date(Date.now() + 60000).toISOString() } })
        : json({ success: true, data: { userId: "staff-id", loginType: "STAFF", role } });
    };
    const session = await authService.googleLogin("google-token", "existing-app-password", "STAFF");
    const body = JSON.parse(calls[0].options.body);
    assert.equal(body.loginType, "STAFF"); assert.equal(body.existingPassword, "existing-app-password");
    assert.equal(values.get("authLoginType"), "STAFF"); assert.equal(values.get("authUserId"), "staff-id");
    assert.ok(roleDestination(session).endsWith(destination));
  });
}
