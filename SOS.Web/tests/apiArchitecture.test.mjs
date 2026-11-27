import { beforeEach, test } from "vitest";
import assert from "node:assert/strict";
import { access, readFile, readdir } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const values = new Map([["accessToken", "test-token"]]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { ApiClient, clearAuthSession } = await import("../js/api/apiClient.js");
const { profileService } = await import("../js/services/profileService.js");
const webRoot = fileURLToPath(new URL("../", import.meta.url));

beforeEach(() => {
  values.clear();
  values.set("accessToken", "test-token");
  values.set("authSessionId", "session-1");
});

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
    path.join(webRoot, "pages"),
    path.join(webRoot, "js/pages"),
    path.join(webRoot, "js/services"),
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
    path.join(webRoot, "index.html"),
    ...(await sourceFiles(path.join(webRoot, "pages")))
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

test("UT072-01 apiClient.request preserves FormData and lets the browser set its content type", async () => {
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

test("UT072-02 apiClient.request aborts requests after the configured timeout", async () => {
  globalThis.fetch = async (_url, options) => new Promise((_resolve, reject) => {
    options.signal.addEventListener("abort", () => reject(options.signal.reason), { once: true });
  });

  const client = new ApiClient("http://localhost:5080/api", 5);
  await assert.rejects(client.get("/slow"), {
    status: 408,
    code: "REQUEST_TIMEOUT",
  });
});

test("UT072-03 apiClient.request returns null for a 204 response", async () => {
  globalThis.fetch = async () => new Response(null, { status: 204 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  assert.equal(await client.delete("/resource/1"), null);
});

test("UT072-04 apiClient.request rejects a successful response whose body is not JSON", async () => {
  globalThis.fetch = async () => new Response("accepted", { status: 200 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(client.get("/plain-text"), SyntaxError);
});

test("UT072-05 apiClient.request uses the server message and Retry-After metadata for an error", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Wait before retrying." }), {
    status: 429,
    headers: { "Content-Type": "application/json", "Retry-After": "7" },
  });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(
    client.get("/limited"),
    error => error.status === 429 && error.retryAfter === 7 && error.message === "Wait before retrying.",
  );
});

test("UT072-07 apiClient.request returns a Blob for getBlob", async () => {
  globalThis.fetch = async () => new Response(new Blob(["binary payload"], { type: "text/plain" }));
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  const result = await client.getBlob("/download");
  assert.equal(result.type, "text/plain");
  assert.equal(await result.text(), "binary payload");
});

test("UT072-08 apiClient.request follows an external AbortSignal", async () => {
  const controller = new AbortController();
  globalThis.fetch = async (_url, options) => new Promise((_resolve, reject) => {
    options.signal.addEventListener("abort", () => reject(options.signal.reason), { once: true });
  });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  const pending = client.get("/cancelled", { signal: controller.signal });
  controller.abort(new DOMException("Cancelled", "AbortError"));
  await assert.rejects(pending, error => error?.name === "AbortError");
});

test("UT072-09 apiClient.request can preserve a session for an expected 401", async () => {
  values.clear();
  values.set("accessToken", "test-token");
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "PIN is invalid." }), { status: 401 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(
    client.get("/evidence", { preserveSessionOnUnauthorized: true }),
    error => error.status === 401,
  );
  assert.equal(values.get("accessToken"), "test-token");
});

test("UT072-10 apiClient.request parses a successful JSON response", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ success: true, data: { id: "resource-1" } }));
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  assert.deepEqual(await client.get("/resource/1"), { success: true, data: { id: "resource-1" } });
});

test("UT072-11 apiClient.request returns null for an empty successful response body", async () => {
  globalThis.fetch = async () => new Response("", { status: 200 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  assert.equal(await client.get("/empty"), null);
});

test("UT072-12 apiClient.request rejects a response completed after the session changes", async () => {
  let finish;
  globalThis.fetch = async () => new Promise(resolve => {
    finish = () => resolve(new Response(JSON.stringify({ success: true })));
  });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  const pending = client.get("/protected");
  clearAuthSession();
  finish();
  await assert.rejects(
    pending,
    error => error.status === 401 && error.message === "Session changed. Please try again.",
  );
});

test("UT072-13 apiClient.request clears a protected session after a 401 without a refresh token", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Unauthorized" }), { status: 401 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(client.get("/protected"), error => error.status === 401);
  assert.equal(values.has("accessToken"), false);
  assert.equal(values.has("authSessionId"), false);
});

test("UT072-14 apiClient.request uses the first validation error when message is absent", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ errors: ["Email is invalid."] }), { status: 400 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(
    client.get("/validation"),
    error => error.status === 400 && error.message === "Email is invalid.",
  );
});

test("UT072-15 apiClient.request does not clear credentials for a public authentication 401", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Invalid credentials." }), { status: 401 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(client.post("/auth/login", {}), error => error.status === 401);
  assert.equal(values.get("accessToken"), "test-token");
  assert.equal(values.get("authSessionId"), "session-1");
});

test("UT072-16 apiClient.request uses the HTTP status fallback for a non-JSON error", async () => {
  globalThis.fetch = async () => new Response("Bad gateway", { status: 502 });
  const client = new ApiClient("http://localhost:5080/api", 1_000);
  await assert.rejects(
    client.get("/upstream"),
    error => error.status === 502 && error.message === "API request failed with status 502.",
  );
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
