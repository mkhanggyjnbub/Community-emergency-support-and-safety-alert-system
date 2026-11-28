import { bindRestoreDialog } from "../components/restoreDialog.js";
import { notificationService } from '../services/notificationService.js';
import { credibilityService } from "../services/credibilityService.js";
import { penaltyService } from "../services/penaltyService.js";
import { violationBehaviorService } from "../services/violationBehaviorService.js";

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
  if (item.penaltyAppealId) return { status: "appeal", label: "View penalty appeal", blocksRequest: false };
  const status = (item.restoreRequestStatus || "").toLowerCase();
  if (status === "pending") return { status, label: "Pending review", blocksRequest: true };
  if (status === "approved") {
    const points = Number(item.restoredPoints || 0);
    return { status, label: points > 0 ? `Restored +${points}` : "Restored", blocksRequest: true };
  }
  if (status === "rejected") return { status, label: "Rejected", blocksRequest: false };
  return { status: "none", label: "Not requested", blocksRequest: false };
}

function normalizedAccessMode(mode) {
  return String(mode || "BLOCK").trim().replace(/[\s-]+/g, "_").toUpperCase();
}

export function buildCredibilityAccessViewModel(data) {
  const score = Math.max(0, Math.min(100, Number(data?.score) || 0));
  const required = Math.max(0, Math.min(100, Number(data?.requiredScoreForFullAccess) || 90));
  const features = Array.isArray(data?.features) ? data.features : [];
  const locked = [];
  const limited = [];
  const available = [];

  for (const feature of features) {
    const mode = normalizedAccessMode(feature.accessMode);
    const hasConditions = mode !== "ALLOW" || feature.maxUsage != null || feature.requiresReview === true;
    if (feature.isAllowed === false) locked.push(feature);
    else if (hasConditions) limited.push(feature);
    else available.push(feature);
  }

  const gap = required - score;
  return {
    score,
    required,
    locked,
    limited,
    available,
    total: features.length,
    hasFullAccess: locked.length === 0 && limited.length === 0,
    milestoneMessage: gap > 0
      ? `${gap} ${gap === 1 ? "point" : "points"} to full feature access`
      : gap === 0
        ? "Full access threshold reached"
        : `${Math.abs(gap)}-point buffer before feature restrictions may apply`,
  };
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
  const legacyParams = new URLSearchParams(window.location.search);
  const legacySupportView = ["support", "performance"].includes(legacyParams.get("tab"))
    || (legacyParams.get("tab") === "history" && legacyParams.get("history") === "support")
    || (legacyParams.get("tab") === "restore" && legacyParams.get("restore") === "support");
  if (legacySupportView) {
    const supportTab = legacyParams.get("tab") === "history"
      ? "history"
      : legacyParams.get("tab") === "restore" ? "restore" : "current";
    window.location.replace(`./support_point_management.html?tab=${supportTab}`);
    return;
  }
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
  const previous = root.getElementById("credibilityHistoryPrevious");
  const next = root.getElementById("credibilityHistoryNext");
  const pageLabel = root.getElementById("credibilityHistoryPageLabel");
  const restoreDialog = root.getElementById("credibilityRestoreDialog");
  const restoreForm = root.getElementById("credibilityRestoreForm");
  const restoreContext = root.getElementById("restoreHistoryContext");
  const restoreContent = root.getElementById("restoreRequestContent");
  const restoreFeedback = root.getElementById("restoreRequestFeedback");
  const restoreSubmit = root.getElementById("submitRestoreRequest");
  const checkInButton = root.getElementById("credibilityCheckInButton");
  const checkInStatus = root.getElementById("credibilityCheckInStatus");
  const checkInProgress = root.getElementById("credibilityCheckInProgress");
  const accessScore = root.getElementById("credibilityAccessScore");
  const accessLevel = root.getElementById("credibilityAccessLevel");
  const accessRequired = root.getElementById("credibilityAccessRequired");
  const accessRestrictedRange = root.getElementById("credibilityAccessRestrictedRange");
  const accessMilestone = root.getElementById("credibilityAccessMilestone");
  const accessTrack = root.getElementById("credibilityAccessTrack");
  const accessTrackFill = root.getElementById("credibilityAccessTrackFill");
  const accessTrackPointer = root.getElementById("credibilityAccessTrackPointer");
  const accessRangeCards = [...panel.querySelectorAll("[data-access-range]")];
  const accessFeedback = root.getElementById("credibilityAccessFeedback");
  const accessFull = root.getElementById("credibilityAccessFull");
  const accessFullMessage = root.getElementById("credibilityAccessFullMessage");
  const accessAvailableCount = root.getElementById("credibilityAccessAvailableCount");
  const accessGroups = root.getElementById("credibilityAccessGroups");
  const accessLimitedGroup = root.getElementById("credibilityAccessLimitedGroup");
  const accessLimitedCount = root.getElementById("credibilityAccessLimitedCount");
  const accessLimitedFeatures = root.getElementById("credibilityAccessLimitedFeatures");
  const accessLockedGroup = root.getElementById("credibilityAccessLockedGroup");
  const accessLockedCount = root.getElementById("credibilityAccessLockedCount");
  const accessLockedFeatures = root.getElementById("credibilityAccessLockedFeatures");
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
          const isSupporter = data.userType === "Supporter";
          currentAudience = isSupporter ? "supporter" : "customer";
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

      const isSupporter = data.userType === "Supporter";
      const customerView = root.getElementById("customerCredibilityView");
      const supporterView = root.getElementById("supporterCredibilityView");

      if (isSupporter) {
        if (customerView) customerView.style.display = "none";
        if (supporterView) supporterView.style.display = "block";

        const statScore = root.getElementById("supporterStatScore");
        const scoreBar = root.getElementById("supporterScoreBar");
        const badge = root.getElementById("supporterStatusBadge");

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

  const featureLabels = {
    COMMENT_CREATE: "Create comments",
    CHECKPOINT_CREATE: "Create checkpoints",
    CHECKPOINT_UPDATE: "Update published checkpoints",
    CHECKPOINT_DELETE: "Delete checkpoints",
    DANGEROUS_ROUTE_CREATE: "Create dangerous routes",
    DANGEROUS_ROUTE_UPDATE: "Update published dangerous routes",
    DANGEROUS_ROUTE_DELETE: "Delete dangerous routes",
    REPORT_CREATE: "Submit reports",
    SAFETY_CIRCLE_MANAGE: "Add/remove Safety Circle members, review requests, rename members, or enable location sharing",
    SUPPORTER_REGISTER: "Register as Supporter",
    SUPPORTER_READY: "Turn on Ready status",
    RESCUE_ACCEPT: "Accept rescue missions",
  };

  const accessLabels = {
    ALLOW: "Available",
    BLOCK: "Locked",
    LIMIT: "Limited",
    REVIEW: "Review required",
    LIMIT_REVIEW: "Limited + review",
  };

  function featureItem(feature, score, preview) {
    const item = document.createElement("article");
    item.className = "credibility-access-item";
    item.dataset.mode = normalizedAccessMode(feature.accessMode);
    const content = document.createElement("div");
    const title = document.createElement("h5");
    title.textContent = featureLabels[feature.featureCode]
      || feature.featureCode.toLowerCase().replaceAll("_", " ");
    const message = document.createElement("p");
    message.textContent = !feature.isAllowed && feature.requiredScore > score
      ? `Unlocks at ${feature.requiredScore} credibility points.`
      : feature.message || "Access is determined by your current credibility score.";
    content.append(title);
    if (!preview || feature.maxUsage == null) content.append(message);
    if (feature.maxUsage != null && feature.windowMinutes != null) {
      const quota = document.createElement("p");
      quota.className = "credibility-access-item__quota";
      const used = feature.remainingUsage == null
        ? null : Math.max(0, feature.maxUsage - feature.remainingUsage);
      const reset = feature.resetAt ? ` Resets ${new Date(feature.resetAt).toLocaleString()}.` : "";
      quota.textContent = used == null
        ? `Quota: ${feature.maxUsage} per rolling ${feature.windowMinutes} minutes.${reset}`
        : `Used ${used}; ${feature.remainingUsage} remaining of ${feature.maxUsage}.${reset}`;
      content.append(quota);
    }
    if (feature.requiresReview) {
      const review = document.createElement("p");
      review.className = "credibility-access-item__review";
      review.textContent = "New submissions or published changes remain pending until moderator review.";
      content.append(review);
    }
    const badge = document.createElement("span");
    badge.className = "credibility-access-item__badge";
    const mode = normalizedAccessMode(feature.accessMode);
    badge.textContent = accessLabels[mode] || feature.accessMode;
    item.append(content, badge);
    return item;
  }

  const previewScores = { critical: 0, restricted: 20, warning: 50, good: 80 };
  let currentAccess = null;
  let currentRange = null;
  let selectedRange = null;
  let accessPreviewVersion = 0;
  let accessStatusVersion = 0;

  function markAccessRanges() {
    for (const card of accessRangeCards) {
      const isCurrent = card.dataset.accessRange === currentRange;
      const isSelected = card.dataset.accessRange === (selectedRange ?? currentRange);
      card.classList.toggle("is-current", isCurrent);
      card.classList.toggle("is-selected", isSelected);
      card.setAttribute("aria-pressed", String(isSelected));
      if (isCurrent) card.setAttribute("aria-current", "true");
      else card.removeAttribute("aria-current");
    }
  }

  function clearAccessDetails() {
    accessLimitedFeatures.replaceChildren();
    accessLockedFeatures.replaceChildren();
    accessFull.hidden = accessGroups.hidden = true;
  }

  function renderAccessDetails(data, preview) {
    const view = buildCredibilityAccessViewModel(data);
    clearAccessDetails();
    if (view.hasFullAccess) {
      accessFull.hidden = false;
      accessFullMessage.textContent = view.total
        ? `${view.total} credibility-aware feature actions have standard access at this score.`
        : "No credibility restrictions apply at this score.";
      accessAvailableCount.textContent = `${view.total} available`;
      return;
    }
    accessGroups.hidden = false;
    accessLimitedGroup.hidden = view.limited.length === 0;
    accessLockedGroup.hidden = view.locked.length === 0;
    accessLimitedCount.textContent = `${view.limited.length} ${view.limited.length === 1 ? "feature" : "features"}`;
    accessLockedCount.textContent = `${view.locked.length} ${view.locked.length === 1 ? "feature" : "features"}`;
    view.limited.forEach((feature) => accessLimitedFeatures.append(featureItem(feature, view.score, preview)));
    view.locked.forEach((feature) => accessLockedFeatures.append(featureItem(feature, view.score, preview)));
  }

  async function showSelectedAccess() {
    const version = ++accessPreviewVersion;
    markAccessRanges();
    if (!selectedRange || selectedRange === currentRange) {
      renderAccessDetails(currentAccess, false);
      accessFeedback.textContent = "";
      return;
    }
    const score = selectedRange === "full" ? buildCredibilityAccessViewModel(currentAccess).required : previewScores[selectedRange];
    const label = accessRangeCards.find(card => card.dataset.accessRange === selectedRange).querySelector("strong").textContent;
    clearAccessDetails();
    accessFeedback.textContent = `Loading ${label} limits…`;
    try {
      const data = await credibilityService.getAccessPreview(score);
      if (version !== accessPreviewVersion) return;
      renderAccessDetails(data, true);
      accessFeedback.textContent = `Previewing ${label} at ${data.score} points.`;
    } catch (error) {
      if (version === accessPreviewVersion)
        accessFeedback.textContent = error.message || "Unable to load this level. Select it again to retry.";
    }
  }

  for (const card of accessRangeCards) {
    card.addEventListener("click", () => {
      if (!currentAccess) return;
      selectedRange = card.dataset.accessRange === currentRange ? null : card.dataset.accessRange;
      void showSelectedAccess();
    });
  }

  async function loadAccessStatus() {
    accessFeedback.textContent = "Loading access status...";
    const version = ++accessStatusVersion;
    accessPreviewVersion++;
    clearAccessDetails();
    try {
      const data = await credibilityService.getAccess();
      if (version !== accessStatusVersion) return;
      currentAccess = data;
      const view = buildCredibilityAccessViewModel(data);
      accessScore.textContent = String(view.score);
      accessLevel.textContent = data.level;
      accessRequired.textContent = `${view.required}+`;
      accessRestrictedRange.textContent = "20-49";
      accessMilestone.textContent = view.milestoneMessage;
      accessTrackFill.style.width = `${view.score}%`;
      accessTrackPointer.style.left = `${Math.max(2, Math.min(98, view.score))}%`;
      accessTrack.setAttribute("aria-label", `${view.score} of 100 credibility points. ${view.milestoneMessage}.`);
      currentRange = view.score < 20 ? "critical"
        : view.score < 50 ? "restricted"
        : view.score < 80 ? "warning"
        : view.score < view.required ? "good" : "full";
      accessRangeCards.forEach(card => { card.disabled = false; });
      await showSelectedAccess();
    } catch (error) {
      if (version === accessStatusVersion)
        accessFeedback.textContent = error.message || "Unable to load access status.";
    }
  }

  const openRestore = bindRestoreDialog({
    dialog: restoreDialog, form: restoreForm, title: root.getElementById("credibilityRestoreTitle"),
    context: restoreContext, reason: restoreContent, feedback: restoreFeedback, submit: restoreSubmit,
    cancel: root.getElementById("cancelRestoreRequest"),
    requestRestore: (item, reason) => credibilityService.requestRestore(item.historyId, reason),
    onRestored: () => loadRestoreOptions(true),
  });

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

  let restoreLoad;
  let restoreRefreshPending = false;
  function loadRestoreOptions(refresh = false) {
    if (restoreLoad) {
      restoreRefreshPending ||= refresh;
      return restoreLoad;
    }
    restoreLoad = fetchRestoreRows(refresh).finally(() => {
      restoreLoad = null;
      if (restoreRefreshPending) {
        restoreRefreshPending = false;
        void loadRestoreOptions(true);
      }
    });
    return restoreLoad;
  }

  async function fetchRestoreRows(background) {
    if (!background) showMessage(restoreOptionsBody, 4, "Loading deductions...");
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
        button.addEventListener("click", () => void openRestore(item));
        action.append(button);
        restoreOptionsBody.append(row);
      }
    } catch (error) {
      showMessage(restoreOptionsBody, 4, "Unable to load deductions.");
      restoreOptionsFeedback.textContent = error.message || "Please try again.";
    }
  }

  async function ensureTabLoaded(panelId) {
    const loaders = {
      currentCredibility: async () => Promise.all([loadCurrent(), loadCheckIn()]),
      credibilityAccessStatus: loadAccessStatus,
      credibilityHistory: loadHistory,
      violationBehaviors: loadViolations,
      penalties: loadPenalties,
      credibilityRestoreRequests: loadRestoreOptions,
    };
    await loaders[panelId]?.();
  }

  function activateTab(panelId, focus = false) {
    const requestedTab = tabs.find((tab) => tab.dataset.credibilityTab === panelId);
    const activeTab = requestedTab && !requestedTab.hidden
      ? requestedTab
      : tabs.find((tab) => !tab.hidden);
    if (!activeTab) return;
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

  let realtimeRefreshTimer = null;
  const refreshActiveTab = () => {
    currentData = null;
    currentDataRequest = null;
    const activePanel = tabs.find((tab) => tab.getAttribute("aria-selected") === "true")
      ?.dataset.credibilityTab;
    if (activePanel === "credibilityRestoreRequests") void loadRestoreOptions(true);
    else if (activePanel) void ensureTabLoaded(activePanel);
  };
  const scheduleRealtimeRefresh = (event) => {
    const active = tabs.find(tab => tab.getAttribute("aria-selected") === "true");
    if (active?.dataset.credibilityTab === "credibilityRestoreRequests" &&
        !["sos:restore-request-changed", "sos:credibility-support-sync", "sos:credibility-changed"].includes(event.type)) return;
    const pointType = event.detail?.pointType;
    if (event.type === "sos:restore-request-changed" && pointType && !["penalty_appeal", "credibility"].includes(pointType)) return;
    if (realtimeRefreshTimer !== null) window.clearTimeout(realtimeRefreshTimer);
    realtimeRefreshTimer = window.setTimeout(refreshActiveTab, 150);
  };
  const realtimeEvents = [
    "sos:credibility-changed",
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
      const visibleTabs = tabs.filter((item) => !item.hidden);
      const index = (visibleTabs.indexOf(tab) + offset + visibleTabs.length) % visibleTabs.length;
      activateTab(visibleTabs[index].dataset.credibilityTab, true);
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
      await loadAccessStatus();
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
  if (closeCredibilityDialog && credibilityDialog) {
    closeCredibilityDialog.addEventListener("click", () => credibilityDialog.close());
    credibilityDialog.addEventListener("click", (event) => {
      if (event.target === credibilityDialog) credibilityDialog.close();
    });
  }

  const params = new URLSearchParams(window.location.search);
  const initialTab = {
    credibility: "currentCredibility",
    current: "currentCredibility",
    history: "credibilityHistory",
    access: "credibilityAccessStatus",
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
