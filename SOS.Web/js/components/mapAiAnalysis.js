import { mapService } from "../services/mapService.js?v=20261111.3";

export function appendMapAiAnalysis(container, targetType, targetId, options = {}) {
  const { hideNotApplicable = false } = options;
  const section = document.createElement("details");
  section.className = "map-ai-analysis is-loading";
  const heading = document.createElement("summary");
  heading.className = "map-ai-analysis__heading";
  const title = document.createElement("strong");
  title.textContent = "AI review";
  const stateBadge = document.createElement("span");
  stateBadge.textContent = "Analyzing";
  heading.append(title, stateBadge);
  const body = document.createElement("div");
  body.className = "map-ai-analysis__body";
  body.setAttribute("aria-live", "polite");
  const message = document.createElement("p");
  message.textContent = "Checking the submitted image, description and map geometry...";
  body.append(message);
  section.append(heading, body);
  container.append(section);

  mapService.loadMapAiAnalysis(targetType, targetId).then((analysis) => {
    if (!section.isConnected) return;
    section.classList.remove("is-loading");
    const status = String(analysis?.status || "unavailable");
    if (status === "not_applicable") {
      if (hideNotApplicable) {
        section.remove();
        return;
      }
      stateBadge.textContent = "Not applied";
      message.textContent = analysis?.summary || "AI only evaluates pending community submissions.";
      return;
    }
    if (status !== "completed") {
      stateBadge.textContent = status === "disabled" ? "Not configured" : "Unavailable";
      message.textContent = analysis?.summary || "Review this item manually.";
      return;
    }

    const recommendation = String(analysis.recommendation || "review").toLowerCase();
    section.dataset.recommendation = recommendation;
    stateBadge.textContent = recommendation === "approve"
      ? "Suggest approve"
      : recommendation === "reject" ? "Suggest reject" : "Needs review";
    message.textContent = analysis.summary || "AI analysis completed.";

    const details = document.createElement("dl");
    details.className = "map-ai-analysis__details";
    const confidence = Number(analysis.confidence);
    const yesNo = (value) => value === true ? "Yes" : value === false ? "No" : null;
    [
      ["Suggested risk", analysis.suggestedRiskLevel],
      ["Visible hazard", yesNo(analysis.visibleHazard)],
      ["Matches description", yesNo(analysis.imageMatchesDescription)],
      ["Evidence quality", analysis.evidenceQuality],
      ["Confidence", Number.isFinite(confidence) ? `${Math.round(confidence * 100)}%` : null],
      ["Reason", analysis.rationale],
    ].forEach(([label, value]) => {
      if (!value) return;
      const term = document.createElement("dt");
      term.textContent = label;
      const description = document.createElement("dd");
      description.textContent = value;
      details.append(term, description);
    });
    body.append(details);

    const flags = Array.isArray(analysis.flags) ? analysis.flags : [];
    if (flags.length) {
      const list = document.createElement("ul");
      flags.forEach((flag) => {
        const item = document.createElement("li");
        item.textContent = flag;
        list.append(item);
      });
      body.append(list);
    }

    const notice = document.createElement("small");
    notice.textContent = "AI is advisory only. The moderator remains responsible for the final decision.";
    body.append(notice);
  }).catch(() => {
    if (!section.isConnected) return;
    section.classList.remove("is-loading");
    stateBadge.textContent = "Unavailable";
    message.textContent = "AI analysis could not be loaded. Review this item manually.";
  });

  return section;
}
