// @vitest-environment jsdom
import { afterEach, describe, expect, test, vi } from "vitest";

vi.mock("../js/api/apiClient.js", () => ({
  apiClient: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn(),
    getBlob: vi.fn(),
  },
}));

import { mapService } from "../js/services/mapService.js?v=20261111.3";
import { appendMapAiAnalysis } from "../js/components/mapAiAnalysis.js?v=20261112.2";

describe("map AI analysis panel", () => {
  afterEach(() => {
    vi.restoreAllMocks();
    document.body.replaceChildren();
  });

  test("renders multimodal moderation details", async () => {
    vi.spyOn(mapService, "loadMapAiAnalysis").mockResolvedValue({
      status: "completed",
      recommendation: "review",
      suggestedRiskLevel: "high",
      visibleHazard: true,
      imageMatchesDescription: true,
      evidenceQuality: "medium",
      confidence: 0.82,
      summary: "Ảnh phù hợp với mô tả.",
      rationale: "Cần xác minh vị trí.",
      flags: ["Không xác minh được vị trí"],
    });
    const container = document.createElement("div");
    document.body.append(container);

    appendMapAiAnalysis(container, "checkpoint", "checkpoint-1");

    await vi.waitFor(() => expect(container.textContent).toContain("Needs review"));
    expect(container.querySelector(".map-ai-analysis").open).toBe(false);
    expect(container.textContent).toContain("Visible hazardYes");
    expect(container.textContent).toContain("Matches descriptionYes");
    expect(container.textContent).toContain("Evidence qualitymedium");
    expect(container.textContent).toContain("82%");
  });

  test("explains why staff-created map items are not evaluated", async () => {
    vi.spyOn(mapService, "loadMapAiAnalysis").mockResolvedValue({
      status: "not_applicable",
      summary: "AI analysis only applies to reports submitted by community users.",
    });
    const container = document.createElement("div");
    document.body.append(container);

    appendMapAiAnalysis(container, "checkpoint", "checkpoint-2");

    await vi.waitFor(() => expect(container.textContent).toContain("Not applied"));
    expect(container.textContent).toContain("community users");
  });
});
