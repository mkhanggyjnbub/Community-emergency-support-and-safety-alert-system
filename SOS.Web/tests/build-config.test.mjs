import { test } from "vitest";
import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { access, copyFile, mkdir, mkdtemp, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";

test("production never imports local config; source serving retains API, SignalR and Google overrides", async () => {
  const fixture = await mkdtemp(join(tmpdir(), "sos-web-config-"));
  try {
    for (const directory of ["scripts", "config", "assets", "components", "css", "js", "pages", "services"]) {
      await mkdir(join(fixture, directory));
    }
    await writeFile(join(fixture, "package.json"), JSON.stringify({ type: "module" }));
    await writeFile(join(fixture, "index.html"), "<!doctype html><title>Config fixture</title>");
    await copyFile(new URL("../scripts/build.mjs", import.meta.url), join(fixture, "scripts/build.mjs"));
    await copyFile(new URL("../config/apiConfig.js", import.meta.url), join(fixture, "config/apiConfig.js"));
    const localConfig = join(fixture, "config/runtimeConfig.local.js");
    await writeFile(localConfig, `
      globalThis.localConfigImported = true;
      window.APP_CONFIG = {
        apiBaseUrl: "https://local-api.example.test",
        googleClientId: "local-google-client"
      };
    `);

    execFileSync(process.execPath, [join(fixture, "scripts/build.mjs")], {
      env: { ...process.env, VITE_API_BASE_URL: "https://sos-api-4v5z.onrender.com" },
      encoding: "utf8",
    });
    const builtConfig = join(fixture, "dist/config/apiConfig.js");
    const builtLocalConfig = join(fixture, "dist/config/runtimeConfig.local.js");
    await assert.rejects(access(builtLocalConfig), { code: "ENOENT" });

    // A served local file would execute this marker if the import were attempted.
    // Deliberately preview production on localhost, where hostname gating would fail.
    await copyFile(localConfig, builtLocalConfig);
    const inspectConfig = `
      import { pathToFileURL } from "node:url";
      globalThis.document = {};
      globalThis.window = globalThis;
      window.location = new URL("http://localhost:3000/");
      const config = await import(pathToFileURL(process.argv[1]).href);
      console.log(JSON.stringify({
        localConfigImported: globalThis.localConfigImported ?? false,
        api: config.API_URL,
        hub: config.SIGNALR_HUB_URL,
        google: config.getGoogleClientId()
      }));
    `;
    const inspect = configPath => JSON.parse(execFileSync(process.execPath, [
      "--input-type=module", "-e", inspectConfig, configPath,
    ], { encoding: "utf8" }));

    assert.deepEqual(inspect(builtConfig), {
      localConfigImported: false,
      api: "https://sos-api-4v5z.onrender.com/api",
      hub: "https://sos-api-4v5z.onrender.com/hubs/safety-alerts",
      google: "298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com",
    });
    assert.deepEqual(inspect(join(fixture, "config/apiConfig.js")), {
      localConfigImported: true,
      api: "https://local-api.example.test/api",
      hub: "https://local-api.example.test/hubs/safety-alerts",
      google: "local-google-client",
    });
  } finally {
    assert.ok(fixture.startsWith(join(tmpdir(), "sos-web-config-")));
    await rm(fixture, { recursive: true, force: true });
  }
});
