import { sosService } from "../services/sosService.js";

const REFRESH_INTERVAL_MS = 15000;
const ACTIVE_SUPPORT_STATUSES = new Set(["accepted", "en_route", "arrived"]);

const STATUS_LABELS = Object.freeze({
  pending: "Waiting for support",
  active: "Support in progress",
  accepted: "Accepted",
  en_route: "En route",
  arrived: "Arrived",
  pending_review: "Pending review",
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

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "Not available" : new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

function statusLabel(value) {
  return STATUS_LABELS[String(value || "").toLowerCase()] || "Unknown";
}

function statusTag(value) {
  const normalized = String(value || "unknown").toLowerCase();
  const tag = element("span", "sos-status-tag", statusLabel(normalized));
  tag.dataset.status = normalized;
  return tag;
}

function mapLink(latitude, longitude, label = "Open location in maps") {
  const link = element("a", "sos-map-link", label);
  link.href = `https://www.google.com/maps?q=${encodeURIComponent(`${latitude},${longitude}`)}`;
  link.target = "_blank";
  link.rel = "noopener noreferrer";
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
  button.setAttribute("aria-pressed", String(selected));
  const top = element("span", "sos-request-row__top");
  top.append(element("strong", "", item.requesterName || "Community member"), statusTag(item.status));
  const meta = element("span", "sos-request-row__meta");
  meta.append(
    element("span", "", formatDate(item.triggeredAt)),
    element("span", "", `${Number(item.acceptedSupporterCount || 0)} Supporter${Number(item.acceptedSupporterCount || 0) === 1 ? "" : "s"}`),
  );
  const location = element("span", "sos-request-row__location", `${Number(item.latitude).toFixed(5)}, ${Number(item.longitude).toFixed(5)}`);
  button.append(top, meta, location);
  button.addEventListener("click", () => onSelect(item.sosRequestId));
  return button;
}

function fact(label, value) {
  const item = element("div", "sos-tracking__fact");
  item.append(element("dt", "", label), element("dd", "", value));
  return item;
}

function supporterRow(supporter) {
  const row = element("article", "sos-supporter-row");
  const heading = element("header", "sos-supporter-row__heading");
  heading.append(element("h3", "", supporter.supporterName || "Supporter"), statusTag(supporter.status));
  const timeline = element("dl", "sos-supporter-row__timeline");
  timeline.append(fact("Assigned", formatDate(supporter.assignedAt)));
  if (supporter.respondedAt) timeline.append(fact("Responded", formatDate(supporter.respondedAt)));
  if (supporter.completionSubmittedAt) timeline.append(fact("Evidence sent", formatDate(supporter.completionSubmittedAt)));
  if (supporter.completedAt) timeline.append(fact("Completed", formatDate(supporter.completedAt)));
  if (supporter.reviewedAt) timeline.append(fact("Reviewed", formatDate(supporter.reviewedAt)));
  row.append(heading, timeline);

  if (ACTIVE_SUPPORT_STATUSES.has(String(supporter.status).toLowerCase()) &&
      Number.isFinite(supporter.latitude) && Number.isFinite(supporter.longitude)) {
    const location = element("div", "sos-supporter-row__location");
    location.append(
      element("span", "", `Latest location · ${formatDate(supporter.locationCapturedAt)}`),
      mapLink(supporter.latitude, supporter.longitude, "View Supporter location"),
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

function reinforcementGroup(request, supporters) {
  const group = supporterGroup(
    "Reinforcement",
    `${Number(request.acceptedSupporterCount || 0)}/${Number(request.requestedSupporterCount || 0)} assigned`,
    supporters,
    "Waiting for an invited Supporter to accept.",
  );
  group.dataset.additionalRescueRequestId = request.additionalRescueRequestId;
  const reason = element("p", "sos-supporter-group__reason", request.reason || "No reason provided.");
  group.insertBefore(reason, group.querySelector(".sos-tracking__supporter-list"));
  return group;
}

function renderTracking(detailRoot, tracking) {
  const header = element("header", "sos-tracking__heading");
  const titleGroup = element("div", "");
  const title = element("h2", "", tracking.requesterName);
  title.id = "trackingTitle";
  titleGroup.append(title, element("p", "", tracking.message || "No SOS message provided."));
  header.append(titleGroup, statusTag(tracking.status));

  const location = element("section", "sos-tracking__location");
  const locationTitle = element("div", "sos-tracking__location-title");
  locationTitle.append(
    element("h3", "", "Requester location"),
    element("p", "", `Updated ${formatDate(tracking.locationCapturedAt)}`),
  );
  location.append(
    locationTitle,
    element("p", "sos-tracking__coordinates", `${Number(tracking.latitude).toFixed(6)}, ${Number(tracking.longitude).toFixed(6)}`),
    mapLink(tracking.latitude, tracking.longitude),
  );

  const facts = element("dl", "sos-tracking__facts");
  facts.append(
    fact("Triggered", formatDate(tracking.triggeredAt)),
    fact("Danger level", String(tracking.dangerLevel || "unknown")),
    fact("Location accuracy", tracking.locationAccuracyM == null ? "Not available" : `${tracking.locationAccuracyM} m`),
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
  supportHeading.append(
    element("h3", "", "Supporter progress"),
    element("span", "", `${Number(tracking.acceptedSupporterCount || 0)} assigned`),
  );
  supportSection.append(supportHeading);

  const supporters = tracking.supporters || [];
  const additionalRequests = tracking.additionalRescueRequests || [];
  const primarySupporters = supporters.filter((item) => !item.additionalRescueRequestId);
  const knownRequestIds = new Set(additionalRequests.map((item) => item.additionalRescueRequestId));
  const ungroupedReinforcements = supporters.filter((item) =>
    item.additionalRescueRequestId && !knownRequestIds.has(item.additionalRescueRequestId));

  if (primarySupporters.length) {
    supportSection.append(supporterGroup(
      "Primary support",
      `${primarySupporters.length} assigned`,
      primarySupporters,
      "No primary Supporter assigned.",
    ));
  }
  additionalRequests.forEach((request) => {
    const assigned = supporters.filter((item) =>
      item.additionalRescueRequestId === request.additionalRescueRequestId);
    supportSection.append(reinforcementGroup(request, assigned));
  });
  if (ungroupedReinforcements.length) {
    supportSection.append(supporterGroup(
      "Additional support",
      `${ungroupedReinforcements.length} assigned`,
      ungroupedReinforcements,
      "No additional Supporter assigned.",
    ));
  }
  if (!supporters.length && !additionalRequests.length) {
    supportSection.append(statePanel(
      "No Supporter assigned",
      "This SOS request is still waiting for a Supporter to accept it.",
    ));
  }

  detailRoot.replaceChildren(header, location, facts, supportSection);
}

export function mountSosMonitoringPage(root, services = sosService) {
  const list = root.querySelector("[data-sos-list]");
  const detail = root.querySelector("[data-sos-detail]");
  const summary = root.querySelector("[data-sos-summary]");
  const count = root.querySelector("[data-sos-count]");
  const refresh = root.querySelector("[data-sos-refresh]");
  let requests = [];
  let selectedId = new URLSearchParams(window.location.search).get("id");
  let disposed = false;
  let listGeneration = 0;
  let detailGeneration = 0;

  const renderList = () => {
    list.replaceChildren();
    count.textContent = String(requests.length);
    summary.textContent = requests.length
      ? `${requests.length} active SOS request${requests.length === 1 ? "" : "s"}. Locations refresh every 15 seconds.`
      : "No active SOS requests at this time.";
    if (!requests.length) {
      list.append(statePanel("No active requests", "New SOS requests will appear here automatically."));
      return;
    }
    requests.forEach((item) => list.append(requestButton(item, item.sosRequestId === selectedId, selectRequest)));
  };

  const loadDetail = async ({ quiet = false } = {}) => {
    if (!selectedId || disposed) return;
    const generation = ++detailGeneration;
    if (!quiet) detail.replaceChildren(statePanel("Loading tracking", "Retrieving the latest requester and Supporter locations."));
    try {
      const tracking = await services.getTracking(selectedId);
      if (disposed || generation !== detailGeneration) return;
      renderTracking(detail, tracking);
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
    selectedId = id;
    const url = new URL(window.location.href);
    url.searchParams.set("id", id);
    window.history.replaceState({}, "", url);
    renderList();
    void loadDetail();
  }

  const load = async ({ quiet = false } = {}) => {
    const generation = ++listGeneration;
    if (!quiet) {
      root.setAttribute("aria-busy", "true");
      refresh.disabled = true;
      list.replaceChildren(statePanel("Loading active requests", "Checking the current SOS queue."));
    }
    try {
      const result = await services.listActiveRequests();
      if (disposed || generation !== listGeneration) return;
      requests = result;
      if (!selectedId || !requests.some((item) => item.sosRequestId === selectedId)) {
        selectedId = requests[0]?.sosRequestId || null;
      }
      renderList();
      if (selectedId) await loadDetail({ quiet });
      else detail.replaceChildren(statePanel("No request selected", "Tracking details will appear when an SOS request becomes active."));
    } catch (error) {
      if (disposed || generation !== listGeneration) return;
      summary.textContent = "Rescue request monitoring is temporarily unavailable.";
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
  const dispose = () => {
    disposed = true;
    window.clearInterval(timer);
    document.removeEventListener("sos:sos-updated", synchronize);
    document.removeEventListener("sos:rescue-status-changed", synchronize);
    document.removeEventListener("sos:location-updated", synchronize);
    document.removeEventListener("sos:notification-sync", synchronize);
  };
  window.addEventListener("pagehide", dispose, { once: true });
  document.addEventListener("sos:logout", dispose, { once: true });
  void load();
  return { dispose, refresh: load };
}
