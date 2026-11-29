// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { mountRescueDetailPage } from "../js/pages/rescueDetailPage.js";

const detail = {
  rescueRequestId: "rescue-1",
  sosRequestId: "sos-1",
  requesterName: "Fixture Customer",
  latitude: 10.7769,
  longitude: 106.7009,
  triggeredAt: "2026-11-30T01:00:00Z",
  assignedAt: "2026-11-30T01:01:00Z",
  locationCapturedAt: "2026-11-30T01:02:00Z",
  sosStatus: "active",
  supportStatus: "accepted",
};

beforeEach(() => {
  window.history.replaceState({}, "", "/?rescueRequestId=rescue-1");
  document.body.replaceChildren(document.createElement("main"));
});
afterEach(() => window.dispatchEvent(new Event("pagehide")));

for (const [supportStatus, sosStatus, visible] of [
  ["accepted", "active", true],
  ["en_route", "active", true],
  ["arrived", "active", true],
  ["completed", "resolved", true],
  ["cancelled", "active", false],
  ["cancelled", "resolved", false],
]) {
  test(
    "map directions visibility for " + supportStatus + " support on " + sosStatus + " SOS",
    async () => {
      const root = document.querySelector("main");
      const rescues = {
        getDetail: vi.fn().mockResolvedValue({ ...detail, supportStatus, sosStatus }),
      };
      await mountRescueDetailPage(root, { rescues });

      expect(rescues.getDetail).toHaveBeenCalledWith("rescue-1");
      expect(root.querySelector("h1").textContent).toBe(detail.requesterName);
      const directions = root.querySelector("a[href*='directionsLat']");
      expect(Boolean(directions)).toBe(visible);
      if (visible) {
        const url = new URL(directions.href);
        expect(url.searchParams.get("directionsLat")).toBe(String(detail.latitude));
        expect(url.searchParams.get("directionsLng")).toBe(String(detail.longitude));
      }
    },
  );
}

test("realtime cancellation removes map directions from the open detail", async () => {
  const root = document.querySelector("main");
  const rescues = {
    getDetail: vi.fn()
      .mockResolvedValueOnce(detail)
      .mockResolvedValue({ ...detail, supportStatus: "cancelled" }),
  };
  await mountRescueDetailPage(root, { rescues });
  expect(root.querySelector("a[href*='directionsLat']")).not.toBeNull();

  document.dispatchEvent(new CustomEvent("sos:rescue-status-changed", {
    detail: { rescueRequestId: detail.rescueRequestId, sosRequestId: detail.sosRequestId },
  }));
  await vi.waitFor(() => {
    expect(root.querySelector(".rescue-badge").dataset.status).toBe("cancelled");
  });
  expect(root.querySelector("a[href*='directionsLat']")).toBeNull();
});
