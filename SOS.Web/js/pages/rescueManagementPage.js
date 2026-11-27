import { rescueService } from "../services/rescueService.js";
import { supportAvailabilityService } from "../services/supportAvailabilityService.js";
import { supportAssignmentService } from "../services/supportAssignmentService.js";
import { confirmAction, showNotice } from "../components/systemDialog.js";
import { credibilityService } from "../services/credibilityService.js";

const HISTORY_PAGE_SIZE = 20;
const RESCUE_DETAIL_PAGE = new URL("../../pages/rescue/rescue-detail.html", import.meta.url);
const describe = (enabled) => enabled ? "Ready to help" : "Not receiving requests";

function openRescueDetail(item) {
  const rescueRequestId = String(item?.rescueRequestId || "").trim();
  if (!rescueRequestId) return;
  const url = new URL(RESCUE_DETAIL_PAGE);
  url.searchParams.set("rescueRequestId", rescueRequestId);
  window.location.assign(url.href);
}

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "Time unavailable" : new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium", timeStyle: "short",
  }).format(date);
}

function readable(value) {
  return String(value || "Unknown").replace(/([a-z])([A-Z])/g, "$1 $2").replaceAll("_", " ");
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

function assignmentRow(item, onRespond, canAccept = true, restrictionMessage = "") {
  const article = element("article", "rescue-item rescue-assignment");
  article.dataset.assignmentId = String(item.assignmentId || "");
  const heading = element("div", "rescue-item__heading");
  const copy = element("div");
  copy.append(
    element("p", "rescue-item__eyebrow", `Requested ${formatDate(item.assignedAt)}`),
    element("h3", "", item.requesterName || "Community member"),
    element("p", "", item.requestType === "RECOVERY_MISSION"
      ? "Probation recovery mission"
      : item.requestType === "REINFORCEMENT" ? "Reinforcement invitation" : "Dispatcher invitation"),
  );
  heading.append(copy, badge(item.status));
  article.append(
    heading,
    element("p", "rescue-item__message", item.requestType === "RECOVERY_MISSION"
      ? "Complete this Dispatcher-assigned mission to recover Support Points. Ready mode remains locked during probation."
      : "Review this request from the Dispatcher and choose whether you can help."),
  );
  const actions = element("div", "rescue-item__actions");
  const accept = element("button", "rescue-accept", "Accept");
  accept.type = "button";
  accept.disabled = !canAccept;
  if (!canAccept) accept.title = restrictionMessage;
  accept.dataset.assignmentResponse = "accept";
  accept.addEventListener("click", () => onRespond(item, true));
  const decline = element("button", "rescue-detail-action", "Decline");
  decline.type = "button";
  decline.dataset.assignmentResponse = "decline";
  decline.addEventListener("click", () => onRespond(item, false));
  actions.append(accept, decline);
  article.append(actions);
  return article;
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

function requestRow(item, onAccept, onAdditionalRequest, onViewDetail, actionState) {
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
    ["Location updated", formatDate(detail.locationCapturedAt)],
  ] : [
    ["Approximate distance", item.distanceBand || "Nearby"],
  ]));
  const actions = element("div", "rescue-item__actions");
  const accepted = Boolean(item.rescueRequestId);
  if (!accepted) {
    const button = element(
      "button",
      "rescue-accept",
      actionState?.busy ? "Accepting..." : "Accept support",
    );
    button.type = "button";
    button.disabled = actionState?.busy === true || actionState?.locked === true;
    if (actionState?.locked) button.title = actionState.message || "This action is locked.";
    button.setAttribute("aria-label", `Accept support for ${detail?.requesterName || "this SOS request"}`);
    button.addEventListener("click", () => onAccept(item));
    actions.append(button);
  } else {
    const detailButton = element("button", "rescue-detail-action", "View details");
    detailButton.type = "button";
    detailButton.addEventListener("click", () => onViewDetail(item));
    actions.append(detailButton);
  }
  const supportStatus = String(detail?.supportStatus || item.supportStatus || "").toLowerCase();
  const sosStatus = String(detail?.sosStatus || item.sosStatus || "").toLowerCase();
  const canRequestAdditional = accepted && detail &&
    ["accepted", "en_route", "arrived"].includes(supportStatus) &&
    ["pending", "active"].includes(sosStatus);
  if (canRequestAdditional) {
    const additional = element(
      "button",
      "rescue-additional",
      actionState?.additionalBusy ? "Sending request..." : "Additional Rescue Requests",
    );
    additional.type = "button";
    additional.disabled = actionState?.additionalBusy === true;
    additional.addEventListener("click", () => onAdditionalRequest(item));
    actions.append(additional);
  }
  if (actionState?.message) {
    const feedback = element("p", "rescue-item__action-feedback", actionState.message);
    feedback.dataset.tone = actionState.tone || "";
    feedback.setAttribute("role", actionState.tone === "error" ? "alert" : "status");
    actions.append(feedback);
  }
  article.append(actions);
  return article;
}

function createAdditionalRequestDialog() {
  const dialog = element("dialog", "rescue-additional-dialog");
  dialog.setAttribute("aria-labelledby", "rescueAdditionalTitle");
  const form = element("form", "rescue-additional-dialog__form");
  const title = element("h2", "", "Additional Rescue Requests");
  title.id = "rescueAdditionalTitle";
  const context = element("p", "rescue-additional-dialog__context");
  const reasonLabel = element("label", "rescue-additional-dialog__label", "Why is reinforcement needed?");
  const reason = document.createElement("textarea");
  reason.name = "reason";
  reason.required = true;
  reason.maxLength = 500;
  reason.rows = 4;
  reason.placeholder = "For example: moving an injured person safely";
  reasonLabel.append(reason);
  const countLabel = element("label", "rescue-additional-dialog__label", "Number of additional Supporters");
  const count = document.createElement("input");
  count.type = "number";
  count.name = "requestedSupporterCount";
  count.required = true;
  count.min = "1";
  count.max = "2";
  count.step = "1";
  count.value = "1";
  count.inputMode = "numeric";
  countLabel.append(count, element("small", "", "Enter 1 or 2"));
  const feedback = element("p", "rescue-additional-dialog__feedback");
  feedback.setAttribute("role", "alert");
  const actions = element("div", "rescue-additional-dialog__actions");
  const cancel = element("button", "rescue-additional-dialog__cancel", "Cancel");
  cancel.type = "button";
  const submit = element("button", "rescue-additional-dialog__submit", "Send request");
  submit.type = "submit";
  actions.append(cancel, submit);
  form.append(title, context, reasonLabel, countLabel, feedback, actions);
  dialog.append(form);
  document.body.append(dialog);
  return { dialog, form, context, reason, count, feedback, cancel, submit };
}

function additionalRequestMessage(result) {
  const recipients = [];
  const supporterCount = Number(result?.supporterRecipientCount) || 0;
  const dispatcherCount = Number(result?.dispatcherRecipientCount) || 0;
  if (supporterCount > 0) recipients.push(`${supporterCount} Supporter${supporterCount === 1 ? "" : "s"}`);
  if (dispatcherCount > 0) recipients.push(`${dispatcherCount} Dispatcher${dispatcherCount === 1 ? "" : "s"}`);
  return recipients.length
    ? `Additional request sent to ${recipients.join(" and ")}.`
    : "Additional request recorded, but no eligible recipient is currently available.";
}

function historyRow(item, onViewDetail) {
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
  const actions = element("div", "rescue-item__actions");
  const detailButton = element("button", "rescue-detail-action", "View details");
  detailButton.type = "button";
  detailButton.addEventListener("click", () => onViewDetail(item));
  actions.append(detailButton);
  article.append(actions);
  return article;
}

export async function mountRescueManagementPage(root, {
  availability = supportAvailabilityService,
  rescues = rescueService,
  assignments = supportAssignmentService,
} = {}) {
  const controls = {
    toggle: root.querySelector("[data-rescue-mode-toggle]"), title: root.querySelector("[data-rescue-mode-title]"),
    feedback: root.querySelector("[data-rescue-mode-feedback]"),
    requestList: root.querySelector("[data-rescue-requests-list]"), requestSummary: root.querySelector("[data-rescue-requests-summary]"),
    requestRefresh: root.querySelector("[data-rescue-requests-refresh]"), historyList: root.querySelector("[data-rescue-history-list]"),
    historySummary: root.querySelector("[data-rescue-history-summary]"), historyRefresh: root.querySelector("[data-rescue-history-refresh]"),
    historyMore: root.querySelector("[data-rescue-history-more]"),
    assignmentList: root.querySelector("[data-support-assignment-list]"),
    assignmentSummary: root.querySelector("[data-support-assignment-summary]"),
    assignmentRefresh: root.querySelector("[data-support-assignment-refresh]"),
  };
  if (Object.values(controls).some((control) => !control)) throw new Error("Rescue controls are unavailable.");
  const accessLink = element("a", "rescue-credibility-link", "View credibility access status");
  accessLink.href = "../profile/credibility_management.html?tab=access";
  accessLink.hidden = true;
  controls.feedback.after(accessLink);
  const additionalDialog = createAdditionalRequestDialog();

  let enabled = false, modeBusy = true, requestBusy = false, historyBusy = false, historyLoaded = false, disposed = false;
  let historyPage = 0, historyTotalPages = 0, historyTotalCount = 0, historyItems = [];
  let requestItems = [];
  const requestActions = new Map();
  let requestReloadPending = false;
  let additionalRequestItem = null, additionalRequestBusy = false;
  let assignmentItems = [], assignmentBusy = false, assignmentRefreshTimer;
  let availabilityAccess = null, acceptAccess = null, accessScore = null, accessLoaded = false;

  function accessMessage(decision) {
    if (!decision) return "Unable to verify credibility access. Check your connection and try again.";
    if (decision.requiredScore > Number(accessScore)) {
      return `Requires ${decision.requiredScore} credibility points. Current score: ${accessScore}.`;
    }
    return decision.message || "This feature is restricted by your current credibility level.";
  }

  async function loadCredibilityAccess() {
    try {
      const status = await credibilityService.getAccess();
      if (disposed) return;
      accessScore = status.score;
      availabilityAccess = status.features.find((item) => item.featureCode === "SUPPORTER_READY") ?? null;
      acceptAccess = status.features.find((item) => item.featureCode === "RESCUE_ACCEPT") ?? null;
      accessLoaded = true;
      renderMode(controls.feedback.textContent, controls.feedback.dataset.tone);
      renderAssignments();
      renderRequests(requestItems);
    } catch {
      accessLoaded = false;
      availabilityAccess = null;
      acceptAccess = null;
      renderMode(controls.feedback.textContent, controls.feedback.dataset.tone);
      renderAssignments();
      renderRequests(requestItems);
    }
  }

  function renderAssignments() {
    controls.assignmentList.replaceChildren();
    controls.assignmentSummary.textContent = assignmentItems.length === 1
      ? "1 request is waiting for your response."
      : `${assignmentItems.length} requests are waiting for your response.`;
    if (!assignmentItems.length) {
      controls.assignmentList.append(statePanel("No Dispatcher requests", "New requests assigned directly to you will appear here."));
    } else {
      assignmentItems.forEach((item) => controls.assignmentList.append(assignmentRow(
        item,
        respondToAssignment,
        accessLoaded && acceptAccess?.isAllowed === true,
        accessMessage(acceptAccess),
      )));
    }
  }

  async function loadAssignments({ silent = false } = {}) {
    if (assignmentBusy || disposed) return;
    assignmentBusy = true;
    controls.assignmentRefresh.disabled = true;
    if (!silent) controls.assignmentSummary.textContent = "Loading Dispatcher requests...";
    try {
      assignmentItems = await assignments.listPending();
      if (!disposed) renderAssignments();
    } catch (error) {
      if (!disposed && !silent) {
        controls.assignmentSummary.textContent = "Dispatcher requests could not be loaded.";
        controls.assignmentList.replaceChildren(statePanel("Could not load requests", error?.message || "Please try again.", loadAssignments));
      }
    } finally {
      assignmentBusy = false;
      if (!disposed) controls.assignmentRefresh.disabled = false;
    }
  }

  async function respondToAssignment(item, accept) {
    if (assignmentBusy || disposed) return;
    if (accept && (!accessLoaded || acceptAccess?.isAllowed !== true)) {
      window.alert(accessMessage(acceptAccess));
      return;
    }
    const action = accept ? "accept" : "decline";
    if (!await confirmAction({
      title: `${accept ? "Accept" : "Decline"} this support request?`,
      message: accept
        ? "You are confirming that you can respond and assist with this request."
        : "The dispatcher will be notified that you cannot take this request.",
      detail: accept ? "Your availability and response status will be updated immediately." : "You can continue receiving other eligible support requests.",
      confirmLabel: accept ? "Accept request" : "Decline request",
      tone: accept ? "success" : "warning",
    })) return;
    assignmentBusy = true;
    controls.assignmentList.querySelectorAll("button").forEach((button) => { button.disabled = true; });
    try {
      await assignments.respond(item.assignmentId, accept);
      if (disposed) return;
      assignmentItems = assignmentItems.filter((candidate) => candidate.assignmentId !== item.assignmentId);
      renderAssignments();
      await loadRequests({ silent: true });
      if (accept) await loadHistory();
    } catch (error) {
      if (!disposed) void showNotice({
        title: "Request not updated",
        message: error?.message || `Could not ${action} this request.`,
        tone: "danger",
      });
    } finally {
      assignmentBusy = false;
      if (!disposed) { controls.assignmentRefresh.disabled = false; renderAssignments(); }
    }
  }

  function scheduleAssignmentRefresh() {
    if (disposed) return;
    assignmentRefreshTimer = window.setTimeout(() => {
      void loadAssignments({ silent: true });
      scheduleAssignmentRefresh();
    }, 15000);
  }

  function renderMode(message = "", tone = "") {
    controls.toggle.checked = enabled;
    const locked = !enabled && (!accessLoaded || availabilityAccess?.isAllowed !== true);
    controls.toggle.disabled = modeBusy || locked;
    controls.toggle.title = locked ? accessMessage(availabilityAccess) : "";
    controls.title.textContent = modeBusy ? "Updating availability..." : describe(enabled);
    controls.feedback.textContent = locked ? accessMessage(availabilityAccess) : message;
    controls.feedback.dataset.tone = locked ? "error" : tone;
    accessLink.hidden = !locked;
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
        openAdditionalRequest,
        openRescueDetail,
        (!accessLoaded || acceptAccess?.isAllowed !== true) && !item.rescueRequestId
          ? {
              ...requestActions.get(item.sosRequestId),
              locked: true,
              tone: "error",
              message: accessMessage(acceptAccess),
            }
          : requestActions.get(item.sosRequestId),
      )));
    }
  }

  function openAdditionalRequest(item) {
    if (disposed || additionalRequestBusy || !item?.rescueRequestId) return;
    additionalRequestItem = item;
    additionalDialog.context.textContent = `Nearby eligible Supporters will be invited for ${item.detail?.requesterName || "this active rescue"}. A Dispatcher will be notified; assignment happens only after a Supporter accepts.`;
    additionalDialog.form.reset();
    additionalDialog.feedback.textContent = "";
    additionalDialog.dialog.showModal();
    additionalDialog.reason.focus();
  }

  async function submitAdditionalRequest(event) {
    event.preventDefault();
    const item = additionalRequestItem;
    if (!item?.rescueRequestId || additionalRequestBusy) return;
    const data = new FormData(additionalDialog.form);
    const reason = String(data.get("reason") || "");
    const requestedSupporterCount = Number(data.get("requestedSupporterCount"));
    additionalRequestBusy = true;
    additionalDialog.cancel.disabled = true;
    additionalDialog.submit.disabled = true;
    additionalDialog.feedback.textContent = "Sending additional rescue request...";
    requestActions.set(item.sosRequestId, {
      ...requestActions.get(item.sosRequestId),
      additionalBusy: true,
    });
    renderRequests(requestItems);
    try {
      const result = await rescues.createAdditionalRequest(
        item.rescueRequestId,
        reason,
        requestedSupporterCount,
      );
      if (disposed) return;
      requestActions.set(item.sosRequestId, {
        tone: "success",
        message: additionalRequestMessage(result),
        additionalBusy: false,
      });
      additionalDialog.dialog.close();
      additionalRequestItem = null;
      renderRequests(requestItems);
    } catch (error) {
      if (!disposed) {
        requestActions.set(item.sosRequestId, {
          tone: "error",
          message: error?.message || "Could not create the additional rescue request.",
          additionalBusy: false,
        });
        additionalDialog.feedback.textContent = error?.message || "Could not create the additional rescue request.";
        renderRequests(requestItems);
      }
    } finally {
      additionalRequestBusy = false;
      if (!disposed) {
        additionalDialog.cancel.disabled = false;
        additionalDialog.submit.disabled = false;
      }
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
    if (!accessLoaded || acceptAccess?.isAllowed !== true) {
      requestActions.set(item.sosRequestId, { tone: "error", message: accessMessage(acceptAccess) });
      renderRequests(requestItems);
      return;
    }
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
      openRescueDetail({ rescueRequestId: accepted.rescueRequestId });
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
    else historyItems.forEach((item) => controls.historyList.append(historyRow(item, openRescueDetail)));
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
      renderMode();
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
    if (type === "support_assignment") { void loadAssignments({ silent: true }); void loadRequests({ silent: true }); return; }
    if (!type || type.includes("sos") || type.includes("rescue") || type === "emergency") void loadRequests();
  }

  function realtimeStateRefresh() {
    void loadRequests({ silent: true });
    void loadAssignments({ silent: true });
    if (historyLoaded) void loadHistory();
  }
  function credibilityRefresh() { void loadCredibilityAccess(); }

  root.querySelectorAll("[data-rescue-tab]").forEach((tab) => tab.addEventListener("click", selectTab));
  controls.toggle.addEventListener("change", updateMode);
  controls.requestRefresh.addEventListener("click", loadRequests);
  controls.historyRefresh.addEventListener("click", () => loadHistory());
  controls.historyMore.addEventListener("click", () => loadHistory({ append: true }));
  controls.assignmentRefresh.addEventListener("click", loadAssignments);
  additionalDialog.form.addEventListener("submit", submitAdditionalRequest);
  additionalDialog.cancel.addEventListener("click", () => additionalDialog.dialog.close());
  additionalDialog.dialog.addEventListener("cancel", (event) => {
    if (additionalRequestBusy) event.preventDefault();
  });
  document.addEventListener("sos:notification-received", realtimeRefresh);
  document.addEventListener("sos:notification-sync", realtimeStateRefresh);
  document.addEventListener("sos:sos-updated", realtimeStateRefresh);
  document.addEventListener("sos:rescue-status-changed", realtimeStateRefresh);
  document.addEventListener("sos:credibility-changed", credibilityRefresh);

  renderMode();
  await loadCredibilityAccess();
  try {
    const profile = await availability.getProfile();
    if (disposed) return () => {};
    enabled = profile?.isAvailableForSupport === true;
    modeBusy = false;
    availability.initialize(profile, locationFailure);
      renderMode();
    await loadRequests();
  } catch (error) {
    if (!disposed) {
      modeBusy = false;
      renderMode(error?.message || "Could not load Rescue Mode.", "error");
      renderRequests([]);
    }
  }
  await loadAssignments();
  scheduleAssignmentRefresh();

  const dispose = () => {
    if (disposed) return;
    disposed = true;
    controls.toggle.removeEventListener("change", updateMode);
    controls.requestRefresh.removeEventListener("click", loadRequests);
    controls.assignmentRefresh.removeEventListener("click", loadAssignments);
    window.clearTimeout(assignmentRefreshTimer);
    additionalDialog.form.removeEventListener("submit", submitAdditionalRequest);
    additionalDialog.dialog.remove();
    accessLink.remove();
    document.removeEventListener("sos:notification-received", realtimeRefresh);
    document.removeEventListener("sos:notification-sync", realtimeStateRefresh);
    document.removeEventListener("sos:sos-updated", realtimeStateRefresh);
    document.removeEventListener("sos:rescue-status-changed", realtimeStateRefresh);
    document.removeEventListener("sos:credibility-changed", credibilityRefresh);
    availability.dispose?.();
  };
  window.addEventListener("pagehide", dispose, { once: true });
  document.addEventListener("sos:logout", dispose, { once: true });
  return dispose;
}
