import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "lists penalties with filters": "[UT558-01] List_ListsPenaltiesWithFilters_ListsPenaltiesWithFilters",
  "creates a normalized penalty": "[UT557-01] Create_ANormalizedPenalty_CreatesANormalizedPenalty",
  "updates and deletes the selected penalty": "[UT559-01] Update_AndDeletesTheSelectedPenalty_UpdatesAndDeletesTheSelectedPenalty"
};

import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const values = new Map([["accessToken", "admin-token"]]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { penaltyService } = await import("../js/services/penaltyService.js");

function json(body, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

test(reportCaseTitle("administrator page uses audience tabs without search or filters", reportTitles), async () => {
  const page = await readFile(
    new URL("../pages/admin/penalties.html", import.meta.url),
    "utf8",
  );
  assert.equal((page.match(/data-audience=/g) ?? []).length, 3);
  assert.match(page, /data-audience="general">General</);
  assert.match(page, /name="supportPointDeduction"/);
  assert.match(page, /name="isPermanentSuspension"/);
  assert.match(page, /name="isActive"/);
  assert.match(page, /Delete penalty\?/);
  assert.doesNotMatch(page, /data-filter-form|type="search"|>Filters</);
});

test(reportCaseTitle("lists penalties with filters", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({
      success: true,
      data: { totalItems: 1, pageNumber: 1, pageSize: 10, totalPages: 1,
        items: [{ penaltyId: "penalty-1", penaltyName: "Warning" }] },
    });
  };

  const result = await penaltyService.list({
    search: "warning",
    behaviorId: "behavior-1",
    audience: "supporter",
    isActive: false,
  });

  const url = new URL(request.url);
  assert.equal(url.pathname, "/api/penalties");
  assert.equal(url.searchParams.get("behaviorId"), "behavior-1");
  assert.equal(url.searchParams.get("audience"), "supporter");
  assert.equal(url.searchParams.get("isActive"), "false");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
  assert.equal(result.items[0].penaltyId, "penalty-1");
});

test(reportCaseTitle("creates a normalized penalty", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({ success: true, data: { penaltyId: "penalty-1" } }, 201);
  };

  await penaltyService.create({
    behaviorId: "behavior-1",
    penaltyName: " Warning penalty ",
    credibilityDeduction: "10",
    supportPointDeduction: "4",
    suspensionMinutes: "60",
    isActive: true,
  });

  assert.equal(request.url, "http://localhost:5080/api/penalties");
  assert.deepEqual(JSON.parse(request.options.body), {
    behaviorId: "behavior-1",
    penaltyName: "Warning penalty",
    credibilityDeduction: 10,
    supportPointDeduction: 4,
    suspensionMinutes: 60,
    isPermanentSuspension: false,
    isActive: true,
  });
});

test(reportCaseTitle("updates and deletes the selected penalty", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    return options.method === "DELETE"
      ? json({ success: true, data: {
        penaltyId: "penalty/1",
        action: "deactivated",
        message: "The penalty was deactivated.",
      } })
      : json({ success: true, data: { penaltyId: "penalty/1" } });
  };

  await penaltyService.update("penalty/1", {
    behaviorId: "behavior-1",
    penaltyName: "Warning",
    credibilityDeduction: 5,
    supportPointDeduction: 0,
    suspensionMinutes: 0,
    isActive: false,
  });
  const deletion = await penaltyService.delete("penalty/1");

  assert.equal(requests[0].url, "http://localhost:5080/api/penalties/penalty%2F1");
  assert.equal(requests[0].options.method, "PUT");
  assert.equal(requests[1].options.method, "DELETE");
  assert.equal(deletion.action, "deactivated");
});
