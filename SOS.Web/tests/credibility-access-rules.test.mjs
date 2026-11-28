import { test } from "vitest";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";

const root = new URL("../", import.meta.url);

test("administrator rule page exposes policy, notification, and concurrency fields", async () => {
  const html = await readFile(new URL("pages/admin/credibility-access-rules.html", root), "utf8");
  for (const field of [
    'name="featureCode"', 'name="credibilityLevel"', 'name="accessType"',
    'name="maxUsage"', 'name="windowMinutes"', 'name="isActive"',
    'name="effectiveFrom"', 'name="notificationTitle"', 'name="notificationContent"',
  ]) assert.match(html, new RegExp(field));
  assert.match(html, /data-preview/);
  assert.match(html, /data-save-status/);
});

test("rule client uses the administrator API and sends optimistic version", async () => {
  const api = await readFile(new URL("js/api/credibilityAccessRuleApi.js", root), "utf8");
  const page = await readFile(new URL("js/pages/credibilityAccessRulesPage.js", root), "utf8");
  assert.match(api, /\/admin\/credibility-access-rules/);
  assert.match(api, /apiClient\.put/);
  assert.match(page, /version:\s*selected\.version/);
  assert.match(page, /notificationQueued/);
});

test("administrator can open rule history with loading, retry, and empty states", async () => {
  const html = await readFile(new URL("pages/admin/credibility-access-rules.html", root), "utf8");
  const page = await readFile(new URL("js/pages/credibilityAccessRulesPage.js", root), "utf8");
  const api = await readFile(new URL("js/api/credibilityAccessRuleApi.js", root), "utf8");
  assert.match(html, /data-history-dialog/);
  assert.match(html, /data-history-list/);
  assert.match(html, /data-history-retry/);
  assert.match(page, /credibilityAccessRuleService\.history\(historyRule\.ruleId\)/);
  assert.match(page, /updatedByStaffName/);
  assert.match(page, /No changes have been recorded for this rule/);
  assert.match(api, /\/history/);
});

test("rule history compares only changed audit fields and accepts legacy PascalCase JSON", async () => {
  const { buildRuleHistoryChanges, parseRuleHistorySnapshot } = await import("../js/pages/credibilityAccessRulesPage.js");
  const changes = buildRuleHistoryChanges(
    JSON.stringify({ accessType: "LIMIT", maxUsage: 2, isActive: true }),
    JSON.stringify({ accessType: "LIMIT_REVIEW", maxUsage: 3, isActive: true }),
  );
  assert.deepEqual(changes.map(item => item.key), ["accessType", "maxUsage"]);
  assert.equal(parseRuleHistorySnapshot('{"AccessType":"BLOCK"}').AccessType, "BLOCK");
  assert.equal(parseRuleHistorySnapshot("invalid"), null);
});

test("rule history ignores sub-second effective time precision that the editor cannot display", async () => {
  const { buildRuleHistoryChanges } = await import("../js/pages/credibilityAccessRulesPage.js");
  const changes = buildRuleHistoryChanges(
    { effectiveFrom: "2026-11-22T14:33:06.842191Z", maxUsage: 6 },
    { effectiveFrom: "2026-11-22T14:33:06.000Z", maxUsage: 7 },
  );
  assert.deepEqual(changes.map(item => item.key), ["maxUsage"]);
});

test("user access UI renders quota, reset time, and moderation state from API", async () => {
  const page = await readFile(new URL("js/pages/profileCredibilityPage.js", root), "utf8");
  const html = await readFile(new URL("pages/profile/credibility_management.html", root), "utf8");
  assert.match(page, /feature\.remainingUsage/);
  assert.match(page, /feature\.resetAt/);
  assert.match(page, /feature\.requiresReview/);
  assert.match(page, /LIMIT_REVIEW/);
  assert.match(page, /buildCredibilityAccessViewModel/);
  assert.match(html, /credibilityAccessTrack/);
  assert.match(html, /credibilityAccessLimitedFeatures/);
  assert.match(html, /credibilityAccessLockedFeatures/);
  assert.match(html, /Always available for safety/);
});

test("user access view model groups full, limited, and locked feature states", async () => {
  const { buildCredibilityAccessViewModel } = await import("../js/pages/profileCredibilityPage.js");
  const restricted = buildCredibilityAccessViewModel({
    score: 35,
    requiredScoreForFullAccess: 90,
    features: [
      { featureCode: "COMMENT_CREATE", accessMode: "LIMIT", isAllowed: true, maxUsage: 5 },
      { featureCode: "RESCUE_ACCEPT", accessMode: "BLOCK", isAllowed: false },
      { featureCode: "REPORT_CREATE", accessMode: "ALLOW", isAllowed: true },
    ],
  });
  assert.equal(restricted.hasFullAccess, false);
  assert.deepEqual(restricted.limited.map(item => item.featureCode), ["COMMENT_CREATE"]);
  assert.deepEqual(restricted.locked.map(item => item.featureCode), ["RESCUE_ACCEPT"]);
  assert.equal(restricted.milestoneMessage, "55 points to full feature access");

  const full = buildCredibilityAccessViewModel({
    score: 91,
    requiredScoreForFullAccess: 90,
    features: [{ featureCode: "COMMENT_CREATE", accessMode: "ALLOW", isAllowed: true }],
  });
  assert.equal(full.hasFullAccess, true);
  assert.equal(full.milestoneMessage, "1-point buffer before feature restrictions may apply");
});

test("map and rescue pages use granular backend feature codes", async () => {
  const map = await readFile(new URL("js/pages/mapPage.js", root), "utf8");
  const rescue = await readFile(new URL("js/pages/rescueManagementPage.js", root), "utf8");
  for (const code of [
    "CHECKPOINT_CREATE", "CHECKPOINT_UPDATE", "CHECKPOINT_DELETE",
    "DANGEROUS_ROUTE_CREATE", "DANGEROUS_ROUTE_UPDATE", "DANGEROUS_ROUTE_DELETE",
  ]) assert.match(map, new RegExp(code));
  assert.doesNotMatch(map, /CHECKPOINT_WRITE|DANGEROUS_ROUTE_WRITE/);
  assert.match(rescue, /SUPPORTER_READY/);
  assert.match(rescue, /RESCUE_ACCEPT/);
  assert.match(rescue, /accessLoaded/);
  assert.match(rescue, /Unable to verify credibility access/);
  assert.doesNotMatch(rescue, /SUPPORTER_AVAILABILITY|SUPPORTER_ACCEPT_RESCUE/);
  assert.match(map, /Unable to verify whether you can/);
  assert.match(map, /Moderator review is required/);
  assert.match(map, /remainingUsage/);
  assert.match(map, /loadCredibilityAccess\(state\)/);
});

test("comment update is not advertised as a credibility feature", async () => {
  const profile = await readFile(new URL("js/pages/profileCredibilityPage.js", root), "utf8");
  const html = await readFile(new URL("pages/profile/credibility_management.html", root), "utf8");
  assert.doesNotMatch(profile, /COMMENT_UPDATE/);
  assert.doesNotMatch(html, /Update comments/);
});
