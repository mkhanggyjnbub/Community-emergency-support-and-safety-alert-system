import { bindRestoreDialog } from "../components/restoreDialog.js";
import { credibilityService } from "../services/credibilityService.js";
import { penaltyService } from "../services/penaltyService.js";
import { supporterPerformanceService } from "../services/supporterPerformanceService.js";
import { violationBehaviorService } from "../services/violationBehaviorService.js";

function textCell(row, value, className = "", label = "") {
  const cell = document.createElement("td");
  cell.textContent = value;
  if (className) cell.className = className;
  if (label) cell.dataset.label = label;
  row.append(cell);
  return cell;
}

function showMessage(body, columns, message) {
  const row = document.createElement("tr");
  const cell = textCell(row, message);
  cell.colSpan = columns;
  cell.className = "profile-credibility__empty";
  body.replaceChildren(row);
}

function restoreState(item) {
  if (item.penaltyAppealId) return { status: "appeal", label: "View penalty appeal", blocksRequest: false };
  const status = String(item.restoreRequestStatus || "").toLowerCase();
  if (status === "pending") return { status, label: "Pending review", blocksRequest: true };
  if (status === "approved") {
    const points = Number(item.restoredPoints || 0);
    return { status, label: points > 0 ? `Restored +${points}` : "Restored", blocksRequest: true };
  }
  if (status === "rejected") return { status, label: "Rejected", blocksRequest: false };
  return { status: "none", label: "Not requested", blocksRequest: false };
}

function appendRestoreStatus(cell, item) {
  if (Number(item.pointDelta) >= 0) {
    cell.textContent = "—";
    return;
  }
  const state = restoreState(item);
  const badge = document.createElement("span");
  badge.className = "profile-credibility__request-status";
  badge.dataset.status = state.status;
  badge.textContent = state.label;
  if (item.restoreReviewNote) badge.title = item.restoreReviewNote;
  cell.append(badge);
}

function formatSuspension(item) {
  if (item.isPermanentSuspension) return "Permanent suspension";
  const minutes = Number(item.suspensionMinutes || 0);
  if (minutes === 0) return "No suspension";
  const days = Math.floor(minutes / 1440);
  const hours = Math.floor((minutes % 1440) / 60);
  const remaining = minutes % 60;
  const duration = [
    days && `${days} day${days === 1 ? "" : "s"}`,
    hours && `${hours} hour${hours === 1 ? "" : "s"}`,
    remaining && `${remaining} minute${remaining === 1 ? "" : "s"}`,
  ].filter(Boolean).join(" ");
  return `Suspended for ${duration}`;
}

function selectAudience(tabs, audience) {
  for (const tab of tabs) {
    tab.setAttribute("aria-pressed", String(
      tab.dataset.violationAudience === audience || tab.dataset.penaltyAudience === audience,
    ));
  }
}

export async function mountProfileSupportPoints(root = document) {
  const panel = root.getElementById("supportPointManagementPanel");
  if (!panel || panel.dataset.mounted === "true") return;
  panel.dataset.mounted = "true";

  const accessFeedback = root.getElementById("currentSupportPointsFeedback");
  try {
    const account = await credibilityService.getCurrent();
    const isSupporter = account.userType === "Supporter"
      || (account.supportPoints !== undefined && account.supportPoints !== null);
    if (!isSupporter) {
      window.location.replace("./credibility_management.html");
      return;
    }
  } catch (error) {
    accessFeedback.textContent = error.message || "Unable to verify Supporter access.";
    panel.hidden = false;
    return;
  }

  panel.hidden = false;

  const tabs = [...panel.querySelectorAll("[data-support-tab]")];
  const tabPanels = [...panel.querySelectorAll("[data-support-panel]")];
  const historyBody = root.getElementById("supportPointHistoryBody");
  const historyFeedback = root.getElementById("supportPointHistoryFeedback");
  const historyPrevious = root.getElementById("supportHistoryPrevious");
  const historyNext = root.getElementById("supportHistoryNext");
  const historyPageLabel = root.getElementById("supportHistoryPageLabel");
  const restoreBody = root.getElementById("profileSupportPointRestoreBody");
  const restoreOptionsFeedback = root.getElementById("supportPointRestoreOptionsFeedback");
  const restoreDialog = root.getElementById("supportPointRestoreDialog");
  const restoreForm = root.getElementById("supportPointRestoreForm");
  const restoreContext = root.getElementById("supportPointRestoreContext");
  const restoreContent = root.getElementById("supportPointRestoreContent");
  const restoreFeedback = root.getElementById("supportPointRestoreFeedback");
  const restoreSubmit = root.getElementById("submitSupportPointRestore");
  const violationTabs = [...panel.querySelectorAll("[data-violation-audience]")];
  const penaltyTabs = [...panel.querySelectorAll("[data-penalty-audience]")];
  const violationList = root.getElementById("profileViolationBehaviorList");
  const violationFeedback = root.getElementById("violationBehaviorFeedback");
  const penaltyList = root.getElementById("profilePenaltyList");
  const penaltyFeedback = root.getElementById("penaltyFeedback");
  let historyPage = 1;
  let historyTotalPages = 1;
  let selectedViolationAudience = "supporter";
  let selectedPenaltyAudience = "supporter";
  let violationSequence = 0;
  let penaltySequence = 0;

  async function loadCurrentPoints() {
    const feedback = root.getElementById("currentSupportPointsFeedback");
    feedback.textContent = "Loading Support Points...";
    try {
      const data = await supporterPerformanceService.getPoints();
      const points = Math.max(0, Math.min(100, Number(data.supportPoints ?? 0)));
      root.getElementById("currentSupportPointsValue").textContent = `${points} / 100`;
      const bar = root.getElementById("currentSupportPointsBar");
      bar.style.width = `${points}%`;
      bar.dataset.status = points < 30 ? "demoted" : points < 50 ? "probation" : "active";
      renderLifecycle(data.lifecycle);
      feedback.textContent = "";
    } catch (error) {
      feedback.textContent = error.message || "Unable to load Support Points.";
    }
  }

  function renderLifecycle(lifecycle) {
    const summary = root.getElementById("supporterLifecycleSummary");
    const timeline = root.getElementById("supporterLifecycleTimeline");
    if (!lifecycle) {
      summary.hidden = true;
      timeline.hidden = true;
      return;
    }
    summary.hidden = false;
    const badge = root.getElementById("supporterLifecycleBadge");
    badge.textContent = lifecycle.statusLabel || lifecycle.supporterStatus || "Unknown";
    badge.dataset.status = String(lifecycle.supporterStatus || "unknown").toLowerCase();
    summary.dataset.status = badge.dataset.status;
    root.getElementById("supporterLifecycleDescription").textContent = lifecycle.statusDescription || "";
    const latest = Array.isArray(lifecycle.events) ? lifecycle.events[0] : null;
    root.getElementById("supporterLifecycleChangedAt").textContent = latest?.effectiveAt
      ? new Date(latest.effectiveAt).toLocaleString() : "Not available";
    root.getElementById("supporterLifecycleReason").textContent = latest?.reason || lifecycle.lastDemotionReason || "Not available";
    root.getElementById("supporterLifecycleCooldown").textContent = lifecycle.cooldownUntil
      ? new Date(lifecycle.cooldownUntil).toLocaleString() : "Not applicable";
    const events = Array.isArray(lifecycle.events) ? lifecycle.events : [];
    timeline.hidden = events.length === 0;
    timeline.replaceChildren();
    if (!events.length) return;
    const heading = document.createElement("h4");
    heading.textContent = "Supporter lifecycle history";
    timeline.append(heading);
    for (const item of events) {
      const entry = document.createElement("article");
      entry.dataset.status = String(item.toSupporterStatus || "unknown").toLowerCase();
      const title = document.createElement("strong");
      title.textContent = String(item.eventType || "status_changed").replaceAll("_", " ");
      const detail = document.createElement("p");
      detail.textContent = `${new Date(item.effectiveAt).toLocaleString()} · ${item.reason || "No reason provided"}`;
      entry.append(title, detail);
      timeline.append(entry);
    }
  }

  async function loadPerformance() {
    const feedback = root.getElementById("supporterPerformanceFeedback");
    feedback.textContent = "Loading performance...";
    try {
      const data = await supporterPerformanceService.getPerformance();
      root.getElementById("performanceAssigned").textContent = String(data.assignedTasks ?? 0);
      root.getElementById("performanceCompleted").textContent = String(data.completedTasks ?? 0);
      root.getElementById("performanceCancelled").textContent = String(data.cancelledTasks ?? 0);
      root.getElementById("performanceDeclined").textContent = String(data.declinedTasks ?? 0);
      root.getElementById("performanceSuccess").textContent = `${Number(data.successRate ?? 0).toFixed(1)}%`;
      const seconds = Number(data.averageResponseSeconds ?? 0);
      root.getElementById("performanceResponse").textContent = `${Math.floor(seconds / 60)}m ${Math.floor(seconds % 60)}s`;
      feedback.textContent = "";
    } catch (error) {
      feedback.textContent = error.message || "Unable to load performance.";
    }
  }

  async function loadHistory() {
    showMessage(historyBody, 5, "Loading Support Point history...");
    historyFeedback.textContent = "";
    historyPrevious.disabled = true;
    historyNext.disabled = true;
    try {
      const data = await supporterPerformanceService.getHistory({ pageNumber: historyPage, pageSize: 10 });
      historyPage = Number(data.pageNumber || 1);
      historyTotalPages = Math.max(Number(data.totalPages || 1), 1);
      historyPageLabel.textContent = `Page ${historyPage} / ${historyTotalPages}`;
      historyPrevious.disabled = historyPage <= 1;
      historyNext.disabled = historyPage >= historyTotalPages;
      historyBody.replaceChildren();
      if (!data.items.length) {
        showMessage(historyBody, 5, "No Support Point history found.");
        return;
      }
      for (const item of data.items) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString(), "", "Date");
        textCell(row, item.reason, "", "Reason");
        textCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta >= 0 ? "point-positive" : "point-negative", "Change");
        textCell(row, String(item.balanceAfter), "", "Balance");
        appendRestoreStatus(textCell(row, "", "", "Request status"), item);
        historyBody.append(row);
      }
    } catch (error) {
      showMessage(historyBody, 5, "Unable to load Support Point history.");
      historyFeedback.textContent = error.message || "Please try again.";
    }
  }

  const openRestore = bindRestoreDialog({
    dialog: restoreDialog, form: restoreForm, title: root.getElementById("supportPointRestoreTitle"),
    context: restoreContext, reason: restoreContent, feedback: restoreFeedback, submit: restoreSubmit,
    cancel: root.getElementById("cancelSupportPointRestore"),
    requestRestore: (item, reason) => supporterPerformanceService.requestRestore(item.supportPointHistoryId, reason),
    onRestored: () => loadRestoreRequests(true),
  });

  let restoreLoad;
  let restoreRefreshPending = false;
  function loadRestoreRequests(refresh = false) {
    if (restoreLoad) {
      restoreRefreshPending ||= refresh;
      return restoreLoad;
    }
    restoreLoad = fetchRestoreRows(refresh).finally(() => {
      restoreLoad = null;
      if (restoreRefreshPending) {
        restoreRefreshPending = false;
        void loadRestoreRequests(true);
      }
    });
    return restoreLoad;
  }

  async function fetchRestoreRows(background) {
    if (!background) showMessage(restoreBody, 4, "Loading Support Point deductions...");
    restoreOptionsFeedback.textContent = "";
    try {
      const data = await supporterPerformanceService.getHistory({ pageNumber: 1, pageSize: 100 });
      const deductions = data.items.filter((item) => Number(item.pointDelta) < 0);
      restoreBody.replaceChildren();
      if (!deductions.length) {
        showMessage(restoreBody, 4, "No Support Point deductions are available for a restore request.");
        return;
      }
      for (const item of deductions) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString(), "", "Date");
        textCell(row, item.reason, "", "Reason");
        textCell(row, String(item.pointDelta), "point-negative", "Points deducted");
        const action = textCell(row, "", "", "Status / Action");
        const state = restoreState(item);
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn-outline profile-credibility__restore";
        button.disabled = state.blocksRequest;
        button.textContent = state.status === "rejected"
          ? "Resubmit request"
          : state.status === "none" ? "Request restoration" : state.label;
        if (item.restoreReviewNote) button.title = item.restoreReviewNote;
        button.addEventListener("click", () => void openRestore(item));
        action.append(button);
        restoreBody.append(row);
      }
    } catch (error) {
      showMessage(restoreBody, 4, "Unable to load Support Point deductions.");
      restoreOptionsFeedback.textContent = error.message || "Please try again.";
    }
  }

  async function loadViolations() {
    const sequence = ++violationSequence;
    violationFeedback.textContent = "Loading violations...";
    violationList.replaceChildren();
    try {
      const items = await violationBehaviorService.listActive({ audience: selectedViolationAudience });
      if (sequence !== violationSequence) return;
      violationFeedback.textContent = items.length ? "" : "No active violations.";
      for (const item of items) {
        const article = document.createElement("article");
        article.className = "profile-violation";
        const heading = document.createElement("div");
        heading.className = "profile-violation__heading";
        const name = document.createElement("strong");
        name.textContent = item.behaviorName;
        const severity = document.createElement("span");
        severity.className = "profile-violation__severity";
        severity.dataset.severity = item.severity;
        severity.textContent = item.severity;
        heading.append(name, severity);
        const description = document.createElement("p");
        description.textContent = item.description;
        article.append(heading, description);
        violationList.append(article);
      }
    } catch (error) {
      if (sequence === violationSequence) violationFeedback.textContent = error.message || "Unable to load violation behaviors.";
    }
  }

  async function loadPenalties() {
    const sequence = ++penaltySequence;
    penaltyFeedback.textContent = "Loading penalties...";
    penaltyList.replaceChildren();
    try {
      const items = await penaltyService.listActive({ audience: selectedPenaltyAudience });
      if (sequence !== penaltySequence) return;
      penaltyFeedback.textContent = items.length ? "" : "No active penalties found.";
      for (const item of items) {
        const article = document.createElement("article");
        article.className = "profile-violation";
        const heading = document.createElement("div");
        heading.className = "profile-violation__heading";
        const name = document.createElement("strong");
        name.textContent = item.penaltyName;
        const credibility = document.createElement("p");
        credibility.textContent = `Credibility deduction: ${Number(item.credibilityDeduction || 0)} points`;
        const support = document.createElement("p");
        support.textContent = `Support Point deduction: ${Number(item.supportPointDeduction || 0)} points`;
        const behavior = document.createElement("p");
        behavior.textContent = `${item.behaviorCode} — ${item.behaviorName}`;
        const suspension = document.createElement("p");
        suspension.textContent = formatSuspension(item);
        heading.append(name);
        article.append(heading, behavior, credibility, support, suspension);
        penaltyList.append(article);
      }
    } catch (error) {
      if (sequence === penaltySequence) penaltyFeedback.textContent = error.message || "Unable to load penalties.";
    }
  }

  const loaders = {
    currentSupportPoints: loadCurrentPoints,
    supportPointHistory: loadHistory,
    supporterPerformance: loadPerformance,
    supportViolationBehaviors: loadViolations,
    supportPenalties: loadPenalties,
    supportPointRestoreRequests: loadRestoreRequests,
  };

  function activateTab(panelId, focus = false) {
    const activeTab = tabs.find((tab) => tab.dataset.supportTab === panelId) ?? tabs[0];
    for (const tab of tabs) {
      const active = tab === activeTab;
      tab.setAttribute("aria-selected", String(active));
      tab.tabIndex = active ? 0 : -1;
    }
    for (const tabPanel of tabPanels) tabPanel.hidden = tabPanel.id !== activeTab.dataset.supportTab;
    if (focus) activeTab.focus();
    void loaders[activeTab.dataset.supportTab]?.();
  }

  let realtimeRefreshTimer = null;
  const refreshActiveTab = () => {
    const activePanel = tabs.find((tab) => tab.getAttribute("aria-selected") === "true")
      ?.dataset.supportTab;
    if (activePanel === "supportPointRestoreRequests") void loadRestoreRequests(true);
    else if (activePanel) void loaders[activePanel]?.();
  };
  const scheduleRealtimeRefresh = (event) => {
    const active = tabs.find(tab => tab.getAttribute("aria-selected") === "true");
    if (active?.dataset.supportTab === "supportPointRestoreRequests" &&
        !["sos:restore-request-changed", "sos:credibility-support-sync", "sos:support-points-changed"].includes(event.type)) return;
    const pointType = event.detail?.pointType;
    if (event.type === "sos:restore-request-changed" && pointType && !["penalty_appeal", "support_points"].includes(pointType)) return;
    if (realtimeRefreshTimer !== null) window.clearTimeout(realtimeRefreshTimer);
    realtimeRefreshTimer = window.setTimeout(refreshActiveTab, 150);
  };
  const realtimeEvents = [
    "sos:support-points-changed",
    "sos:supporter-lifecycle-changed",
    "sos:supporter-performance-changed",
    "sos:restore-request-changed",
    "sos:violation-catalog-changed",
    "sos:penalty-catalog-changed",
    "sos:credibility-support-sync",
    "sos:credibility-catalog-sync",
  ];
  for (const eventName of realtimeEvents) {
    document.addEventListener(eventName, scheduleRealtimeRefresh);
  }
  window.addEventListener("pagehide", () => {
    if (realtimeRefreshTimer !== null) window.clearTimeout(realtimeRefreshTimer);
    for (const eventName of realtimeEvents) {
      document.removeEventListener(eventName, scheduleRealtimeRefresh);
    }
  }, { once: true });

  for (const tab of tabs) {
    tab.addEventListener("click", () => activateTab(tab.dataset.supportTab));
    tab.addEventListener("keydown", (event) => {
      if (!["ArrowLeft", "ArrowRight"].includes(event.key)) return;
      event.preventDefault();
      const offset = event.key === "ArrowRight" ? 1 : -1;
      const index = (tabs.indexOf(tab) + offset + tabs.length) % tabs.length;
      activateTab(tabs[index].dataset.supportTab, true);
    });
  }
  for (const tab of violationTabs) {
    tab.addEventListener("click", () => {
      selectedViolationAudience = tab.dataset.violationAudience;
      selectAudience(violationTabs, selectedViolationAudience);
      void loadViolations();
    });
  }
  for (const tab of penaltyTabs) {
    tab.addEventListener("click", () => {
      selectedPenaltyAudience = tab.dataset.penaltyAudience;
      selectAudience(penaltyTabs, selectedPenaltyAudience);
      void loadPenalties();
    });
  }
  historyPrevious.addEventListener("click", () => {
    if (historyPage > 1) {
      historyPage -= 1;
      void loadHistory();
    }
  });
  historyNext.addEventListener("click", () => {
    if (historyPage < historyTotalPages) {
      historyPage += 1;
      void loadHistory();
    }
  });

  const initialTab = {
    current: "currentSupportPoints",
    history: "supportPointHistory",
    performance: "supporterPerformance",
    violations: "supportViolationBehaviors",
    penalties: "supportPenalties",
    restore: "supportPointRestoreRequests",
  }[new URLSearchParams(window.location.search).get("tab")] || "currentSupportPoints";
  activateTab(initialTab);
}
