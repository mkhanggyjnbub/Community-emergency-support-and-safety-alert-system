import { notificationService } from '../services/notificationService.js';
import { credibilityService } from "../services/credibilityService.js";
import { penaltyService } from "../services/penaltyService.js";
import { violationBehaviorService } from "../services/violationBehaviorService.js";
import { supporterPerformanceService } from "../services/supporterPerformanceService.js";

export function formatCredibilityHistoryReason(reason) {
  const value = String(reason || "");
  const legacyPrefix = /^Credibility restored after request [0-9a-f-]{36}:\s*/i;
  if (!legacyPrefix.test(value)) return value;

  const reviewNote = value.replace(legacyPrefix, "").trim();
  return reviewNote
    ? `Credibility points restored: ${reviewNote}`
    : "Credibility points restored";
}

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

export function restoreStatus(item) {
  const status = (item.restoreRequestStatus || "").toLowerCase();
  if (status === "pending") return { status, label: "Pending review", blocksRequest: true };
  if (status === "approved") {
    const points = Number(item.restoredPoints || 0);
    return { status, label: points > 0 ? `Restored +${points}` : "Restored", blocksRequest: true };
  }
  if (status === "rejected") return { status, label: "Rejected", blocksRequest: false };
  return { status: "none", label: "Not requested", blocksRequest: false };
}

function appendRestoreStatus(cell, item) {
  if (item.pointDelta >= 0) {
    cell.textContent = "—";
    return;
  }
  const state = restoreStatus(item);
  const badge = document.createElement("span");
  badge.className = "profile-credibility__request-status";
  badge.dataset.status = state.status;
  badge.textContent = state.label;
  if (item.restoreReviewNote) badge.title = item.restoreReviewNote;
  cell.append(badge);
}

export async function mountProfileCredibility(root = document) {
  const panel = root.getElementById("userCredibilityPanel");
  if (!panel || panel.dataset.mounted === "true") return;
  panel.dataset.mounted = "true";
  panel.hidden = false;

  const credibilityDialog = root.getElementById("userCredibilityDialog");
  const openCredibilityDialog = root.getElementById("openCredibilityDialog");
  const closeCredibilityDialog = root.getElementById("closeCredibilityDialog");
  const tabs = [...panel.querySelectorAll("[data-credibility-tab]")];
  const tabPanels = [...panel.querySelectorAll("[data-credibility-panel]")];
  const score = root.getElementById("currentCredibilityScore");
  const status = root.getElementById("currentCredibilityStatus");
  const summaryFeedback = root.getElementById("credibilitySummaryFeedback");
  const historyBody = root.getElementById("profileCredibilityHistoryBody");
  const historyFeedback = root.getElementById("credibilityHistoryFeedback");
  const violationList = root.getElementById("profileViolationBehaviorList");
  const violationFeedback = root.getElementById("violationBehaviorFeedback");
  const violationAudienceTabs = [...panel.querySelectorAll("[data-violation-audience]")];
  const penaltyList = root.getElementById("profilePenaltyList");
  const penaltyFeedback = root.getElementById("penaltyFeedback");
  const penaltyAudienceTabs = [...panel.querySelectorAll("[data-penalty-audience]")];
  const restoreOptionsBody = root.getElementById("profileCredibilityRestoreBody");
  const restoreOptionsFeedback = root.getElementById("credibilityRestoreOptionsFeedback");
  const restoreTypeTabs = [...panel.querySelectorAll("[data-restore-type]")];
  const supportPointRestoreTab = root.getElementById("supportPointRestoreTab");
  const credibilityRestoreOptionsPanel = root.getElementById("credibilityRestoreOptionsPanel");
  const supportPointRestoreOptionsPanel = root.getElementById("supportPointRestoreOptionsPanel");
  const supportRestoreOptionsBody = root.getElementById("profileSupportPointRestoreBody");
  const supportRestoreOptionsFeedback = root.getElementById("supportPointRestoreOptionsFeedback");
  const previous = root.getElementById("credibilityHistoryPrevious");
  const next = root.getElementById("credibilityHistoryNext");
  const pageLabel = root.getElementById("credibilityHistoryPageLabel");
  const restoreDialog = root.getElementById("credibilityRestoreDialog");
  const restoreForm = root.getElementById("credibilityRestoreForm");
  const restoreHistoryId = root.getElementById("restoreHistoryId");
  const restoreContext = root.getElementById("restoreHistoryContext");
  const restoreContent = root.getElementById("restoreRequestContent");
  const restoreFeedback = root.getElementById("restoreRequestFeedback");
  const restoreSubmit = root.getElementById("submitRestoreRequest");
  const supportHistoryBody = root.getElementById("supportPointHistoryBody");
  const supportHistoryFeedback = root.getElementById("supportPointHistoryFeedback");
  const supportRestoreDialog = root.getElementById("supportPointRestoreDialog");
  const supportRestoreForm = root.getElementById("supportPointRestoreForm");
  const supportHistoryId = root.getElementById("supportPointHistoryId");
  const supportRestoreContext = root.getElementById("supportPointRestoreContext");
  const supportRestoreContent = root.getElementById("supportPointRestoreContent");
  const supportRestoreFeedback = root.getElementById("supportPointRestoreFeedback");
  const supportRestoreSubmit = root.getElementById("submitSupportPointRestore");
  const performanceTab = root.getElementById("credibilityTabPerformance");
  const supportHistoryTab = root.getElementById("supportPointHistoryTab");
  const pointHistoryTabs = [...panel.querySelectorAll("[data-point-history]")];
  const credibilityPointHistoryPanel = root.getElementById("credibilityPointHistoryPanel");
  const supportPointHistoryPanel = root.getElementById("supportPointHistoryPanel");
  const checkInButton = root.getElementById("credibilityCheckInButton");
  const checkInStatus = root.getElementById("credibilityCheckInStatus");
  const checkInProgress = root.getElementById("credibilityCheckInProgress");
  let pageNumber = 1;
  let totalPages = 1;
  let currentAudience = null;
  let selectedViolationAudience = null;
  let selectedPenaltyAudience = null;
  let currentData = null;
  let currentDataRequest = null;
  let violationLoadSequence = 0;
  let penaltyLoadSequence = 0;

  function selectRuleAudience(tabs, audience) {
    for (const tab of tabs) {
      tab.setAttribute("aria-pressed", String(tab.dataset.violationAudience === audience
        || tab.dataset.penaltyAudience === audience));
    }
  }

  async function getCurrentData() {
    if (currentData) return currentData;
    if (!currentDataRequest) {
      currentDataRequest = credibilityService.getCurrent()
        .then((data) => {
          currentData = data;
          const isSupporter = data.userType === "Supporter"
            || (data.supportPoints !== undefined && data.supportPoints !== null);
          currentAudience = isSupporter ? "supporter" : "customer";
          performanceTab.hidden = !isSupporter;
          supportHistoryTab.hidden = !isSupporter;
          supportPointRestoreTab.hidden = !isSupporter;
          if (!selectedViolationAudience) {
            selectedViolationAudience = currentAudience;
            selectRuleAudience(violationAudienceTabs, currentAudience);
          }
          if (!selectedPenaltyAudience) {
            selectedPenaltyAudience = currentAudience;
            selectRuleAudience(penaltyAudienceTabs, currentAudience);
          }
          return data;
        })
        .finally(() => { currentDataRequest = null; });
    }
    return currentDataRequest;
  }

  async function getCurrentAudience() {
    if (!currentAudience) await getCurrentData();
    return currentAudience;
  }

  async function loadCurrent() {
    summaryFeedback.textContent = "Loading score...";
    try {
      const data = await getCurrentData();
      score.textContent = String(data.credibilityScore);
      status.textContent = data.credibilityStatus || "Unknown";
      status.dataset.status = (data.credibilityStatus || "unknown").toLowerCase();

      const isSupporter = data.userType === "Supporter" || (data.supportPoints !== undefined && data.supportPoints !== null);
      const customerView = root.getElementById("customerCredibilityView");
      const supporterView = root.getElementById("supporterCredibilityView");

      if (isSupporter) {
        if (customerView) customerView.style.display = "none";
        if (supporterView) supporterView.style.display = "block";

        const statPoints = root.getElementById("supporterStatPoints");
        const statScore = root.getElementById("supporterStatScore");
        const scoreBar = root.getElementById("supporterScoreBar");
        const badge = root.getElementById("supporterStatusBadge");

        if (statPoints) statPoints.textContent = String(data.supportPoints ?? 0);
        const credScore = data.credibilityScore || 0;
        if (statScore) statScore.textContent = String(credScore);
        if (scoreBar) {
          scoreBar.style.width = Math.min(credScore, 100) + "%";
          if (credScore < 50) scoreBar.style.background = "#ef4444";
          else if (credScore < 80) scoreBar.style.background = "#eab308";
          else scoreBar.style.background = "#10b981";
        }
        if (badge) {
          badge.textContent = data.credibilityStatus || "Good";
        }
      } else {
        if (customerView) customerView.style.display = "block";
        if (supporterView) supporterView.style.display = "none";

        const credScore = data.credibilityScore ?? 0;
        const badge = root.getElementById("currentCredibilityBadge");
        const priorityVal = root.getElementById("customerPriorityValue");
        const scoreVal = root.getElementById("customerScoreVal");
        const scoreBar = root.getElementById("customerScoreBar");
        const scoreHint = root.getElementById("customerScoreHint");

        if (scoreVal) scoreVal.textContent = `${credScore} / 100`;

        if (scoreBar) {
          scoreBar.style.width = Math.min(credScore, 100) + "%";
          if (credScore < 50) {
            scoreBar.style.background = "#ef4444";
            if (badge) {
              badge.className = "badge badge-danger";
              badge.textContent = data.credibilityStatus || "Critical";
            }
            if (priorityVal) {
              priorityVal.textContent = "Verification required";
              priorityVal.style.color = "#dc2626";
            }
            if (scoreHint) {
              scoreHint.innerHTML = "⚠️ Your credibility score is low. Submit a restore request if you believe points were deducted incorrectly.";
            }
          } else if (credScore < 80) {
            scoreBar.style.background = "#eab308";
            if (badge) {
              badge.className = "badge badge-warning";
              badge.textContent = data.credibilityStatus || "Warning";
            }
            if (priorityVal) {
              priorityVal.textContent = "Standard";
              priorityVal.style.color = "#d97706";
            }
            if (scoreHint) {
              scoreHint.innerHTML = "💡 Keep your credibility score at <strong>80 or above</strong> so emergency requests can receive higher priority.";
            }
          } else {
            scoreBar.style.background = "#10b981";
            if (badge) {
              badge.className = "badge badge-success";
              badge.textContent = data.credibilityStatus || "Good";
            }
            if (priorityVal) {
              priorityVal.textContent = "High priority";
              priorityVal.style.color = "#16a34a";
            }
            if (scoreHint) {
              scoreHint.innerHTML = "✨ Excellent credibility! Your account receives priority matching with available rescuers when you send an SOS.";
            }
          }
        }
      }

      summaryFeedback.textContent = "";
    } catch (error) {
      summaryFeedback.textContent = error.message || "Unable to load credibility.";
    }
  }

  function renderCheckIn(data) {
    const streak = Number(data.currentStreak || 0);
    const credibilityScore = Number(data.credibilityScore || 0);
    const nextRewardPoints = Number(data.nextRewardPoints || 8);
    const daysUntilReward = Number(data.daysUntilReward || 7);
    const dayLabel = daysUntilReward === 1 ? "day" : "days";
    const completedInCycle = streak > 0 && streak % 7 === 0 ? 7 : streak % 7;
    checkInProgress.style.width = `${(completedInCycle / 7) * 100}%`;
    checkInButton.disabled = Boolean(data.checkedInToday);
    checkInButton.textContent = data.checkedInToday ? "Checked in today" : "Check in";
    if (credibilityScore >= 100) {
      checkInStatus.textContent = `100/100. ${streak}-day streak. Check in to keep your streak; no points will be added.`;
    } else {
      checkInStatus.textContent = data.rewardPoints > 0
        ? `${streak}-day streak. +${data.rewardPoints} credibility points today.`
        : `${streak}-day streak. ${daysUntilReward} ${dayLabel} to +${nextRewardPoints} points.`;
    }
  }

  async function loadCheckIn() {
    try {
      renderCheckIn(await credibilityService.getCheckInStatus());
    } catch (error) {
      checkInStatus.textContent = error.message || "Unable to load check-in status.";
      checkInButton.disabled = true;
    }
  }

  function openSupportPointRestore(item) {
    supportHistoryId.value = item.supportPointHistoryId;
    supportRestoreContext.textContent = `${item.pointDelta} points · ${item.reason}`;
    supportRestoreContent.value = "";
    supportRestoreFeedback.textContent = "";
    supportRestoreDialog.showModal();
    supportRestoreContent.focus();
  }

  async function loadSupporterPerformance() {
    const feedback = root.getElementById("supporterPerformanceFeedback");
    feedback.textContent = "Loading performance...";
    try {
      const performance = await supporterPerformanceService.getPerformance();
      root.getElementById("performanceAssigned").textContent = String(performance.assignedTasks ?? 0);
      root.getElementById("performanceCompleted").textContent = String(performance.completedTasks ?? 0);
      root.getElementById("performanceCancelled").textContent = String(performance.cancelledTasks ?? 0);
      root.getElementById("performanceDeclined").textContent = String(performance.declinedTasks ?? 0);
      root.getElementById("performanceSuccess").textContent = `${Number(performance.successRate ?? 0).toFixed(1)}%`;
      const seconds = Number(performance.averageResponseSeconds ?? 0);
      root.getElementById("performanceResponse").textContent = `${Math.floor(seconds / 60)}m ${Math.floor(seconds % 60)}s`;
      feedback.textContent = "";
    } catch (error) {
      feedback.textContent = error.message || "Unable to load performance.";
    }
  }

  async function loadSupportPointHistory() {
    supportHistoryFeedback.textContent = "Loading support point history...";
    try {
      const history = await supporterPerformanceService.getHistory({ pageNumber: 1, pageSize: 50 });
      supportHistoryBody.replaceChildren();
      if (!history.items.length) showMessage(supportHistoryBody, 5, "No support point history found.");
      for (const item of history.items) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString(), "", "Date");
        textCell(row, item.reason, "", "Reason");
        textCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta >= 0 ? "point-positive" : "point-negative", "Change");
        textCell(row, String(item.balanceAfter), "", "Balance");
        const action = document.createElement("td");
        action.dataset.label = "Request status";
        appendRestoreStatus(action, item);
        row.append(action);
        supportHistoryBody.append(row);
      }
      supportHistoryFeedback.textContent = "";
    } catch (error) {
      showMessage(supportHistoryBody, 5, "Could not load support point history.");
      supportHistoryFeedback.textContent = error.message || "Please try again.";
    }
  }

  function openRestore(item) {
    restoreHistoryId.value = item.historyId;
    restoreContext.textContent = `${item.pointDelta} points · ${item.reason}`;
    restoreContent.value = "";
    restoreFeedback.textContent = "";
    restoreDialog.showModal();
    restoreContent.focus();
  }

  async function loadHistory() {
    showMessage(historyBody, 5, "Loading history...");
    historyFeedback.textContent = "";
    previous.disabled = true;
    next.disabled = true;
    try {
      const data = await credibilityService.getHistory({ pageNumber, pageSize: 10 });
      pageNumber = data.pageNumber;
      totalPages = Math.max(data.totalPages, 1);
      pageLabel.textContent = `Page ${pageNumber} / ${totalPages}`;
      previous.disabled = pageNumber <= 1;
      next.disabled = pageNumber >= totalPages;
      historyBody.replaceChildren();
      if (data.items.length === 0) {
        showMessage(historyBody, 5, "No point history found.");
        return;
      }
      for (const item of data.items) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString("en-US"), "", "Date");
        textCell(row, formatCredibilityHistoryReason(item.reason), "", "Reason");
        textCell(row, item.pointDelta > 0 ? `+${item.pointDelta}` : String(item.pointDelta), item.pointDelta >= 0 ? "point-positive" : "point-negative", "Change");
        textCell(row, String(item.balanceAfter), "", "Balance");
        appendRestoreStatus(textCell(row, "", "", "Request status"), item);
        historyBody.append(row);
      }
    } catch (error) {
      showMessage(historyBody, 5, "Unable to load point history.");
      historyFeedback.textContent = error.message || "Please try again.";
    }
  }

  async function loadViolations() {
    const sequence = ++violationLoadSequence;
    violationFeedback.textContent = "Loading violations...";
    violationList.replaceChildren();
    try {
      const audience = selectedViolationAudience ?? await getCurrentAudience();
      if (sequence !== violationLoadSequence) return;
      selectedViolationAudience = audience;
      selectRuleAudience(violationAudienceTabs, audience);
      const items = await violationBehaviorService.listActive({ audience });
      if (sequence !== violationLoadSequence) return;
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
      if (sequence !== violationLoadSequence) return;
      violationFeedback.textContent = error.message || "Unable to load violation behaviors.";
    }
  }

  function formatSuspension(minutes) {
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

  async function loadPenalties() {
    const sequence = ++penaltyLoadSequence;
    penaltyFeedback.textContent = "Loading penalties...";
    penaltyList.replaceChildren();
    try {
      const audience = selectedPenaltyAudience ?? await getCurrentAudience();
      if (sequence !== penaltyLoadSequence) return;
      selectedPenaltyAudience = audience;
      selectRuleAudience(penaltyAudienceTabs, audience);
      const items = await penaltyService.listActive({ audience });
      if (sequence !== penaltyLoadSequence) return;
      penaltyFeedback.textContent = items.length ? "" : "No active penalties found.";
      for (const item of items) {
        const article = document.createElement("article");
        article.className = "profile-violation";
        const heading = document.createElement("div");
        heading.className = "profile-violation__heading";
        const name = document.createElement("strong");
        name.textContent = item.penaltyName;
        const deduction = document.createElement("span");
        deduction.className = "profile-violation__severity";
        deduction.textContent = `-${item.credibilityDeduction} points`;
        heading.append(name, deduction);
        const behavior = document.createElement("p");
        behavior.textContent = `${item.behaviorCode} — ${item.behaviorName}`;
        const suspension = document.createElement("p");
        suspension.textContent = formatSuspension(item.suspensionMinutes);
        article.append(heading, behavior, suspension);
        penaltyList.append(article);
      }
    } catch (error) {
      if (sequence !== penaltyLoadSequence) return;
      penaltyFeedback.textContent = error.message || "Unable to load penalties.";
    }
  }

  async function loadRestoreOptions() {
    showMessage(restoreOptionsBody, 4, "Loading deductions...");
    restoreOptionsFeedback.textContent = "";
    try {
      const data = await credibilityService.getHistory({ pageNumber: 1, pageSize: 100 });
      const deductions = data.items.filter((item) => item.pointDelta < 0);
      restoreOptionsBody.replaceChildren();
      if (deductions.length === 0) {
        showMessage(restoreOptionsBody, 4, "No deductions are eligible for a restore request.");
        return;
      }
      for (const item of deductions) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString("en-US"), "", "Date");
        textCell(row, item.reason, "", "Reason");
        textCell(row, String(item.pointDelta), "point-negative", "Points deducted");
        const action = textCell(row, "", "", "Action");
        const state = restoreStatus(item);
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn-outline profile-credibility__restore";
        button.disabled = state.blocksRequest;
        button.textContent = state.status === "rejected"
          ? "Resubmit request"
          : state.label === "Not requested"
            ? "Request restoration"
            : state.label;
        if (item.restoreReviewNote) button.title = item.restoreReviewNote;
        button.addEventListener("click", () => openRestore(item));
        action.append(button);
        restoreOptionsBody.append(row);
      }
    } catch (error) {
      showMessage(restoreOptionsBody, 4, "Unable to load deductions.");
      restoreOptionsFeedback.textContent = error.message || "Please try again.";
    }
  }

  async function loadSupportRestoreOptions() {
    showMessage(supportRestoreOptionsBody, 4, "Loading Support Point deductions...");
    supportRestoreOptionsFeedback.textContent = "";
    try {
      const data = await supporterPerformanceService.getHistory({ pageNumber: 1, pageSize: 100 });
      const deductions = data.items.filter((item) => item.pointDelta < 0);
      supportRestoreOptionsBody.replaceChildren();
      if (deductions.length === 0) {
        showMessage(supportRestoreOptionsBody, 4, "No Support Point deductions are available for a restore request.");
        return;
      }
      for (const item of deductions) {
        const row = document.createElement("tr");
        textCell(row, new Date(item.createdAt).toLocaleString("en-US"), "", "Date");
        textCell(row, item.reason, "", "Reason");
        textCell(row, String(item.pointDelta), "point-negative", "Points deducted");
        const action = textCell(row, "", "", "Status / Action");
        const state = restoreStatus(item);
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn-outline profile-credibility__restore";
        button.disabled = state.blocksRequest;
        button.textContent = state.status === "rejected"
          ? "Resubmit request"
          : state.status === "none"
            ? "Request restoration"
            : state.label;
        button.addEventListener("click", () => openSupportPointRestore(item));
        action.append(button);
        supportRestoreOptionsBody.append(row);
      }
    } catch (error) {
      showMessage(supportRestoreOptionsBody, 4, "Unable to load Support Point deductions.");
      supportRestoreOptionsFeedback.textContent = error.message || "Please try again.";
    }
  }

  async function loadRestoreSection() {
    const selected = restoreTypeTabs.find((tab) => tab.getAttribute("aria-pressed") === "true");
    if (selected?.dataset.restoreType === "support" && !selected.hidden) {
      await loadSupportRestoreOptions();
      return;
    }
    await loadRestoreOptions();
  }

  async function ensureTabLoaded(panelId) {
    const loaders = {
      currentCredibility: async () => Promise.all([loadCurrent(), loadCheckIn()]),
      credibilityHistory: loadHistory,
      supporterPerformance: loadSupporterPerformance,
      violationBehaviors: loadViolations,
      penalties: loadPenalties,
      credibilityRestoreRequests: loadRestoreSection,
    };
    await loaders[panelId]?.();
  }

  function activateTab(panelId, focus = false) {
    const activeTab = tabs.find((tab) => tab.dataset.credibilityTab === panelId) ?? tabs[0];
    for (const tab of tabs) {
      const active = tab === activeTab;
      tab.setAttribute("aria-selected", String(active));
      tab.tabIndex = active ? 0 : -1;
    }
    for (const tabPanel of tabPanels) {
      tabPanel.hidden = tabPanel.id !== activeTab.dataset.credibilityTab;
    }
    if (focus) activeTab.focus();
    void ensureTabLoaded(activeTab.dataset.credibilityTab);
  }

  previous.addEventListener("click", () => {
    if (pageNumber > 1) {
      pageNumber -= 1;
      void loadHistory();
    }
  });
  next.addEventListener("click", () => {
    if (pageNumber < totalPages) {
      pageNumber += 1;
      void loadHistory();
    }
  });
  for (const tab of tabs) {
    tab.addEventListener("click", () => activateTab(tab.dataset.credibilityTab));
    tab.addEventListener("keydown", (event) => {
      if (!(["ArrowLeft", "ArrowRight"].includes(event.key))) return;
      event.preventDefault();
      const offset = event.key === "ArrowRight" ? 1 : -1;
      const index = (tabs.indexOf(tab) + offset + tabs.length) % tabs.length;
      activateTab(tabs[index].dataset.credibilityTab, true);
    });
  }
  for (const tab of pointHistoryTabs) {
    tab.addEventListener("click", () => {
      const support = tab.dataset.pointHistory === "support";
      for (const item of pointHistoryTabs) item.setAttribute("aria-pressed", String(item === tab));
      credibilityPointHistoryPanel.hidden = support;
      supportPointHistoryPanel.hidden = !support;
      if (support) void loadSupportPointHistory();
      else void loadHistory();
    });
  }
  for (const tab of restoreTypeTabs) {
    tab.addEventListener("click", () => {
      const support = tab.dataset.restoreType === "support";
      for (const item of restoreTypeTabs) item.setAttribute("aria-pressed", String(item === tab));
      credibilityRestoreOptionsPanel.hidden = support;
      supportPointRestoreOptionsPanel.hidden = !support;
      if (support) void loadSupportRestoreOptions();
      else void loadRestoreOptions();
    });
  }
  for (const tab of violationAudienceTabs) {
    tab.addEventListener("click", () => {
      selectedViolationAudience = tab.dataset.violationAudience;
      selectRuleAudience(violationAudienceTabs, selectedViolationAudience);
      void loadViolations();
    });
  }
  for (const tab of penaltyAudienceTabs) {
    tab.addEventListener("click", () => {
      selectedPenaltyAudience = tab.dataset.penaltyAudience;
      selectRuleAudience(penaltyAudienceTabs, selectedPenaltyAudience);
      void loadPenalties();
    });
  }
  checkInButton.addEventListener("click", async () => {
    if (checkInButton.disabled) return;
    checkInButton.disabled = true;
    checkInStatus.textContent = "Checking in...";
    try {
      const data = await credibilityService.checkIn();
      renderCheckIn(data);
      currentData = null;
      currentDataRequest = null;
      await loadCurrent();
    } catch (error) {
      checkInStatus.textContent = error.message || "Unable to check in.";
      checkInButton.disabled = false;
    }
  });
  if (openCredibilityDialog && credibilityDialog) {
    openCredibilityDialog.addEventListener("click", () => {
      credibilityDialog.showModal();
      activateTab("currentCredibility");
    });
  }
  const openSupportPointsDialog = root.getElementById("openSupportPointsDialog");
  if (openSupportPointsDialog && credibilityDialog) {
    openSupportPointsDialog.addEventListener("click", () => {
      credibilityDialog.showModal();
      activateTab("currentCredibility");
    });
  }
  if (closeCredibilityDialog && credibilityDialog) {
    closeCredibilityDialog.addEventListener("click", () => credibilityDialog.close());
    credibilityDialog.addEventListener("click", (event) => {
      if (event.target === credibilityDialog) credibilityDialog.close();
    });
  }
  root.getElementById("cancelRestoreRequest").addEventListener("click", () => restoreDialog.close());
  restoreForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (restoreSubmit.disabled || !restoreForm.reportValidity()) return;
    restoreSubmit.disabled = true;
    restoreFeedback.textContent = "Submitting request...";
    try {
      const historyId = restoreHistoryId.value;
      await credibilityService.requestRestore(historyId, restoreContent.value);
      restoreDialog.close();
      restoreOptionsFeedback.textContent = "Request submitted for review.";
      await loadRestoreOptions();
    } catch (error) {
      restoreFeedback.textContent = error.message || "Unable to submit the restore request.";
    } finally {
      restoreSubmit.disabled = false;
    }
  });

  if (supportRestoreDialog) {
    root.getElementById("cancelSupportPointRestore").addEventListener("click", () => supportRestoreDialog.close());
    supportRestoreForm.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (supportRestoreSubmit.disabled || !supportRestoreForm.reportValidity()) return;
      supportRestoreSubmit.disabled = true;
      supportRestoreFeedback.textContent = "Submitting...";
      try {
        await supporterPerformanceService.requestRestore(supportHistoryId.value, supportRestoreContent.value);
        supportRestoreDialog.close();
        supportRestoreOptionsFeedback.textContent = "Request submitted for review.";
        await loadSupportRestoreOptions();
      } catch (error) {
        supportRestoreFeedback.textContent = error.message || "Could not send the restore request.";
      } finally {
        supportRestoreSubmit.disabled = false;
      }
    });
  }

  const params = new URLSearchParams(window.location.search);
  const initialTab = {
    current: "currentCredibility",
    history: "credibilityHistory",
    performance: "supporterPerformance",
    violations: "violationBehaviors",
    penalties: "penalties",
    restore: "credibilityRestoreRequests",
  }[params.get("tab")] || "currentCredibility";

  try {
    // Resolve the account type before selecting a deep-linked nested tab. Otherwise
    // Support Points can be selected while its tab is still hidden.
    await getCurrentData();
  } catch (error) {
    summaryFeedback.textContent = error.message || "Unable to identify the account type.";
  }
  activateTab(initialTab);
  if (initialTab === 'credibilityRestoreRequests' && params.get('notification')) {
    try {
      const detail = await notificationService.getNotificationDetail(params.get('notification'));
      const history = detail.restorationHistory;
      if (!history) throw new Error('This deduction is unavailable for restoration.');
      if (history.restoreRequestStatus === 'pending' || history.restoreRequestStatus === 'approved') {
        restoreOptionsFeedback.textContent = history.restoreRequestStatus === 'pending' ? 'Request pending.' : 'Points restored.';
      } else openRestore(history);
    } catch (error) { restoreOptionsFeedback.textContent = error.message || 'Unable to open the restore request.'; }
  }

  if (initialTab === "credibilityHistory" && params.get("history") === "support") {
    const supportTab = pointHistoryTabs.find((tab) => tab.dataset.pointHistory === "support");
    if (supportTab && !supportTab.hidden) supportTab.click();
  }
  if (initialTab === "credibilityRestoreRequests" && params.get("restore") === "support") {
    const supportTab = restoreTypeTabs.find((tab) => tab.dataset.restoreType === "support");
    if (supportTab && !supportTab.hidden) supportTab.click();
  }
}
