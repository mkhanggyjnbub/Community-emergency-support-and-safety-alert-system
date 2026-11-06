import { rescueService } from "../services/rescueService.js";
import { supportAvailabilityService } from "../services/supportAvailabilityService.js";

const HISTORY_PAGE_SIZE = 20;
const describe = (enabled) => enabled
  ? { title: "Ready to help", description: "You can receive nearby SOS requests while your location remains current." }
  : { title: "Not receiving requests", description: "Turn Rescue Mode on when you are available to support the community." };

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "Time unavailable" : new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium", timeStyle: "short",
  }).format(date);
}

function readable(value) {
  return String(value || "Unknown").replace(/([a-z])([A-Z])/g, "$1 $2").replaceAll("_", " ");
}

function coordinate(value) {
  const number = Number(value);
  return Number.isFinite(number) ? number.toFixed(5) : "Unavailable";
}

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function badge(value) {
  const node = element("span", "rescue-badge", readable(value));
  node.dataset.status = String(value || "unknown").toLowerCase();
  return node;
}

function metadata(entries) {
  const list = element("dl", "rescue-meta");
  entries.forEach(([label, value]) => {
    const item = element("div", "rescue-meta__item");
    item.append(element("dt", "", label), element("dd", "", value));
    list.append(item);
  });
  return list;
}

function statePanel(title, description, retry) {
  const panel = element("div", "rescue-state");
  panel.append(element("strong", "", title), element("p", "", description));
  if (retry) {
    const button = element("button", "rescue-state__retry", "Try again");
    button.type = "button";
    button.addEventListener("click", retry, { once: true });
    panel.append(button);
  }
  return panel;
}

function requestRow(item, onAccept, actionState) {
  const detail = item.detail;
  const article = element("article", "rescue-item");
  const heading = element("div", "rescue-item__heading");
  const copy = element("div");
  copy.append(
    element("p", "rescue-item__eyebrow", `SOS received ${formatDate(item.triggeredAt)}`),
    element("h3", "", detail?.requesterName || "Nearby SOS request"),
  );
  heading.append(copy, badge(item.dangerLevel));
  article.append(heading);
  if (detail?.message) article.append(element("p", "rescue-item__message", detail.message));
  article.append(metadata(detail ? [
    ["Exact location", `${coordinate(detail.latitude)}, ${coordinate(detail.longitude)}`],
    ["Location updated", formatDate(detail.locationCapturedAt)],
    ["SOS status", readable(detail.sosStatus)],
    ["Support status", readable(detail.supportStatus)],
  ] : [
    ["Approximate distance", item.distanceBand || "Nearby"],
    ["SOS status", readable(item.sosStatus)],
    ["Privacy", "Identity and exact location unlock after you accept"],
  ]));
  const actions = element("div", "rescue-item__actions");
  const accepted = Boolean(item.rescueRequestId);
  const button = element(
    "button",
    "rescue-accept",
    actionState?.busy ? "Accepting..." : accepted ? "Support accepted" : "Accept support",
  );
  button.type = "button";
  button.disabled = accepted || actionState?.busy === true;
  button.setAttribute("aria-label", `${accepted ? "Support accepted for" : "Accept support for"} ${detail?.requesterName || "this SOS request"}`);
  if (!accepted) button.addEventListener("click", () => onAccept(item));
  actions.append(button);
  if (actionState?.message) {
    const feedback = element("p", "rescue-item__action-feedback", actionState.message);
    feedback.dataset.tone = actionState.tone || "";
    feedback.setAttribute("role", actionState.tone === "error" ? "alert" : "status");
    actions.append(feedback);
  }
  article.append(actions);
  return article;
}

function historyRow(item) {
  const article = element("article", "rescue-item rescue-item--history");
  const heading = element("div", "rescue-item__heading");
  const copy = element("div");
  copy.append(element("p", "rescue-item__eyebrow", `Accepted ${formatDate(item.assignedAt)}`), element("h3", "", item.requesterName || "Community member"));
  heading.append(copy, badge(item.rescueStatus));
  article.append(heading);
  if (item.message) article.append(element("p", "rescue-item__message", item.message));
  article.append(metadata([
    ["Danger level", readable(item.dangerLevel)],
    ["SOS status", readable(item.sosStatus)],
    ["Completed", item.completedAt ? formatDate(item.completedAt) : "Not completed"],
  ]));
  if (item.cancelReason) article.append(element("p", "rescue-item__note", `Reason: ${item.cancelReason}`));
  return article;
}

export async function mountRescueManagementPage(root, {
  availability = supportAvailabilityService,
  rescues = rescueService,
} = {}) {
  const controls = {
    toggle: root.querySelector("[data-rescue-mode-toggle]"), title: root.querySelector("[data-rescue-mode-title]"),
    description: root.querySelector("[data-rescue-mode-description]"), feedback: root.querySelector("[data-rescue-mode-feedback]"),
    requestList: root.querySelector("[data-rescue-requests-list]"), requestSummary: root.querySelector("[data-rescue-requests-summary]"),
    requestRefresh: root.querySelector("[data-rescue-requests-refresh]"), historyList: root.querySelector("[data-rescue-history-list]"),
    historySummary: root.querySelector("[data-rescue-history-summary]"), historyRefresh: root.querySelector("[data-rescue-history-refresh]"),
    historyMore: root.querySelector("[data-rescue-history-more]"),
  };
  if (Object.values(controls).some((control) => !control)) throw new Error("Rescue controls are unavailable.");

  let enabled = false, modeBusy = true, requestBusy = false, historyBusy = false, historyLoaded = false, disposed = false;
  let historyPage = 0, historyTotalPages = 0, historyTotalCount = 0, historyItems = [];
  let requestItems = [];
  const requestActions = new Map();
  let requestReloadPending = false;

  function renderMode(message = "", tone = "") {
    const copy = describe(enabled);
    controls.toggle.checked = enabled;
    controls.toggle.disabled = modeBusy;
    controls.title.textContent = modeBusy ? "Updating availability..." : copy.title;
    controls.description.textContent = copy.description;
    controls.feedback.textContent = message;
    controls.feedback.dataset.tone = tone;
    root.setAttribute("aria-busy", String(modeBusy));
  }

  function renderRequests(items) {
    requestItems = items;
    controls.requestList.replaceChildren();
    if (!enabled) {
      controls.requestSummary.textContent = "Rescue Mode is off.";
      controls.requestList.append(statePanel("Requests are paused", "Turn Rescue Mode on to view nearby SOS requests sent to you."));
    } else if (!items.length) {
      controls.requestSummary.textContent = "0 active requests sent to you.";
      controls.requestList.append(statePanel("No current requests", "New nearby SOS requests will appear here while Rescue Mode is on."));
    } else {
      controls.requestSummary.textContent = items.length === 1 ? "1 active request sent to you." : `${items.length} active requests sent to you.`;
      items.forEach((item) => controls.requestList.append(requestRow(
        item,
        acceptRequest,
        requestActions.get(item.sosRequestId),
      )));
    }
  }

  async function loadRequests({ silent = false } = {}) {
    if (disposed) return;
    if (requestBusy) {
      requestReloadPending = true;
      return;
    }
    if (!enabled) { renderRequests([]); return; }
    requestBusy = true;
    controls.requestRefresh.disabled = true;
    if (!silent) {
      controls.requestSummary.textContent = "Loading current requests...";
      controls.requestList.replaceChildren(statePanel("Checking for SOS requests", "Please wait a moment."));
    }
    try {
      const summaries = await rescues.listRescues();
      const items = await Promise.all(summaries.map(async (item) => {
        if (!item.rescueRequestId) return item;
        try {
          return { ...item, detail: await rescues.getDetail(item.rescueRequestId) };
        } catch {
          return item;
        }
      }));
      if (!disposed) renderRequests(items);
    } catch (error) {
      if (!disposed && !silent) {
        controls.requestSummary.textContent = "Current requests could not be loaded.";
        controls.requestList.replaceChildren(statePanel("Could not load requests", error?.message || "Please try again.", loadRequests));
      }
    } finally {
      requestBusy = false;
      if (!disposed) controls.requestRefresh.disabled = false;
      if (requestReloadPending && !disposed) {
        requestReloadPending = false;
        void loadRequests({ silent: true });
      }
    }
  }

  async function acceptRequest(item) {
    if (disposed || requestActions.get(item.sosRequestId)?.busy || item.rescueRequestId) return;
    requestActions.set(item.sosRequestId, { busy: true, message: "Recording your response..." });
    renderRequests(requestItems);
    try {
      const accepted = await rescues.acceptRescue(item.sosRequestId);
      if (disposed) return;
      let detail;
      try {
        detail = await rescues.getDetail(accepted.rescueRequestId);
      } catch {
        detail = undefined;
      }
      requestActions.set(item.sosRequestId, { tone: "success", message: "You are now supporting this SOS request." });
      requestItems = requestItems.map((request) => request.sosRequestId === item.sosRequestId
        ? { ...request, rescueRequestId: accepted.rescueRequestId, supportStatus: accepted.status, detail }
        : request);
      renderRequests(requestItems);
      await loadRequests({ silent: true });
      if (historyLoaded) await loadHistory();
    } catch (error) {
      if (!disposed) {
        requestActions.set(item.sosRequestId, { tone: "error", message: error?.message || "Could not accept this SOS request." });
        renderRequests(requestItems);
      }
    }
  }

  function renderHistory() {
    controls.historyList.replaceChildren();
    controls.historySummary.textContent = historyTotalCount === 1 ? "1 rescue request accepted by you." : `${historyTotalCount} rescue requests accepted by you.`;
    if (!historyItems.length) controls.historyList.append(statePanel("No rescue history", "Requests you accept will appear here."));
    else historyItems.forEach((item) => controls.historyList.append(historyRow(item)));
    controls.historyMore.hidden = historyPage >= historyTotalPages;
  }

  async function loadHistory({ append = false } = {}) {
    if (historyBusy || disposed) return;
    historyBusy = true;
    controls.historyRefresh.disabled = true;
    controls.historyMore.disabled = true;
    const nextPage = append ? historyPage + 1 : 1;
    if (!append) {
      controls.historySummary.textContent = "Loading rescue history...";
      controls.historyList.replaceChildren(statePanel("Loading history", "Please wait a moment."));
    }
    try {
      const result = await rescues.getHistory(nextPage, HISTORY_PAGE_SIZE);
      if (disposed) return;
      const existing = append ? historyItems : [];
      const seen = new Set(existing.map((item) => item.rescueRequestId));
      historyItems = [...existing, ...result.items.filter((item) => !seen.has(item.rescueRequestId))];
      historyPage = result.page;
      historyTotalPages = result.totalPages;
      historyTotalCount = result.totalCount;
      historyLoaded = true;
      renderHistory();
    } catch (error) {
      if (!disposed && !append) {
        controls.historySummary.textContent = "Rescue history could not be loaded.";
        controls.historyList.replaceChildren(statePanel("Could not load history", error?.message || "Please try again.", loadHistory));
      }
    } finally {
      historyBusy = false;
      if (!disposed) { controls.historyRefresh.disabled = false; controls.historyMore.disabled = false; }
    }
  }

  function locationFailure(error) {
    if (!disposed) {
      controls.feedback.textContent = error?.message || "Support location could not be refreshed.";
      controls.feedback.dataset.tone = "error";
    }
  }

  async function updateMode() {
    if (modeBusy || disposed) return;
    const requested = controls.toggle.checked;
    modeBusy = true;
    renderMode(requested ? "Requesting your current location..." : "Turning Rescue Mode off...");
    try {
      const profile = requested ? await availability.enable() : await availability.disable();
      if (disposed) return;
      enabled = profile?.isAvailableForSupport === true;
      renderMode(enabled ? "Rescue Mode is on. Your location will refresh automatically." : "Rescue Mode is off.", "success");
      if (enabled) await loadRequests(); else renderRequests([]);
    } catch (error) {
      if (!disposed) renderMode(error?.message || "Could not update Rescue Mode.", "error");
    } finally {
      modeBusy = false;
      if (!disposed) renderMode(controls.feedback.textContent, controls.feedback.dataset.tone);
    }
  }

  function selectTab(event) {
    const selected = event.currentTarget.dataset.rescueTab;
    root.querySelectorAll("[data-rescue-tab]").forEach((tab) => tab.setAttribute("aria-selected", String(tab.dataset.rescueTab === selected)));
    root.querySelectorAll("[data-rescue-panel]").forEach((panel) => { panel.hidden = panel.dataset.rescuePanel !== selected; });
    if (selected === "history" && !historyLoaded) void loadHistory();
  }

  function realtimeRefresh(event) {
    const type = String(event?.detail?.notificationType || event?.detail?.type || "").toLowerCase();
    if (!type || type.includes("sos") || type.includes("rescue") || type === "emergency") void loadRequests();
  }

  function realtimeStateRefresh() {
    void loadRequests({ silent: true });
    if (historyLoaded) void loadHistory();
  }

  root.querySelectorAll("[data-rescue-tab]").forEach((tab) => tab.addEventListener("click", selectTab));
  controls.toggle.addEventListener("change", updateMode);
  controls.requestRefresh.addEventListener("click", loadRequests);
  controls.historyRefresh.addEventListener("click", () => loadHistory());
  controls.historyMore.addEventListener("click", () => loadHistory({ append: true }));
  document.addEventListener("sos:notification-received", realtimeRefresh);
  document.addEventListener("sos:notification-sync", loadRequests);
  document.addEventListener("sos:sos-updated", realtimeStateRefresh);
  document.addEventListener("sos:rescue-status-changed", realtimeStateRefresh);

  renderMode();
  try {
    const profile = await availability.getProfile();
    if (disposed) return () => {};
    enabled = profile?.isAvailableForSupport === true;
    modeBusy = false;
    availability.initialize(profile, locationFailure);
    renderMode(enabled ? "Rescue Mode is on." : "Rescue Mode is off.");
    await loadRequests();
  } catch (error) {
    if (!disposed) {
      modeBusy = false;
      renderMode(error?.message || "Could not load Rescue Mode.", "error");
      renderRequests([]);
    }
  }

  const dispose = () => {
    if (disposed) return;
    disposed = true;
    controls.toggle.removeEventListener("change", updateMode);
    controls.requestRefresh.removeEventListener("click", loadRequests);
    document.removeEventListener("sos:notification-received", realtimeRefresh);
    document.removeEventListener("sos:notification-sync", loadRequests);
    document.removeEventListener("sos:sos-updated", realtimeStateRefresh);
    document.removeEventListener("sos:rescue-status-changed", realtimeStateRefresh);
    availability.dispose?.();
  };
  window.addEventListener("pagehide", dispose, { once: true });
  document.addEventListener("sos:logout", dispose, { once: true });
  return dispose;
}
