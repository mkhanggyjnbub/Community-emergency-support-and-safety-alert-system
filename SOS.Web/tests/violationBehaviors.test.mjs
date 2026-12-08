import { reportCaseTitle, reportEach } from "./unitCaseTitles.mjs";
const reportTitles = {
  "lists violation behaviors with filters and administrator token": "[UT587-01] List_ListsViolationBehaviorsWithFiltersAndAdministratorToken_ListsViolationBehaviorsWithFiltersAndAdministratorToken",
  "creates a normalized violation behavior": "[UT586-01] Create_ANormalizedViolationBehavior_CreatesANormalizedViolationBehavior",
  "updates and deletes the selected behavior": "[UT589-01] Update_AndDeletesTheSelectedBehavior_UpdatesAndDeletesTheSelectedBehavior",
  "rejects an invalid list contract and preserves API errors": "[UT587-02] List_AnInvalidListContractAndPreservesAPIErrors_RejectsAnInvalidListContractAndPreservesAPIErrors"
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

const { violationBehaviorService } = await import(
  "../js/services/violationBehaviorService.js"
);
const { composeBehaviorCode, splitBehaviorCode } = await import(
  "../js/pages/violationBehaviorPage.js"
);

function json(body, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

test(reportCaseTitle("administrator page uses audience tabs without search or filters", reportTitles), async () => {
  const page = await readFile(
    new URL("../pages/admin/violation-behaviors.html", import.meta.url),
    "utf8",
  );
  assert.equal((page.match(/data-audience=/g) ?? []).length, 3);
  assert.match(page, /data-audience="general">General</);
  assert.match(page, /name="targetActorType"/);
  assert.match(page, /data-behavior-code-preview/);
  assert.doesNotMatch(page, /data-filter-form|type="search"|>Filters</);
});

test(reportCaseTitle("builds and splits audience-prefixed behavior codes", reportTitles), () => {
  assert.equal(composeBehaviorCode("customer", "fake_sos"), "CUSTOMER_FAKE_SOS");
  assert.equal(composeBehaviorCode("supporter", "SUPPORTER_ABANDON_MISSION"),
    "SUPPORTER_ABANDON_MISSION");
  assert.deepEqual(splitBehaviorCode("GENERAL_SPAM_OR_SCAM_CONTENT"), {
    audience: "general",
    code: "SPAM_OR_SCAM_CONTENT",
  });
});

test(reportCaseTitle("lists violation behaviors with filters and administrator token", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({
      success: true,
      data: {
        totalItems: 1,
        pageNumber: 2,
        pageSize: 10,
        totalPages: 3,
        items: [{ behaviorId: "behavior-1", behaviorCode: "FALSE_SOS" }],
      },
    });
  };

  const result = await violationBehaviorService.list({
    search: "false",
    severity: "high",
    audience: "customer",
    isActive: false,
    pageNumber: 2,
    pageSize: 10,
  });

  const url = new URL(request.url);
  assert.equal(url.pathname, "/api/violation-behaviors");
  assert.equal(url.searchParams.get("search"), "false");
  assert.equal(url.searchParams.get("severity"), "high");
  assert.equal(url.searchParams.get("audience"), "customer");
  assert.equal(url.searchParams.get("isActive"), "false");
  assert.equal(url.searchParams.get("pageNumber"), "2");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer admin-token");
  assert.equal(result.items[0].behaviorCode, "FALSE_SOS");
});

test(reportCaseTitle("creates a normalized violation behavior", reportTitles), async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return json({
      success: true,
      data: { behaviorId: "behavior-1", ...JSON.parse(options.body) },
    }, 201);
  };

  const created = await violationBehaviorService.create({
    behaviorCode: " false_sos_report ",
    behaviorName: " False SOS report ",
    description: " False emergency request. ",
    severity: " HIGH ",
    targetActorType: " customer ",
    isActive: true,
  });

  assert.equal(request.url, "http://localhost:5080/api/violation-behaviors");
  assert.equal(request.options.method, "POST");
  assert.deepEqual(JSON.parse(request.options.body), {
    behaviorCode: "FALSE_SOS_REPORT",
    behaviorName: "False SOS report",
    description: "False emergency request.",
    severity: "high",
    targetActorType: "CUSTOMER",
    isActive: true,
  });
  assert.equal(created.behaviorId, "behavior-1");
});

test(reportCaseTitle("updates and deletes the selected behavior", reportTitles), async () => {
  const requests = [];
  globalThis.fetch = async (url, options) => {
    requests.push({ url, options });
    return options.method === "DELETE"
      ? json({
        success: true,
        data: { behaviorId: "behavior/1", action: "deactivated", message: "Behavior deactivated." },
      })
      : json({ success: true, data: { behaviorId: "behavior/1" } });
  };

  await violationBehaviorService.update("behavior/1", {
    behaviorCode: "SPAM",
    behaviorName: "Spam",
    description: "Repeated spam.",
    severity: "low",
    targetActorType: "general",
    isActive: false,
  });
  const deleted = await violationBehaviorService.delete("behavior/1");

  assert.equal(
    requests[0].url,
    "http://localhost:5080/api/violation-behaviors/behavior%2F1",
  );
  assert.equal(requests[0].options.method, "PUT");
  assert.equal(requests[1].options.method, "DELETE");
  assert.equal(deleted.action, "deactivated");
});

test(reportCaseTitle("rejects an invalid list contract and preserves API errors", reportTitles), async () => {
  globalThis.fetch = async () => json({ success: true, data: { items: null } });
  await assert.rejects(violationBehaviorService.list(), /Unexpected violation behavior list/);

  globalThis.fetch = async () => json({ message: "Behavior is already in use." }, 409);
  await assert.rejects(
    violationBehaviorService.delete("behavior-1"),
    /Behavior is already in use/,
  );
});
