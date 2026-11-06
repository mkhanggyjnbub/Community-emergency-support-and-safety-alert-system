import assert from "node:assert/strict";
import test from "node:test";

const values = new Map();
globalThis.window = { location: new URL("http://localhost:8080/"), localStorage: {
  getItem: key => values.get(key) ?? null,
  setItem: (key, value) => values.set(key, value),
  removeItem: key => values.delete(key),
} };

const { ApiClient } = await import("../js/api/apiClient.js");

test("comment 429 exposes stable code and server retry delay", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({
    code: "COMMENT_RATE_LIMIT_EXCEEDED",
    message: "Wait before commenting again.",
    retryAfterSeconds: 37,
  }), {
    status: 429,
    headers: { "Content-Type": "application/json", "Retry-After": "37" },
  });

  await assert.rejects(
    new ApiClient("http://api.test").post("/comments", {}),
    error => error.status === 429
      && error.code === "COMMENT_RATE_LIMIT_EXCEEDED"
      && error.retryAfter === 37
      && error.message === "Wait before commenting again.",
  );
});

test("comment duplicate exposes its conflict code", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({
    code: "DUPLICATE_COMMENT",
    message: "Duplicate comment.",
  }), { status: 409, headers: { "Content-Type": "application/json" } });

  await assert.rejects(
    new ApiClient("http://api.test").post("/comments", {}),
    error => error.status === 409 && error.code === "DUPLICATE_COMMENT",
  );
});
