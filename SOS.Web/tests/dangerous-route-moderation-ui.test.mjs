// @vitest-environment jsdom

import { beforeEach, describe, expect, test, vi } from "vitest";

const mapService = vi.hoisted(() => ({
  loadPendingDangerousRouteModerationRequests: vi.fn(),
}));

vi.mock("../js/services/mapService.js", () => ({ mapService }));
vi.mock("../js/components/mapAiAnalysis.js?v=20261113.2", () => ({
  appendMapAiAnalysis: vi.fn(),
}));

import { mountDangerousRouteModeration } from "../js/pages/dangerousRouteModerationPage.js";

function createRoot() {
  document.body.innerHTML = `
    <section data-feature="dangerous-route-moderation">
      <span data-dangerous-route-review-count></span>
      <p data-dangerous-route-review-status></p>
      <div data-dangerous-route-review-list></div>
      <nav data-dangerous-route-review-pagination hidden>
        <button data-dangerous-route-page-previous></button>
        <span data-dangerous-route-page-label></span>
        <button data-dangerous-route-page-next></button>
      </nav>
    </section>`;
  return document.querySelector('[data-feature="dangerous-route-moderation"]');
}

describe("dangerous route moderation actions", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mapService.loadPendingDangerousRouteModerationRequests.mockResolvedValue([{
      requestId: "route-1",
      requestType: "create",
      status: "pending",
      requestedBy: "Community member",
      createdAt: "2026-11-26T02:29:00Z",
      route: {
        routeId: "route-1",
        routeName: "Flooded road",
        description: "Water covers the road",
        riskLevel: "medium",
      },
    }]);
  });

  test("uses the checkpoint action order and button styles", async () => {
    const root = createRoot();

    await mountDangerousRouteModeration(root);

    const buttons = [...root.querySelectorAll(".checkpoint-request-card__actions button")];
    expect(buttons.map((button) => button.textContent)).toEqual(["Reject", "Approve route"]);
    expect(buttons[0].className).toBe("map-button map-button--secondary");
    expect(buttons[1].className).toBe("map-button");
  });
});
