// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { beforeEach, expect, test, vi } from "vitest";

import { mountCheckpointModeration } from "../js/pages/checkpointModerationPage.js";
import { mountDangerousRouteModeration } from "../js/pages/dangerousRouteModerationPage.js";
import { mapService } from "../js/services/mapService.js";

vi.mock("../js/services/mapService.js", () => ({
  mapService: {
    loadManagedCheckpoints: vi.fn(),
    loadPendingCheckpointChangeRequests: vi.fn(),
    saveCheckpoint: vi.fn(),
    reviewCheckpointChangeRequest: vi.fn(),
    loadPendingDangerousRouteModerationRequests: vi.fn(),
    loadManagedDangerousRoutes: vi.fn(),
    loadPendingDangerousRouteChangeRequests: vi.fn(),
    saveDangerousRoute: vi.fn(),
    reviewDangerousRouteChangeRequest: vi.fn(),
  },
}));

beforeEach(() => vi.resetAllMocks());

function loadPage(name) {
  const markup = readFileSync(`pages/map/${name}.html`, "utf8");
  document.body.innerHTML = new DOMParser().parseFromString(markup, "text/html").body.innerHTML;
  return document.querySelector("main");
}

function clickAction(card, title) {
  const action = Array.from(card.querySelectorAll("button")).find(button => button.textContent.trim() === title);
  expect(action).toBeDefined();
  action.click();
}

const checkpoint = {
  checkpointId: "point-1",
  checkpointName: "River checkpoint",
  description: "Bridge under maintenance",
  latitude: 10.77,
  longitude: 106.69,
  riskLevel: "high",
  status: "pending",
};

test("BR143 checkpoint moderation approves a pending public record and refetches it", async () => {
  const root = loadPage("checkpoint-moderation");
  mapService.loadManagedCheckpoints
    .mockResolvedValueOnce([checkpoint])
    .mockResolvedValue([{ ...checkpoint, status: "approved" }]);
  mapService.loadPendingCheckpointChangeRequests.mockResolvedValue([]);
  mapService.saveCheckpoint.mockResolvedValue({});

  await mountCheckpointModeration(root);
  clickAction(root.querySelector(".checkpoint-request-card"), "Approve checkpoint");
  await vi.waitFor(() => expect(root.querySelector("[data-checkpoint-review-count]").textContent)
    .toBe("0 pending requests"));
  const [id, form] = mapService.saveCheckpoint.mock.calls[0];
  expect(id).toBe(checkpoint.checkpointId);
  expect(form.get("status")).toBe("approved");
  expect(form.get("checkpointName")).toBe(checkpoint.checkpointName);
  expect(mapService.loadManagedCheckpoints).toHaveBeenCalledTimes(2);
});

test("checkpoint moderation keeps a failed review actionable", async () => {
  const root = loadPage("checkpoint-moderation");
  mapService.loadManagedCheckpoints.mockResolvedValue([checkpoint]);
  mapService.loadPendingCheckpointChangeRequests.mockResolvedValue([]);
  mapService.saveCheckpoint.mockRejectedValue(new Error("Checkpoint changed in another session"));
  await mountCheckpointModeration(root);

  const card = root.querySelector(".checkpoint-request-card");
  clickAction(card, "Reject");
  await vi.waitFor(() => expect(root.querySelector("[data-checkpoint-review-status]").textContent)
    .toBe("Checkpoint changed in another session"));
  expect(Array.from(card.querySelectorAll("button")).every(button => !button.disabled)).toBe(true);
});

test("dangerous route change review retains its request identity and reloads the queue", async () => {
  const root = loadPage("dangerous-route-moderation");
  mapService.loadPendingDangerousRouteModerationRequests
    .mockRejectedValueOnce(Object.assign(new Error("Combined endpoint missing"), { status: 404 }))
    .mockResolvedValue([]);
  mapService.loadManagedDangerousRoutes.mockResolvedValue([]);
  mapService.loadPendingDangerousRouteChangeRequests.mockResolvedValue([{
    requestId: "change-1",
    requestType: "delete",
    requestedBy: "Fixture owner",
    route: { routeId: "route-7", routeName: "River route", riskLevel: "medium" },
  }]);
  mapService.reviewDangerousRouteChangeRequest.mockResolvedValue({});

  await mountDangerousRouteModeration(root);
  expect(root.querySelector(".checkpoint-request-card").textContent).toContain("Delete dangerous route");
  clickAction(root.querySelector(".checkpoint-request-card"), "Reject");
  await vi.waitFor(() => expect(root.querySelector("[data-dangerous-route-review-count]").textContent)
    .toBe("0 pending requests"));
  expect(mapService.reviewDangerousRouteChangeRequest).toHaveBeenCalledWith("change-1", false);
});
