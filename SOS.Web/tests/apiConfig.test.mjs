import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "API and SignalR use the build environment backend origin": "[UT521-02] BackendURLAndGoogleClientConfiguration_APIAndSignalRUseTheBuildEnvironmentBackendOrigin_APIAndSignalRUseTheBuildEnvironmentBackendOrigin",
  "local runtime configuration can override the build environment": "[UT521-06] BackendURLAndGoogleClientConfiguration_LocalRuntimeConfigurationCanOverrideTheBuildEnvironment_LocalRuntimeConfigurationCanOverrideTheBuildEnvironment",
  "API and SignalR use the configured localhost default": "[UT521-03] BackendURLAndGoogleClientConfiguration_APIAndSignalRUseTheConfiguredLocalhostDefault_APIAndSignalRUseTheConfiguredLocalhostDefault",
  "Google Web client defaults survive blank local settings and allow overrides": "[UT521-04] BackendURLAndGoogleClientConfiguration_Overrides_AllowOverrides",
  "Web, Flutter launch/release profiles and Backend share the Google Web audience": "[UT521-05] BackendURLAndGoogleClientConfiguration_WebFlutterLaunchReleaseProfilesAndBackendShareTheGoogleWebAudience_WebFlutterLaunchReleaseProfilesAndBackendShareTheGoogleWebAudience",
  "API and SignalR share the runtime override": "[UT521-01] BackendURLAndGoogleClientConfiguration_APIAndSignalRShareTheRuntimeOverride_APIAndSignalRShareTheRuntimeOverride"
};

import { afterEach, test, vi } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

afterEach(() => {
  delete globalThis.APP_CONFIG;
  vi.unstubAllEnvs();
  vi.resetModules();
});

test(reportCaseTitle("API and SignalR use the build environment backend origin", reportTitles), async () => {
  vi.stubEnv("VITE_API_BASE_URL", "https://sos-api-4v5z.onrender.com/");
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?build-environment");
  assert.equal(API_URL, "https://sos-api-4v5z.onrender.com/api");
  assert.equal(SIGNALR_HUB_URL, "https://sos-api-4v5z.onrender.com/hubs/safety-alerts");
});

test(reportCaseTitle("local runtime configuration can override the build environment", reportTitles), async () => {
  vi.stubEnv("VITE_API_BASE_URL", "https://sos-api-4v5z.onrender.com");
  globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test/" };
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?runtime-over-build");
  assert.equal(API_URL, "https://api.example.test/api");
  assert.equal(SIGNALR_HUB_URL, "https://api.example.test/hubs/safety-alerts");
});

test(reportCaseTitle("API and SignalR use the configured localhost default", reportTitles), async () => {
  delete globalThis.APP_CONFIG;
  vi.resetModules();
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?default-config");
  assert.equal(API_URL, "http://localhost:5080/api");
  assert.equal(SIGNALR_HUB_URL, "http://localhost:5080/hubs/safety-alerts");
  const { getGoogleClientId } = await import("../config/apiConfig.js?default-config");
  assert.equal(getGoogleClientId(), "298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com");
});

test(reportCaseTitle("Google Web client defaults survive blank local settings and allow overrides", reportTitles), async () => {
  const { getGoogleClientId } = await import("../config/apiConfig.js?google-overrides");
  for (const googleClientId of [undefined, "", "   "]) {
    globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test", googleClientId };
    assert.equal(getGoogleClientId(), "298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com");
  }
  globalThis.APP_CONFIG = { googleClientId: "  another-web-client  " };
  assert.equal(getGoogleClientId(), "another-web-client");
});

test(reportCaseTitle("Web, Flutter launch/release profiles and Backend share the Google Web audience", reportTitles), async () => {
  const { getGoogleClientId } = await import("../config/apiConfig.js?shared-google-audience");
  const readJson = async path => JSON.parse(await readFile(new URL(path, import.meta.url), "utf8"));
  const [render, wan, backend, mobile] = await Promise.all([
    readJson("../../SOS.Mobile/config/render.json"),
    readJson("../../SOS.Mobile/tools/wan_build_profile.json"),
    readJson("../../Backend/SOS.API/appsettings.json"),
    readFile(new URL("../../SOS.Mobile/lib/config/google_auth_config.dart", import.meta.url), "utf8"),
  ]);
  const clientId = getGoogleClientId();
  assert.equal(render.GOOGLE_SERVER_CLIENT_ID, clientId);
  assert.equal(wan.googleServerClientId, clientId);
  assert.equal(backend.GoogleAuth.ClientIds[0], clientId);
  const defaultServerClientId = mobile.match(/'GOOGLE_SERVER_CLIENT_ID',\s*defaultValue:\s*'([^']+)'/);
  assert.equal(defaultServerClientId?.[1], clientId);
});

test(reportCaseTitle("API and SignalR share the runtime override", reportTitles), async () => {
  globalThis.APP_CONFIG = { apiBaseUrl: "https://api.example.test/" };
  vi.resetModules();
  const { API_URL, SIGNALR_HUB_URL } = await import("../config/apiConfig.js?runtime-override");
  assert.equal(API_URL, "https://api.example.test/api");
  assert.equal(SIGNALR_HUB_URL, "https://api.example.test/hubs/safety-alerts");
});
