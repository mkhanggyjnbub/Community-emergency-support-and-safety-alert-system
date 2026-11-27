import { sosService } from "../services/sosService.js";

const REFRESH_INTERVAL_MS = 15000;
const SUPPORT_WAIT_SECONDS = 60;
export function isOverdueWaitingSos(item, now = Date.now()) {
  return supportWaitState(
    item?.triggeredAt,
    item?.status,
    item?.acceptedSupporterCount,
    now,
  ).expired;
}
const ACTIVE_SUPPORT_STATUSES = new Set(["accepted", "en_route", "arrived", "reserved"]);
const OPEN_ADDITIONAL_RESCUE_STATUSES = new Set(["active", "pending"]);
const PROGRESS_STAGES = Object.freeze([
  ["SOS triggered", "triggered"],
  ["Supporter on the way", "on_the_way"],
  ["Assisting", "assisting"],
  ["Resolved", "resolved"],
]);

const STATUS_LABELS = Object.freeze({
  pending: "Waiting for support",
  active: "Support in progress",
  pending_confirmation: "Waiting for Customer confirmation",
  accepted: "On the way",
  en_route: "On the way",
  arrived: "Arrived",
  reserved: "Reserved",
  pending_review: "Pending review",
  resolved: "Resolved",
  closed: "Resolved",
  completed: "Completed",
  rejected: "Rejected",
  cancelled: "Cancelled",
});

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function safeImageUrl(value) {
  if (!value) return null;
  try {
    const url = new URL(String(value), window.location.href);
    return ["http:", "https:"].includes(url.protocol) ? url.href : null;
  } catch {
    return null;
  }
}

function initials(name) {
  const parts = String(name || "Supporter").trim().split(/\s+/).filter(Boolean);
  return parts.slice(0, 2).map((part) => part[0]).join("").toUpperCase() || "S";
}

function supporterAvatar(name, avatarUrl, className) {
  const frame = element("span", className);
  const fallback = element("span", "", initials(name));
  const source = safeImageUrl(avatarUrl);
  if (!source) {
    frame.append(fallback);
    return frame;
  }

  const image = document.createElement("img");
  image.src = source;
  image.alt = `${name || "Supporter"} profile photo`;
  image.loading = "lazy";
  image.addEventListener("error", () => frame.replaceChildren(fallback), { once: true });
  frame.append(image);
  return frame;
}

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "Not available" : new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

function formatRelativeTime(value) {
  const time = Date.parse(value);
  if (!Number.isFinite(time)) return "Time unavailable";
  const minutes = Math.max(0, Math.floor((Date.now() - time) / 60000));
  if (minutes < 1) return "Just now";
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.floor(minutes / 60);
  return hours < 24 ? `${hours} hr ago` : `${Math.floor(hours / 24)} day${hours < 48 ? "" : "s"} ago`;
}

export function supportWaitState(
  triggeredAt,
  status,
  acceptedSupporterCount = 0,
  now = Date.now(),
) {
  const triggeredAtMs = Date.parse(triggeredAt);
  const waiting = String(status || "").toLowerCase() === "pending"
    && Number(acceptedSupporterCount || 0) === 0;
  if (!waiting || !Number.isFinite(triggeredAtMs)) {
    return { visible: false, expired: false, remainingSeconds: 0 };
  }
  const elapsedMilliseconds = Math.max(0, now - triggeredAtMs);
  const responseWindowMilliseconds = SUPPORT_WAIT_SECONDS * 1000;
  const remainingSeconds = Math.max(
    0,
    Math.ceil((responseWindowMilliseconds - elapsedMilliseconds) / 1000),
  );
  return {
    visible: true,
    expired: elapsedMilliseconds > responseWindowMilliseconds,
    remainingSeconds,
  };
}

function warningIcon() {
  const namespace = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(namespace, "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add("sos-support-wait__icon");
  const path = document.createElementNS(namespace, "path");
  path.setAttribute("d", "M12 3 2.8 20h18.4L12 3Zm0 5.5v5.7m0 3.1v.2");
  svg.append(path);
  return svg;
}

function updateSupportWaitIndicator(output, now = Date.now()) {
  const state = supportWaitState(
    output.dataset.triggeredAt,
    output.dataset.sosStatus,
    output.dataset.acceptedSupporterCount,
    now,
  );
  if (state.expired && output.dataset.expired === "true") return;
  output.replaceChildren();
  output.removeAttribute("role");
  output.hidden = !state.visible;
  output.dataset.expired = String(state.expired);
  if (!state.visible) return;
  if (state.expired) {
    output.setAttribute("role", "status");
    output.append(warningIcon(), element("span", "", "No Supporter after 60 seconds"));
    return;
  }
  output.append(element(
    "span",
    "",
    `Waiting for Supporter · 00:${String(state.remainingSeconds).padStart(2, "0")}`,
  ));
}

function supportWaitIndicator(item, modifier = "") {
  const output = element("span", `sos-support-wait ${modifier}`.trim());
  output.dataset.supportWait = "";
  output.dataset.triggeredAt = String(item.triggeredAt || "");
  output.dataset.sosStatus = String(item.status || "");
  output.dataset.acceptedSupporterCount = String(item.acceptedSupporterCount || 0);
  updateSupportWaitIndicator(output);
  return output;
}

function updateSupportWaitIndicators(root) {
  const now = Date.now();
  root.querySelectorAll("[data-support-wait]")
    .forEach((output) => updateSupportWaitIndicator(output, now));
}

function statusLabel(value) {
  return STATUS_LABELS[String(value || "").toLowerCase()] || "Unknown";
}

function readableReason(value) {
  const labels = {
    support_incomplete: "Support is not complete",
    condition_worsened: "The situation became worse",
    supporter_left: "The Supporter left too early",
    other: "Other",
  };
  const normalized = String(value || "").trim();
  return labels[normalized] || normalized.replaceAll("_", " ") || "Not provided";
}

function statusTag(value) {
  const normalized = String(value || "unknown").toLowerCase();
  const tag = element("span", "sos-status-tag", statusLabel(normalized));
  tag.dataset.status = normalized;
  return tag;
}

function dangerTag(value) {
  const normalized = String(value || "unknown").toLowerCase();
  const tag = element("span", "sos-danger-tag", `${normalized === "unknown" ? "Unknown" : normalized} danger`);
  tag.dataset.level = normalized;
  return tag;
}

function availabilityTag(candidate) {
  if (candidate.isRecoveryCandidate) {
    const tag = element("span", "supporter-availability", "Probation recovery");
    tag.dataset.ready = "recovery";
    return tag;
  }
  const ready = candidate.isReadyToHelp;
  const tag = element("span", "supporter-availability", ready ? "Ready to help" : "Not ready");
  tag.dataset.ready = String(ready);
  return tag;
}

function presenceTag(candidate) {
  const tag = element("span", "supporter-presence", candidate.isOnline ? "Online" : "Offline");
  tag.dataset.online = String(candidate.isOnline);
  return tag;
}

function supporterCandidateRow(candidate, selected, onSelect) {
  const label = element("label", "supporter-candidate");
  label.dataset.available = String(candidate.canInvite);
  const input = document.createElement("input");
  input.type = "checkbox";
  input.name = "supporterCandidate";
  input.value = candidate.supporterUserId;
  input.checked = selected;
  input.disabled = !candidate.canInvite;
  input.addEventListener("change", () => onSelect(candidate.supporterUserId, input.checked));

  const identity = element("span", "supporter-candidate__identity");
  const avatar = supporterAvatar(candidate.fullName, candidate.avatarUrl, "supporter-candidate__avatar");
  const name = element("span", "supporter-candidate__name");
  name.append(
    element("strong", "", candidate.fullName || "Supporter"),
    element("small", "", candidate.phoneNumber || "No phone number"),
    element("small", "", candidate.address || "Area not provided"),
  );
  identity.append(avatar, name);

  const status = element("span", "supporter-candidate__status");
  status.append(presenceTag(candidate), availabilityTag(candidate));
  if (candidate.isBusy) status.append(element("span", "supporter-candidate__note", "Busy"));
  else if (candidate.isAssignedToThisSos) status.append(element("span", "supporter-candidate__note", "Assigned"));
  else if (candidate.isAlreadyInvited) status.append(element("span", "supporter-candidate__note", "Invited"));
  else if (candidate.distanceKm != null) status.append(element("span", "supporter-candidate__distance", `${Number(candidate.distanceKm).toFixed(2)} km away`));
  if (candidate.unavailableReason) status.append(element("small", "", candidate.unavailableReason));

  label.append(input, identity, status);
  return label;
}

function mapLink(latitude, longitude, label = "Open internal map", destinationLabel = "SOS location") {
  const link = element("a", "sos-map-link", label);
  const params = new URLSearchParams({
    directionsLat: String(latitude),
    directionsLng: String(longitude),
    directionsLabel: destinationLabel,
    directionsAutoStart: "true",
  });
  link.href = `/pages/map/map.html?${params.toString()}`;
  return link;
}

function statePanel(title, message, retry) {
  const panel = element("div", "sos-state");
  panel.append(element("h3", "", title), element("p", "", message));
  if (retry) {
    const button = element("button", "sos-state__retry", "Try again");
    button.type = "button";
    button.addEventListener("click", retry);
    panel.append(button);
  }
  return panel;
}

function requestButton(item, selected, onSelect) {
  const button = element("button", "sos-request-row");
  button.type = "button";
  button.dataset.selected = selected ? "true" : "false";
  button.dataset.sosRequestId = item.sosRequestId;
  button.setAttribute("aria-pressed", String(selected));
  const top = element("span", "sos-request-row__top");
  top.append(element("strong", "", item.requesterName || "Community member"), statusTag(item.status));
  const meta = element("span", "sos-request-row__meta");
  meta.append(
    element("span", "", formatDate(item.triggeredAt)),
    element("span", "", `${Number(item.acceptedSupporterCount || 0)} Supporter${Number(item.acceptedSupporterCount || 0) === 1 ? "" : "s"}`),
  );
  const signals = element("span", "sos-request-row__signals");
  signals.append(dangerTag(item.dangerLevel), element("span", "", formatRelativeTime(item.triggeredAt)));
  button.append(
    top,
    meta,
    supportWaitIndicator(item, "sos-support-wait--list"),
    progressBar(item.progressStage, "sos-request-progress"),
    signals,
  );
  button.addEventListener("click", () => onSelect(item.sosRequestId));
  return button;
}

function progressBar(stage, className) {
  const normalized = String(stage || "triggered").toLowerCase();
  const current = Math.max(0, PROGRESS_STAGES.findIndex(([, value]) => value === normalized));
  const progress = element("ol", className);
  PROGRESS_STAGES.forEach(([label], index) => {
    const item = element("li", "", label);
    item.dataset.state = index < current ? "done" : index === current ? "current" : "pending";
    progress.append(item);
  });
  return progress;
}

function supporterProgressStage(status) {
  const normalized = String(status || "").toLowerCase();
  if (normalized === "completed") return "resolved";
  if (["arrived", "reserved", "pending_review"].includes(normalized)) return "assisting";
  if (["accepted", "en_route"].includes(normalized)) return "on_the_way";
  return "triggered";
}

function completionConfirmationPanel(confirmation) {
  if (!confirmation) return null;
  const status = String(confirmation.status || "").toLowerCase();
  if (!["pending", "continued"].includes(status)) return null;
  const panel = element("section", "sos-completion-confirmation");
  if (status === "pending") {
    const remainingSeconds = Math.max(0, Math.ceil(
      (Date.parse(confirmation.expiresAt) - Date.now()) / 1000,
    ));
    const minutes = String(Math.floor(remainingSeconds / 60)).padStart(2, "0");
    const seconds = String(remainingSeconds % 60).padStart(2, "0");
    panel.append(
      element("h3", "", "Waiting for Customer confirmation"),
      element("p", "", `The Supporter submitted completion evidence. Server deadline remaining: ${minutes}:${seconds}.`),
    );
    return panel;
  }

  panel.append(
    element("h3", "", "Customer requested continued support"),
    element("p", "", `Reason: ${readableReason(confirmation.continueReason)}`),
  );
  if (confirmation.continueDescription) {
    panel.append(element("p", "", confirmation.continueDescription));
  }
  const evidenceUrl = safeImageUrl(confirmation.continueEvidenceUrl);
  if (evidenceUrl) {
    const evidence = document.createElement("a");
    evidence.className = "sos-completion-confirmation__evidence";
    evidence.href = evidenceUrl;
    evidence.target = "_blank";
    evidence.rel = "noopener noreferrer";
    evidence.textContent = "View Customer evidence";
    panel.append(evidence);
  }
  return panel;
}

function fact(label, value) {
  const item = element("div", "sos-tracking__fact");
  item.append(element("dt", "", label), element("dd", "", value));
  return item;
}

function supporterRow(supporter) {
  const row = element("article", "sos-supporter-row");
  const heading = element("header", "sos-supporter-row__heading");
  const identity = element("div", "sos-supporter-row__identity");
  const identityText = element("div", "sos-supporter-row__identity-text");
  const supporterName = supporter.supporterName || "Supporter";
  const phoneNumber = String(supporter.supporterPhoneNumber || "").trim();
  identityText.append(element("h3", "", supporterName));
  if (phoneNumber) {
    const phone = element("a", "sos-supporter-row__phone", phoneNumber);
    phone.href = `tel:${phoneNumber.replace(/[^\d+]/g, "")}`;
    phone.setAttribute("aria-label", `Call ${supporterName} at ${phoneNumber}`);
    identityText.append(phone);
  } else {
    identityText.append(element("span", "sos-supporter-row__phone sos-supporter-row__phone--missing", "No phone number"));
  }
  identity.append(
    supporterAvatar(supporterName, supporter.supporterAvatarUrl, "sos-supporter-row__avatar"),
    identityText,
  );
  heading.append(identity, statusTag(supporter.status));
  const progress = progressBar(
    supporterProgressStage(supporter.status),
    "sos-supporter-progress",
  );
  progress.setAttribute(
    "aria-label",
    `${supporterName} progress`,
  );
  const timeline = element("dl", "sos-supporter-row__timeline");
  timeline.append(fact("Assigned", formatDate(supporter.assignedAt)));
  if (supporter.respondedAt) timeline.append(fact("Responded", formatDate(supporter.respondedAt)));
  if (supporter.completionSubmittedAt) timeline.append(fact("Evidence sent", formatDate(supporter.completionSubmittedAt)));
  if (supporter.completedAt) timeline.append(fact("Completed", formatDate(supporter.completedAt)));
  if (supporter.reviewedAt) timeline.append(fact("Reviewed", formatDate(supporter.reviewedAt)));
  row.append(heading, progress, timeline);

  if (ACTIVE_SUPPORT_STATUSES.has(String(supporter.status).toLowerCase()) &&
    Number.isFinite(supporter.latitude) && Number.isFinite(supporter.longitude)) {
    const location = element("div", "sos-supporter-row__location");
    location.append(
      element("span", "", `Latest location · ${formatDate(supporter.locationCapturedAt)}`),
      mapLink(
        supporter.latitude,
        supporter.longitude,
        "View Supporter on map",
        supporterName,
      ),
    );
    row.append(location);
  }
  return row;
}

function supporterGroup(title, detail, supporters, emptyMessage) {
  const group = element("section", "sos-supporter-group");
  const heading = element("header", "sos-supporter-group__heading");
  heading.append(
    element("h4", "", title),
    element("span", "", detail),
  );
  const rows = element("div", "sos-tracking__supporter-list");
  if (supporters.length) supporters.forEach((item) => rows.append(supporterRow(item)));
  else rows.append(element("p", "sos-supporter-group__empty", emptyMessage));
  group.append(heading, rows);
  return group;
}

export function activeAdditionalRescueRequests(tracking, now = Date.now()) {
  const requests = Array.isArray(tracking?.additionalRescueRequests)
    ? tracking.additionalRescueRequests
    : [];
  return requests.filter((request) => {
    const status = String(request?.status || "").toLowerCase();
    const requested = Number(request?.requestedSupporterCount || 0);
    const accepted = Number(request?.acceptedSupporterCount || 0);
    const expiresAt = Date.parse(request?.expiresAt);
    return OPEN_ADDITIONAL_RESCUE_STATUSES.has(status)
      && accepted < requested
      && (!Number.isFinite(expiresAt) || expiresAt > now);
  });
}

function additionalRescueAlert(tracking, onCoordinate) {
  const requests = activeAdditionalRescueRequests(tracking);
  if (!requests.length) return null;

  const remaining = requests.reduce((total, request) => total + Math.max(
    0,
    Number(request.requestedSupporterCount || 0) - Number(request.acceptedSupporterCount || 0),
  ), 0);
  const alert = element("section", "sos-additional-request-alert");
  alert.dataset.additionalRequestAlert = "";
  alert.setAttribute("role", "status");
  const marker = element("span", "sos-additional-request-alert__marker");
  marker.setAttribute("aria-hidden", "true");
  const copy = element("div", "sos-additional-request-alert__copy");
  copy.append(
    element("h3", "", "Additional Supporters requested"),
    element(
      "p",
      "",
      `${requests.length} active request${requests.length === 1 ? "" : "s"} · ${remaining} more Supporter${remaining === 1 ? "" : "s"} needed.`,
    ),
  );
  const action = element("button", "sos-additional-request-alert__action", "View Additional Rescue Request");
  action.type = "button";
  action.addEventListener("click", () => onCoordinate(action, requests));
  alert.append(marker, copy, action);
  return alert;
}

function renderTracking(detailRoot, tracking, onChooseSupporter, onCoordinateAdditionalRequest) {
  const terminal = ["resolved", "completed", "closed", "cancelled"]
    .includes(String(tracking.status || "").toLowerCase());
  const header = element("header", "sos-tracking__heading");
  const titleGroup = element("div", "");
  const title = element("h2", "", tracking.requesterName);
  title.id = "trackingTitle";
  titleGroup.append(title, element("p", "", tracking.message || "No SOS message provided."));
  const headerMeta = element("div", "sos-tracking__heading-meta");
  headerMeta.append(
    statusTag(tracking.status),
    dangerTag(tracking.dangerLevel),
    element("span", "sos-tracking__relative-time", formatRelativeTime(tracking.triggeredAt)),
  );
  header.append(titleGroup, headerMeta);

  const location = element("section", "sos-tracking__location");
  const locationTitle = element("div", "sos-tracking__location-title");
  locationTitle.append(
    element("h3", "", "Requester location"),
    element("p", "", `${terminal ? "Last SOS location" : "Live SOS location"} · updated ${formatDate(tracking.locationCapturedAt)}`),
  );
  location.append(
    locationTitle,
    mapLink(
      tracking.latitude,
      tracking.longitude,
      "Open route on internal map",
      `${tracking.requesterName || "Requester"} SOS location`,
    ),
  );

  const facts = element("dl", "sos-tracking__facts");
  facts.append(
    fact("Triggered", formatDate(tracking.triggeredAt)),
    fact("Danger level", String(tracking.dangerLevel || "unknown")),
    fact("Supporters", String(tracking.acceptedSupporterCount || 0)),
  );
  if (tracking.requesterPhoneNumber) {
    const phone = element("a", "sos-tracking__phone", tracking.requesterPhoneNumber);
    phone.href = `tel:${tracking.requesterPhoneNumber}`;
    const phoneFact = element("div", "sos-tracking__fact");
    phoneFact.append(element("dt", "", "Phone"), element("dd", ""));
    phoneFact.querySelector("dd").append(phone);
    facts.append(phoneFact);
  }

  const supportSection = element("section", "sos-tracking__supporters");
  const supportHeading = element("header", "");
  const supportActions = element("div", "sos-tracking__support-actions");
  const chooseButton = element("button", "sos-choose-supporter", "Choose Supporter");
  chooseButton.type = "button";
  chooseButton.addEventListener("click", (event) => onChooseSupporter(event.currentTarget));
  supportActions.append(element("span", "", `${Number(tracking.acceptedSupporterCount || 0)} assigned`));
  if (!terminal) supportActions.append(chooseButton);
  supportHeading.append(
    element("h3", "", "Supporter progress"),
    supportActions,
  );
  supportSection.append(supportHeading);

  const supporters = tracking.supporters || [];
  if (supporters.length) {
    supportSection.append(supporterGroup(
      "Assigned Supporters",
      `${supporters.length} assigned`,
      supporters,
      "No Supporter assigned.",
    ));
  }
  if (!supporters.length) {
    const empty = element("div", "sos-empty-assignment");
    empty.append(
      supportWaitIndicator(tracking, "sos-support-wait--detail"),
      element("strong", "", "No Supporter assigned"),
      element("p", "", "Nearby eligible Supporters have been invited automatically. The system is waiting for one to accept."),
    );
    supportSection.append(empty);
  }

  const confirmationPanel = completionConfirmationPanel(tracking.completionConfirmation);
  const additionalAlert = additionalRescueAlert(tracking, onCoordinateAdditionalRequest);
  detailRoot.replaceChildren(
    header,
    location,
    facts,
    ...(additionalAlert ? [additionalAlert] : []),
    ...(confirmationPanel ? [confirmationPanel] : []),
    supportSection,
  );
}

export function mountSosMonitoringPage(root, services = sosService) {
  const list = root.querySelector("[data-sos-list]");
  const detail = root.querySelector("[data-sos-detail]");
  const summary = root.querySelector("[data-sos-summary]");
  const count = root.querySelector("[data-sos-count]");
  const refresh = root.querySelector("[data-sos-refresh]");
  const supporterPicker = root.querySelector("[data-supporter-picker]");
  const supporterPickerForm = root.querySelector("[data-supporter-picker-form]");
  const supporterPickerList = root.querySelector("[data-supporter-picker-list]");
  const supporterPickerStatus = root.querySelector("[data-supporter-picker-status]");
  const supporterPickerTitle = root.querySelector("[data-supporter-picker-title]");
  const supporterPickerDescription = root.querySelector("[data-supporter-picker-description]");
  const additionalRequestContext = root.querySelector("[data-additional-request-context]");
  const supporterSearch = root.querySelector("[data-supporter-search]");
  const supporterAreaFilter = root.querySelector("[data-supporter-area-filter]");
  const supporterFilter = root.querySelector("[data-supporter-filter]");
  const supporterSubmit = root.querySelector("[data-supporter-picker-submit]");
  const metrics = {
    total: root.querySelector("[data-sos-total]"),
    waiting: root.querySelector("[data-sos-waiting]"),
    progress: root.querySelector("[data-sos-progress]"),
    supporters: root.querySelector("[data-sos-supporters]"),
  };
  const filterButtons = [...root.querySelectorAll("[data-sos-filter]")];
  let requests = [];
  let linkedId = new URLSearchParams(window.location.search).get("id")
    || new URLSearchParams(window.location.hash.slice(1)).get("id");
  let selectedId = linkedId;
  let activeFilter = "waiting";
  let disposed = false;
  let listGeneration = 0;
  let detailGeneration = 0;
  let supporterCandidates = [];
  const selectedSupporterIds = new Set();
  let pickerTrigger = null;
  let supporterGeneration = 0;
  let invitationPending = false;

  const renderAdditionalRequestContext = (additionalRequests) => {
    additionalRequestContext.replaceChildren();
    additionalRequestContext.hidden = !additionalRequests.length;
    if (!additionalRequests.length) return;

    const remaining = additionalRequests.reduce((total, request) => total + Math.max(
      0,
      Number(request.requestedSupporterCount || 0) - Number(request.acceptedSupporterCount || 0),
    ), 0);
    const summary = element("header", "supporter-picker__context-summary");
    summary.append(
      element("span", "", "Additional rescue request"),
      element("strong", "", `${remaining} more Supporter${remaining === 1 ? "" : "s"} needed`),
    );
    additionalRequestContext.append(summary);

    additionalRequests.forEach((request) => {
      const item = element("article", "supporter-picker__request");
      const heading = element("div", "supporter-picker__request-heading");
      heading.append(
        element("strong", "", request.requestingSupporterName || "Assigned Supporter"),
        element("span", "", `Requested ${formatDate(request.createdAt)}`),
      );
      const reason = element("p", "supporter-picker__request-reason", request.reason || "No reason provided.");
      const facts = element("dl", "supporter-picker__request-facts");
      [
        ["Requested", String(Number(request.requestedSupporterCount || 0))],
        ["Accepted", String(Number(request.acceptedSupporterCount || 0))],
        ["Danger level", String(request.dangerLevel || "unknown")],
        ["Expires", formatDate(request.expiresAt)],
      ].forEach(([label, value]) => facts.append(fact(label, value)));
      item.append(heading, reason, facts);
      additionalRequestContext.append(item);
    });
  };

  const inFilter = (item, filter) => {
    if (filter === "waiting") return String(item.status).toLowerCase() === "pending";
    if (filter === "progress") {
      return ["active", "pending_confirmation"].includes(String(item.status).toLowerCase());
    }
    if (filter === "resolved") {
      return ["resolved", "completed", "closed", "cancelled"].includes(String(item.status).toLowerCase());
    }
    return false;
  };

  const updateSummary = () => {
    const waiting = requests.filter((item) => inFilter(item, "waiting")).length;
    const progress = requests.filter((item) => inFilter(item, "progress")).length;
    const resolved = requests.filter((item) => inFilter(item, "resolved")).length;
    const supporters = requests
      .filter((item) => inFilter(item, "waiting") || inFilter(item, "progress"))
      .reduce((total, item) => total + Number(item.acceptedSupporterCount || 0), 0);
    metrics.total.textContent = String(waiting + progress);
    metrics.waiting.textContent = String(waiting);
    metrics.progress.textContent = String(progress);
    metrics.supporters.textContent = String(supporters);
    const counts = { waiting, progress, resolved };
    filterButtons.forEach((button) => {
      button.setAttribute("aria-pressed", String(button.dataset.sosFilter === activeFilter));
      const output = button.querySelector("[data-filter-count]");
      if (output) output.textContent = String(counts[button.dataset.sosFilter] || 0);
    });
  };

  const updateWaitingAlerts = () => {
    const now = Date.now();
    const overdueIds = new Set(requests.filter(item => isOverdueWaitingSos(item, now)).map(item => item.sosRequestId));
    filterButtons.forEach(button => {
      if (button.dataset.sosFilter !== "waiting") return;
      button.dataset.overdue = String(overdueIds.size > 0);
      button.title = overdueIds.size ? `${overdueIds.size} SOS requests have waited over 60 seconds without a Supporter. Coordination needed.` : "Waiting for support";
    });
    list.querySelectorAll(".sos-request-row").forEach(row => {
      const overdue = overdueIds.has(row.dataset.sosRequestId);
      row.dataset.overdue = String(overdue);
      const badge = row.querySelector(".sos-status-tag");
      if (badge) {
        badge.dataset.overdue = String(overdue);
        badge.title = overdue ? "Waiting over 60 seconds without a Supporter. Coordination needed." : "";
        badge.setAttribute("aria-label", overdue ? "Waiting for support. Over 60 seconds; coordination needed." : badge.textContent);
      }
    });
  };

  const renderList = () => {
    list.replaceChildren();
    const visible = requests.filter((item) => inFilter(item, activeFilter));
    count.textContent = String(visible.length);
    updateSummary();
    updateWaitingAlerts();
    const filterLabel = activeFilter === "waiting" ? "waiting" : activeFilter === "progress" ? "in progress" : "resolved";
    summary.textContent = `${visible.length} ${filterLabel} SOS request${visible.length === 1 ? "" : "s"}. Locations refresh every 15 seconds.`;
    if (!visible.length) {
      list.append(statePanel("No matching requests", "Choose another filter to view rescue requests."));
      return;
    }
    visible.forEach((item) => list.append(requestButton(item, item.sosRequestId === selectedId, selectRequest)));
    updateWaitingAlerts();
  };

  const candidateMatchesFilter = (candidate) => {
    const query = supporterSearch.value.trim().toLowerCase();
    const filter = supporterFilter.value;
    const text = `${candidate.fullName || ""} ${candidate.phoneNumber || ""}`.toLowerCase();
    if (query && !text.includes(query)) return false;
    if (supporterAreaFilter.value !== "all" &&
      supporterAreaFilter.value !== candidateAreaKey(candidate)) return false;
    if (filter === "ready") return candidate.isReadyToHelp;
    if (filter === "not-ready") return !candidate.isReadyToHelp;
    if (filter === "recovery") return candidate.isRecoveryCandidate;
    if (filter === "busy") return candidate.isBusy;
    return true;
  };

  function candidateAreaKey(candidate) {
    if (!candidate.provinceCode && !candidate.communeCode) return "unknown";
    return `${candidate.provinceCode || ""}:${candidate.communeCode || ""}`;
  }

  const populateAreaFilter = () => {
    const selected = supporterAreaFilter.value;
    const areas = new Map();
    supporterCandidates.forEach((candidate) => {
      const key = candidateAreaKey(candidate);
      if (!areas.has(key)) areas.set(key, candidate.address || "Area not provided");
    });
    supporterAreaFilter.replaceChildren(new Option("All areas", "all"));
    [...areas.entries()]
      .sort((left, right) => left[1].localeCompare(right[1], "vi"))
      .forEach(([value, label]) => supporterAreaFilter.append(new Option(label, value)));
    supporterAreaFilter.value = areas.has(selected) ? selected : "all";
  };

  const renderSupporterCandidates = () => {
    supporterPickerList.replaceChildren();
    const visible = supporterCandidates.filter(candidateMatchesFilter);
    if (!visible.length) {
      supporterPickerList.append(statePanel(
        "No matching Supporters",
        supporterCandidates.length
          ? "Change the search or availability filter."
          : "No Supporter accounts are available.",
      ));
    } else {
      visible.forEach((candidate) => supporterPickerList.append(supporterCandidateRow(
        candidate,
        selectedSupporterIds.has(candidate.supporterUserId),
        (id, checked) => {
          if (checked) selectedSupporterIds.add(id); else selectedSupporterIds.delete(id);
          supporterSubmit.disabled = invitationPending || !selectedSupporterIds.size;
        },
      )));
    }
    const readyCount = supporterCandidates.filter((candidate) => candidate.canInvite).length;
    supporterPickerStatus.textContent = supporterCandidates.length
      ? `${supporterCandidates.length} Supporter${supporterCandidates.length === 1 ? "" : "s"} · ${readyCount} available to invite`
      : "";
    supporterSubmit.disabled = invitationPending || !selectedSupporterIds.size;
  };

  const loadSupporterCandidates = async () => {
    const generation = ++supporterGeneration;
    selectedSupporterIds.clear();
    supporterSubmit.disabled = true;
    supporterPickerStatus.textContent = "Loading all Supporters...";
    supporterPickerList.replaceChildren(statePanel("Loading Supporters", "Checking Ready to help and current rescue status."));
    try {
      const result = await services.listSupporterCandidates(selectedId);
      if (disposed || generation !== supporterGeneration || !supporterPicker.open) return;
      supporterCandidates = result;
      populateAreaFilter();
      renderSupporterCandidates();
    } catch (error) {
      if (disposed || generation !== supporterGeneration || !supporterPicker.open) return;
      supporterPickerStatus.textContent = "Could not load Supporters.";
      supporterPickerList.replaceChildren(statePanel(
        "Supporter list unavailable",
        error?.message || "Try again in a moment.",
        () => void loadSupporterCandidates(),
      ));
    }
  };

  function openSupporterPicker(trigger, additionalRequests = []) {
    if (!selectedId || invitationPending) return;
    pickerTrigger = trigger;
    supporterPickerTitle.textContent = additionalRequests.length
      ? "Coordinate Additional Rescue Request"
      : "Choose Supporters";
    supporterPickerDescription.textContent = additionalRequests.length
      ? "Review the reinforcement request, then select available Supporters to invite for this SOS."
      : "Select multiple Supporters to invite. Invitations may exceed available places; the first to accept fills each place. All Supporters are shown. Active Supporters must be Ready and not busy. Probation Supporters can only receive a Dispatcher-controlled recovery mission.";
    supporterSubmit.textContent = additionalRequests.length
      ? "Invite selected Supporters"
      : "Send invitations";
    renderAdditionalRequestContext(additionalRequests);
    supporterSearch.value = "";
    supporterAreaFilter.value = "all";
    supporterFilter.value = "all";
    supporterPicker.showModal();
    void loadSupporterCandidates();
  }

  const closeSupporterPicker = () => {
    supporterGeneration++;
    supporterPicker.close();
    if (pickerTrigger?.isConnected) pickerTrigger.focus();
  };

  const loadDetail = async ({ quiet = false } = {}) => {
    if (!selectedId || disposed) return;
    const generation = ++detailGeneration;
    if (!quiet) detail.replaceChildren(statePanel("Loading tracking", "Retrieving the latest requester and Supporter locations."));
    try {
      const tracking = await services.getTracking(selectedId);
      if (disposed || generation !== detailGeneration) return;
      renderTracking(detail, tracking, openSupporterPicker, (trigger, requests) => {
        openSupporterPicker(trigger, requests);
      });
    } catch (error) {
      if (disposed || generation !== detailGeneration) return;
      if (error?.status === 404) {
        selectedId = null;
        renderList();
        detail.replaceChildren(statePanel("SOS request unavailable", "The request may have closed or no longer exists."));
      } else {
        detail.replaceChildren(statePanel("Could not load tracking", error?.message || "Try again in a moment.", () => void loadDetail()));
      }
    }
  };

  function selectRequest(id) {
    linkedId = null;
    selectedId = id;
    const url = new URL(window.location.href);
    url.searchParams.set("id", id);
    url.hash = "";
    window.history.replaceState({}, "", url);
    renderList();
    void loadDetail();
  }

  filterButtons.forEach((button) => {
    button.addEventListener("click", () => {
      linkedId = null;
      activeFilter = button.dataset.sosFilter || "waiting";
      const visible = requests.filter((item) => inFilter(item, activeFilter));
      if (!visible.some((item) => item.sosRequestId === selectedId)) {
        selectedId = visible[0]?.sosRequestId || null;
      }
      renderList();
      if (selectedId) void loadDetail();
      else detail.replaceChildren(statePanel("No request selected", "No rescue request matches this filter."));
    });
  });

  root.querySelectorAll("[data-supporter-picker-close]").forEach((button) => {
    button.addEventListener("click", closeSupporterPicker);
  });
  supporterPicker.addEventListener("cancel", (event) => {
    event.preventDefault();
    closeSupporterPicker();
  });
  supporterSearch.addEventListener("input", renderSupporterCandidates);
  supporterAreaFilter.addEventListener("change", renderSupporterCandidates);
  supporterFilter.addEventListener("change", renderSupporterCandidates);
  supporterPickerForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!selectedId || !selectedSupporterIds.size || invitationPending) return;
    invitationPending = true;
    supporterSubmit.disabled = true;
    supporterPickerStatus.textContent = "Sending invitation...";
    try {
      const ids = [...selectedSupporterIds];
      const results = await Promise.allSettled(ids.map(id => services.inviteSupporter(selectedId, id)));
      const succeeded = new Set(ids.filter((id, index) => results[index].status === "fulfilled"));
      supporterCandidates = supporterCandidates.map(candidate => succeeded.has(candidate.supporterUserId)
        ? { ...candidate, canInvite: false, isAlreadyInvited: true, unavailableReason: "Invitation already sent" } : candidate);
      succeeded.forEach(id => selectedSupporterIds.delete(id));
      renderSupporterCandidates();
      const failed = results.filter(result => result.status === "rejected");
      const invitationSummary = `${succeeded.size} invitation(s) saved or already pending. Accept confirms the rescue.` +
        (failed.length ? ` ${failed.length} failed: ${failed[0].reason?.message || "Please retry."}` : "");
      await loadSupporterCandidates();
      supporterPickerStatus.textContent = invitationSummary;
      void loadDetail({ quiet: true });
    } catch (error) {
      supporterPickerStatus.textContent = error?.message || "Could not send the invitation.";
      if ([403, 409].includes(error?.status)) void loadSupporterCandidates();
    } finally {
      invitationPending = false;
      supporterSubmit.disabled = !selectedSupporterIds.size;
    }
  });

  const load = async ({ quiet = false } = {}) => {
    const generation = ++listGeneration;
    if (!quiet) {
      root.setAttribute("aria-busy", "true");
      refresh.disabled = true;
      list.replaceChildren(statePanel("Loading active requests", "Checking the current SOS queue."));
    }
    try {
      const result = await services.listMonitoringRequests();
      if (disposed || generation !== listGeneration) return;
      requests = result;
      if (linkedId) {
        selectedId = linkedId;
        const linkedRequest = requests.find(item => item.sosRequestId === linkedId);
        if (linkedRequest) {
          activeFilter = ["waiting", "progress", "resolved"].find(filter => inFilter(linkedRequest, filter)) ?? activeFilter;
        }
      } else {
        const visible = requests.filter((item) => inFilter(item, activeFilter));
        if (!visible.some((item) => item.sosRequestId === selectedId))
          selectedId = visible[0]?.sosRequestId || null;
      }
      renderList();
      if (selectedId) await loadDetail({ quiet });
      else detail.replaceChildren(statePanel("No request selected", "Tracking details will appear when an SOS request becomes active."));
    } catch (error) {
      if (disposed || generation !== listGeneration) return;
      summary.textContent = "Rescue request details are temporarily unavailable.";
      list.replaceChildren(statePanel("Could not load SOS requests", error?.message || "Try again in a moment.", () => void load()));
    } finally {
      if (!disposed && generation === listGeneration) {
        root.setAttribute("aria-busy", "false");
        refresh.disabled = false;
      }
    }
  };

  const synchronize = () => void load({ quiet: true });
  refresh.addEventListener("click", () => void load());
  document.addEventListener("sos:sos-updated", synchronize);
  document.addEventListener("sos:rescue-status-changed", synchronize);
  document.addEventListener("sos:location-updated", synchronize);
  document.addEventListener("sos:notification-sync", synchronize);
  const timer = window.setInterval(synchronize, REFRESH_INTERVAL_MS);
  const waitingAlertTimer = window.setInterval(() => {
    updateSupportWaitIndicators(root);
    updateWaitingAlerts();
  }, 1000);
  const dispose = () => {
    disposed = true;
    window.clearInterval(timer);
    window.clearInterval(waitingAlertTimer);
    document.removeEventListener("sos:sos-updated", synchronize);
    document.removeEventListener("sos:rescue-status-changed", synchronize);
    document.removeEventListener("sos:location-updated", synchronize);
    document.removeEventListener("sos:notification-sync", synchronize);
    if (supporterPicker.open) supporterPicker.close();
  };
  window.addEventListener("pagehide", dispose, { once: true });
  document.addEventListener("sos:logout", dispose, { once: true });
  void load();
  return { dispose, refresh: load };
}
