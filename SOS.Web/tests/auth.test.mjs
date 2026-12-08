import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "UT074-01 password login stores a valid Customer session without a browser device identifier": "[UT074-01] Login_StoresSessionWithoutBrowserDeviceIdentifier",
  "UT074-02 Google login for USER removes the legacy browser device identifier": "[UT529-01] GoogleLogin_RemovesLegacyBrowserDeviceIdentifier",
  "loginPage resolves user and staff login paths at both Web roots": "[UT530-01] LoginPage_LoginPageResolvesUserAndStaffLoginPathsAtBothWebRoots_LoginPageResolvesUserAndStaffLoginPathsAtBothWebRoots",
  "UT091-01 roleDestination resolves Customer for USER": "[UT091-01] RoleDestination_RoleDestinationResolvesCustomerForUSER_RoleDestinationResolvesCustomerForUSER",
  "UT091-02 roleDestination resolves Supporter for USER": "[UT091-02] RoleDestination_RoleDestinationResolvesSupporterForUSER_RoleDestinationResolvesSupporterForUSER",
  "UT091-03 roleDestination resolves Administrator for STAFF": "[UT091-03] RoleDestination_RoleDestinationResolvesAdministratorForSTAFF_RoleDestinationResolvesAdministratorForSTAFF",
  "UT091-04 roleDestination resolves MapModerator for STAFF": "[UT091-04] RoleDestination_RoleDestinationResolvesMapModeratorForSTAFF_RoleDestinationResolvesMapModeratorForSTAFF",
  "UT091-05 roleDestination resolves Dispatcher for STAFF": "[UT091-05] RoleDestination_RoleDestinationResolvesDispatcherForSTAFF_RoleDestinationResolvesDispatcherForSTAFF",
  "UT091-06 roleDestination rejects a USER role with STAFF login type": "[UT091-06] RoleDestination_AUSERRoleWithSTAFFLoginType_RejectsAUSERRoleWithSTAFFLoginType",
  "UT091-07 roleDestination rejects a STAFF role with USER login type": "[UT091-07] RoleDestination_ASTAFFRoleWithUSERLoginType_RejectsASTAFFRoleWithUSERLoginType",
  "UT091-08 roleDestination rejects an unknown role": "[UT091-08] RoleDestination_AnUnknownRole_RejectsAnUnknownRole",
  "UT091-09 roleDestination rejects a missing session": "[UT091-09] RoleDestination_AMissingSession_RejectsAMissingSession",
  "UT074-03 failed backend login clears the previous session": "[UT074-02] Login_FailedBackendLoginClearsThePreviousSession_UT07403FailedBackendLoginClearsThePreviousSession",
  "UT074-04 login rejects an invalid authentication response": "[UT074-03] Login_AnInvalidAuthenticationResponse_RejectsAnInvalidAuthenticationResponse",
  "UT074-05 login rejects an invalid authentication response": "[UT074-04] Login_AnInvalidAuthenticationResponse_RejectsAnInvalidAuthenticationResponse",
  "UT074-06 login rejects an invalid authentication response": "[UT074-05] Login_AnInvalidAuthenticationResponse_RejectsAnInvalidAuthenticationResponse",
  "UT074-07 login rejects an invalid authentication response": "[UT074-06] Login_AnInvalidAuthenticationResponse_RejectsAnInvalidAuthenticationResponse",
  "UT074-08 login rejects an unsupported role and clears the created session": "[UT074-07] Login_AnUnsupportedRoleAndClearsTheCreatedSession_RejectsAnUnsupportedRoleAndClearsTheCreatedSession",
  "UT074-09 login rejects a session belonging to another user and clears credentials": "[UT074-08] Login_ASessionBelongingToAnotherUserAndClearsCredentials_RejectsASessionBelongingToAnotherUserAndClearsCredentials",
  "login form shows API errors without navigating": "[UT074-09] Login_APIErrorsWithoutNavigating_ShowsAPIErrorsWithoutNavigating",
  "UT077-03 getSession clears credentials and rethrows a 401 response": "[UT077-03] GetSession_GetSessionClearsCredentialsAndRethrowsA401Response_GetSessionClearsCredentialsAndRethrowsA401Response",
  "UT075-01 register validates locally and posts a normalized camelCase payload": "[UT075-01] Register_RegisterValidatesLocallyAndPostsANormalizedCamelCasePayload_UT07501RegisterValidatesLocallyAndPostsANormalizedCamelCasePayload",
  "UT075-02 register rejects a weak password without calling the API": "[UT075-02] Register_AWeakPasswordWithoutCallingTheAPI_RejectsAWeakPasswordWithoutCallingTheAPI",
  "UT075-03 register rejects a password confirmation mismatch without calling the API": "[UT075-03] Register_APasswordConfirmationMismatchWithoutCallingTheAPI_RejectsAPasswordConfirmationMismatchWithoutCallingTheAPI",
  "UT075-04 register rejects invalid required identity fields before the API": "[UT075-04] Register_InvalidRequiredIdentityFieldsBeforeTheAPI_RejectsInvalidRequiredIdentityFieldsBeforeTheAPI",
  "UT075-05 register rejects invalid required identity fields before the API": "[UT075-05] Register_InvalidRequiredIdentityFieldsBeforeTheAPI_RejectsInvalidRequiredIdentityFieldsBeforeTheAPI",
  "UT075-06 register rejects invalid required identity fields before the API": "[UT075-06] Register_InvalidRequiredIdentityFieldsBeforeTheAPI_RejectsInvalidRequiredIdentityFieldsBeforeTheAPI",
  "UT075-07 register rejects a successful response without a challenge identifier": "[UT075-07] Register_ASuccessfulResponseWithoutAChallengeIdentifier_RejectsASuccessfulResponseWithoutAChallengeIdentifier",
  "UT075-08 register propagates a backend rejection without storing a challenge": "[UT075-08] Register_RegisterPropagatesABackendRejectionWithoutStoringAChallenge_UT07508RegisterPropagatesABackendRejectionWithoutStoringAChallenge",
  "UT076-01 verifyEmail submits the stored challenge and removes it after success": "[UT076-01] VerifyEmail_VerifyEmailSubmitsTheStoredChallengeAndRemovesItAfterSuccess_UT07601VerifyEmailSubmitsTheStoredChallengeAndRemovesItAfterSuccess",
  "UT076-02 verifyEmail rejects an OTP outside the six ASCII digit contract": "[UT076-02] VerifyEmail_AnOTPOutsideTheSixASCIIDigitContract_RejectsAnOTPOutsideTheSixASCIIDigitContract",
  "UT076-03 verifyEmail rejects an OTP outside the six ASCII digit contract": "[UT076-03] VerifyEmail_AnOTPOutsideTheSixASCIIDigitContract_RejectsAnOTPOutsideTheSixASCIIDigitContract",
  "UT076-04 verifyEmail rejects an OTP outside the six ASCII digit contract": "[UT076-04] VerifyEmail_AnOTPOutsideTheSixASCIIDigitContract_RejectsAnOTPOutsideTheSixASCIIDigitContract",
  "UT076-05 verifyEmail preserves the challenge when the backend rejects verification": "[UT076-05] VerifyEmail_TheChallengeWhenTheBackendRejectsVerification_PreservesTheChallengeWhenTheBackendRejectsVerification",
  "UT077-01 getSession returns a supported authenticated session": "[UT077-01] GetSession_ASupportedAuthenticatedSession_ReturnsASupportedAuthenticatedSession",
  "UT077-02 getSession returns null without making a request when no access token exists": "[UT077-02] GetSession_NullWithoutMakingARequestWhenNoAccessTokenExists_ReturnsNullWithoutMakingARequestWhenNoAccessTokenExists",
  "UT077-04 getSession clears credentials for an invalid successful response": "[UT077-04] GetSession_GetSessionClearsCredentialsForAnInvalidSuccessfulResponse_GetSessionClearsCredentialsForAnInvalidSuccessfulResponse",
  "UT077-05 getSession preserves credentials and rethrows a 403 response": "[UT077-05] GetSession_CredentialsAndRethrowsA403Response_PreservesCredentialsAndRethrowsA403Response",
  "UT077-06 getSession preserves credentials for a non-authentication server error": "[UT077-06] GetSession_CredentialsForANonAuthenticationServerError_PreservesCredentialsForANonAuthenticationServerError",
  "UT077-07 getSession clears credentials for an unsuccessful 200 response envelope": "[UT077-07] GetSession_GetSessionClearsCredentialsForAnUnsuccessful200ResponseEnvelope_GetSessionClearsCredentialsForAnUnsuccessful200ResponseEnvelope",
  "UT077-08 getSession clears credentials when the successful envelope has no user identifier": "[UT077-08] GetSession_GetSessionClearsCredentialsWhenTheSuccessfulEnvelopeHasNoUserIdentifier_GetSessionClearsCredentialsWhenTheSuccessfulEnvelopeHasNoUserIdentifier",
  "UT077-09 getSession reuses a valid cached session without another API request": "[UT077-09] GetSession_GetSessionReusesAValidCachedSessionWithoutAnotherAPIRequest_GetSessionReusesAValidCachedSessionWithoutAnotherAPIRequest",
  "UT077-10 getSession deduplicates concurrent verification for the same identity": "[UT077-10] GetSession_GetSessionDeduplicatesConcurrentVerificationForTheSameIdentity_GetSessionDeduplicatesConcurrentVerificationForTheSameIdentity",
  "UT077-11 getSession throttles an immediate retry after a 429 response": "[UT077-11] GetSession_GetSessionThrottlesAnImmediateRetryAfterA429Response_GetSessionThrottlesAnImmediateRetryAfterA429Response",
  "UT077-12 getSession preserves a replacement session when identity changes in flight": "[UT077-12] GetSession_AReplacementSessionWhenIdentityChangesInFlight_PreservesAReplacementSessionWhenIdentityChangesInFlight",
  "password spaces remain unchanged in registration and reset requests": "[UT531-01] Register_PasswordSpacesRemainUnchangedInRegistrationAndResetRequests_PasswordSpacesRemainUnchangedInRegistrationAndResetRequests",
  "Google login rejects the opposite account domain before storing tokens": "[UT529-02] GoogleLogin_TheOppositeAccountDomainBeforeStoringTokens_RejectsTheOppositeAccountDomainBeforeStoringTokens"
};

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

test(reportCaseTitle("UT074-01 password login stores a valid Customer session without a browser device identifier", reportTitles), async () => {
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

reportEach(test, reportTitles, [["USER", "Customer"], ["STAFF", "Dispatcher"]])(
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

test(reportCaseTitle("loginPage resolves user and staff login paths at both Web roots", reportTitles), () => {
  for (const base of ["http://localhost:8080/", "http://localhost:8080/SOS.Web/"]) {
    assert.equal(loginPage("USER", base), `${base}pages/auth/user_login.html`);
    assert.equal(loginPage("STAFF", base), `${base}pages/auth/staff_login.html`);
  }
});

for (const [index, [loginType, role, destination]] of roleDestinations.entries()) {
  const id = `UT091-${String(index + 1).padStart(2, "0")}`;
  test(reportCaseTitle(`${id} roleDestination resolves ${role} for ${loginType}`, reportTitles), () => {
    for (const base of ["http://localhost:8080/", "http://localhost:8080/SOS.Web/"]) {
      assert.equal(roleDestination({ loginType, role }, base), `${base}${destination}`);
    }
  });
}

test(reportCaseTitle("UT091-06 roleDestination rejects a USER role with STAFF login type", reportTitles), () => {
  assert.equal(roleDestination({ role: "Customer", loginType: "STAFF" }), null);
});

test(reportCaseTitle("UT091-07 roleDestination rejects a STAFF role with USER login type", reportTitles), () => {
  assert.equal(roleDestination({ role: "Administrator", loginType: "USER" }), null);
});

test(reportCaseTitle("UT091-08 roleDestination rejects an unknown role", reportTitles), () => {
  assert.equal(roleDestination({ role: "Unknown", loginType: "USER" }), null);
});

test(reportCaseTitle("UT091-09 roleDestination rejects a missing session", reportTitles), () => {
  assert.equal(roleDestination(null), null);
});

test(reportCaseTitle("UT074-03 failed backend login clears the previous session", reportTitles), async () => {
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
  test(reportCaseTitle(`${id} login rejects an invalid authentication response`, reportTitles), async () => {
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

test(reportCaseTitle("UT074-08 login rejects an unsupported role and clears the created session", reportTitles), async () => {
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

test(reportCaseTitle("UT074-09 login rejects a session belonging to another user and clears credentials", reportTitles), async () => {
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

test(reportCaseTitle("login form shows API errors without navigating", reportTitles), async () => {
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

test(reportCaseTitle("UT077-03 getSession clears credentials and rethrows a 401 response", reportTitles), async () => {
  values.clear();
  values.set("accessToken", "revoked");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: false, message: "Unauthorized" }, 401);
  await assert.rejects(authService.getSession(), error => error.status === 401 && error.message === "Unauthorized");
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

test(reportCaseTitle("UT075-01 register validates locally and posts a normalized camelCase payload", reportTitles), async () => {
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

test(reportCaseTitle("UT075-02 register rejects a weak password without calling the API", reportTitles), async () => {
  let called = false;
  globalThis.fetch = async () => { called = true; return json({}); };
  const base = { fullName: "An", phone: "0918765432", email: "an@example.test" };

  await assert.rejects(
    authService.register({ ...base, password: "weak", confirmPassword: "weak" }),
    error => error.message === "Password must be at least 8 characters with upper and lower case letters, a number and a special character.",
  );
  assert.equal(called, false);
});

test(reportCaseTitle("UT075-03 register rejects a password confirmation mismatch without calling the API", reportTitles), async () => {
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
  test(reportCaseTitle(`${id} register rejects invalid required identity fields before the API`, reportTitles), async () => {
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

test(reportCaseTitle("UT075-07 register rejects a successful response without a challenge identifier", reportTitles), async () => {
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

test(reportCaseTitle("UT075-08 register propagates a backend rejection without storing a challenge", reportTitles), async () => {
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

test(reportCaseTitle("UT076-01 verifyEmail submits the stored challenge and removes it after success", reportTitles), async () => {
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
  test(reportCaseTitle(`${id} verifyEmail rejects an OTP outside the six ASCII digit contract`, reportTitles), async () => {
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

test(reportCaseTitle("UT076-05 verifyEmail preserves the challenge when the backend rejects verification", reportTitles), async () => {
  registrationValues.set("registration_challenge_id", "challenge-1");
  globalThis.fetch = async () => json({ success: false, message: "Email is already registered." }, 409);
  await assert.rejects(
    authService.verifyEmail({ email: "an@example.test", otp: "123456" }),
    error => error.status === 409 && error.message === "Email is already registered.",
  );
  assert.equal(sessionStorage.getItem("registration_challenge_id"), "challenge-1");
});

test(reportCaseTitle("UT077-01 getSession returns a supported authenticated session", reportTitles), async () => {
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

test(reportCaseTitle("UT077-02 getSession returns null without making a request when no access token exists", reportTitles), async () => {
  values.clear();
  let called = false;
  globalThis.fetch = async () => { called = true; return json({}); };
  assert.equal(await authService.getSession(), null);
  assert.equal(called, false);
});

test(reportCaseTitle("UT077-04 getSession clears credentials for an invalid successful response", reportTitles), async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: true, data: { userId: "user-id", loginType: "USER", role: "Unknown" } });
  assert.equal(await authService.getSession(), null);
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("refreshToken"), false);
});

test(reportCaseTitle("UT077-05 getSession preserves credentials and rethrows a 403 response", reportTitles), async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: false, message: "Forbidden" }, 403);
  await assert.rejects(authService.getSession(), error => error.status === 403 && error.message === "Forbidden");
  assert.equal(values.get("accessToken"), "token");
  assert.equal(values.get("refreshToken"), "refresh");
});

test(reportCaseTitle("UT077-06 getSession preserves credentials for a non-authentication server error", reportTitles), async () => {
  values.clear();
  values.set("accessToken", "token");
  values.set("refreshToken", "refresh");
  globalThis.fetch = async () => json({ success: false, message: "Service unavailable" }, 503);
  await assert.rejects(authService.getSession(), error => error.status === 503 && error.message === "Service unavailable");
  assert.equal(values.get("accessToken"), "token");
  assert.equal(values.get("refreshToken"), "refresh");
});

test(reportCaseTitle("UT077-07 getSession clears credentials for an unsuccessful 200 response envelope", reportTitles), async () => {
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

test(reportCaseTitle("UT077-08 getSession clears credentials when the successful envelope has no user identifier", reportTitles), async () => {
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

test(reportCaseTitle("UT077-09 getSession reuses a valid cached session without another API request", reportTitles), async () => {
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

test(reportCaseTitle("UT077-10 getSession deduplicates concurrent verification for the same identity", reportTitles), async () => {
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

test(reportCaseTitle("UT077-11 getSession throttles an immediate retry after a 429 response", reportTitles), async () => {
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

test(reportCaseTitle("UT077-12 getSession preserves a replacement session when identity changes in flight", reportTitles), async () => {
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


test(reportCaseTitle("password spaces remain unchanged in registration and reset requests", reportTitles), async () => {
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


test(reportCaseTitle("reset page restarts OTP only for an expired reset session", reportTitles), async () => {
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

test(reportCaseTitle("Google login rejects the opposite account domain before storing tokens", reportTitles), async () => {
  for (const loginType of ['USER', 'STAFF']) {
    globalThis.fetch = async () => json({ success: true, data: { token: 'other-token', refreshToken: 'other-refresh', loginType: loginType === 'USER' ? 'STAFF' : 'USER', userId: 'id', expiresAt: new Date(Date.now() + 60000).toISOString() } });
    await assert.rejects(authService.googleLogin('google-test-token', undefined, loginType), /You do not have permission to access this application/);
    assert.equal(values.has('accessToken'), false);
  }
});
