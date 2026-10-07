import test from "node:test";
import assert from "node:assert/strict";
import { access, readFile, readdir } from "node:fs/promises";
import path from "node:path";

const values = new Map([["accessToken", "test-token"]]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { ApiClient } = await import("../js/api/apiClient.js");
const { profileService } = await import("../js/services/profileService.js");

async function sourceFiles(directory) {
  const entries = await readdir(directory, { withFileTypes: true });
  const files = [];
  for (const entry of entries) {
    const fullPath = path.join(directory, entry.name);
    if (entry.isDirectory()) files.push(...await sourceFiles(fullPath));
    else if (entry.name.endsWith(".js") || entry.name.endsWith(".html")) files.push(fullPath);
  }
  return files;
}

test("pages do not call backend APIs directly", async () => {
  const roots = [
    path.resolve("SOS.Web/pages"),
    path.resolve("SOS.Web/js/pages"),
    path.resolve("SOS.Web/js/services"),
  ];
  for (const root of roots) {
    for (const file of await sourceFiles(root)) {
      const source = await readFile(file, "utf8");
      assert.doesNotMatch(source, /fetch\s*\(/, file);
      assert.doesNotMatch(source, /localhost:5080\/api/i, file);
    }
  }
});

test("HTML pages reference existing local stylesheets and module scripts", async () => {
  const htmlFiles = [
    path.resolve("SOS.Web/index.html"),
    ...(await sourceFiles(path.resolve("SOS.Web/pages")))
      .filter((file) => file.endsWith(".html")),
  ];

  for (const file of htmlFiles) {
    const source = await readFile(file, "utf8");
    const references = [
      ...source.matchAll(/<link[^>]+href=["']([^"']+\.css)["']/gi),
      ...source.matchAll(/<script[^>]+src=["']([^"']+\.js)["']/gi),
    ].map((match) => match[1]);

    for (const reference of references) {
      if (/^(?:https?:)?\/\//i.test(reference)) continue;
      const target = path.resolve(path.dirname(file), reference);
      await assert.doesNotReject(access(target), `${file} -> ${reference}`);
    }
  }
});

test("api client preserves FormData and lets the browser set its content type", async () => {
  const formData = new FormData();
  formData.append("fullName", "Test User");
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify({ success: true, data: { id: "profile-id" } }));
  };

  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await client.put("/profile", formData);

  assert.equal(request.options.body, formData);
  assert.equal(request.options.headers["Content-Type"], undefined);
  assert.equal(request.options.headers.Authorization, "Bearer test-token");
});

test("api client aborts requests after the configured timeout", async () => {
  globalThis.fetch = async (_url, options) => new Promise((_resolve, reject) => {
    options.signal.addEventListener("abort", () => reject(options.signal.reason), { once: true });
  });

  const client = new ApiClient("http://localhost:5080/api", 5);
  await assert.rejects(client.get("/slow"), (error) => error?.name === "TimeoutError");
});

test("profile service uses the shared client contract", async () => {
  globalThis.fetch = async (url, options) => {
    assert.equal(url, "http://localhost:5080/api/profile");
    assert.equal(options.method, "GET");
    return new Response(JSON.stringify({
      success: true,
      data: { id: "profile-id", fullName: "Test User" },
    }));
  };

  const profile = await profileService.getProfile();
  assert.equal(profile.fullName, "Test User");
});
