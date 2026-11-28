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
import { appendMapAiAnalysis } from "../js/components/mapAiAnalysis.js?v=20261113.1";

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
      summary: "The image is consistent with the description.",
      rationale: "The reported location requires verification.",
      flags: ["Location cannot be verified"],
      observedEvidence: ["Water visibly covers the road surface."],
      descriptionMatchBasis: "The visible water matches the flooding description.",
      riskLevelBasis: "The affected roadway may obstruct traffic.",
      recommendationBasis: "Human review is required because location is unverified.",
      limitations: ["Capture time and location cannot be verified."],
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
    expect(container.textContent).toContain("Visible evidence");
    expect(container.textContent).toContain("Water visibly covers the road surface.");
    expect(container.textContent).toContain("Risk level basis");
    expect(container.textContent).toContain("Recommendation basis");
    expect(container.textContent).toContain("Capture time and location cannot be verified.");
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

  test("allows a moderator to retry a temporarily unavailable analysis", async () => {
    vi.spyOn(mapService, "loadMapAiAnalysis")
      .mockResolvedValueOnce({
        status: "unavailable",
        summary: "Gemini is temporarily unavailable.",
      })
      .mockResolvedValueOnce({
        status: "completed",
        recommendation: "review",
        summary: "Analysis completed after retry.",
        flags: [],
      });
    const container = document.createElement("div");
    document.body.append(container);

    appendMapAiAnalysis(container, "checkpoint", "checkpoint-3");

    await vi.waitFor(() => expect(container.textContent).toContain("Try AI review again"));
    container.querySelector(".map-ai-analysis__retry").click();
    await vi.waitFor(() => expect(container.textContent).toContain("Analysis completed after retry."));
    expect(mapService.loadMapAiAnalysis).toHaveBeenCalledTimes(2);
    expect(container.querySelectorAll(".map-ai-analysis")).toHaveLength(1);
  });
});
