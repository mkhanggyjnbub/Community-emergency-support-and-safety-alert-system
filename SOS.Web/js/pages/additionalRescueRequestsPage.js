import { sosService } from "../services/sosService.js";

const OPEN_STATUSES = new Set(["active", "pending"]);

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

function normalizedStatus(item) {
  const value = String(item.status || "").toLowerCase();
  if (value === "fulfilled" || Number(item.acceptedSupporterCount) >= Number(item.requestedSupporterCount)) {
    return "fulfilled";
  }
  if (value === "expired" || new Date(item.expiresAt).getTime() <= Date.now()) return "expired";
  return value || "unknown";
}

function statusLabel(status) {
  return ({ active: "Needs Supporters", pending: "Needs Supporters", fulfilled: "Fulfilled", expired: "Expired" })[status]
    || status.replaceAll("_", " ");
}

function renderRequest(item) {
  const status = normalizedStatus(item);
  const remaining = Math.max(0, Number(item.requestedSupporterCount) - Number(item.acceptedSupporterCount));
  const row = element("article", "additional-request");
  const heading = element("header", "additional-request__heading");
  const identity = element("div", "additional-request__identity");
  identity.append(
    element("strong", "", item.requestingSupporterName),
    element("span", "", `Requested ${formatDate(item.createdAt)}`),
  );
  const tag = element("span", "additional-request__status", statusLabel(status));
  tag.dataset.status = status;
  heading.append(identity, tag);

  const reason = element("p", "additional-request__reason", item.reason || "No reason provided.");
  const facts = element("dl", "additional-request__facts");
  [
    ["Accepted", `${Number(item.acceptedSupporterCount)} / ${Number(item.requestedSupporterCount)}`],
    ["Still needed", String(remaining)],
    ["Danger level", item.dangerLevel || "unknown"],
    [status === "fulfilled" ? "Fulfilled" : "Expires", formatDate(item.fulfilledAt || item.expiresAt)],
  ].forEach(([label, value]) => {
    const fact = element("div", "");
    fact.append(element("dt", "", label), element("dd", "", value));
    facts.append(fact);
  });

  const action = element("a", "additional-request__action", "Open Rescue Request");
  action.href = `/pages/sos/sos-monitoring.html?id=${encodeURIComponent(item.sosRequestId)}`;
  row.append(heading, reason, facts, action);
  return row;
}

export function mountAdditionalRescueRequestsPage(root, services = sosService) {
  const list = root.querySelector("[data-additional-list]");
  const summary = root.querySelector("[data-additional-summary]");
  const refresh = root.querySelector("[data-additional-refresh]");
  const filters = [...root.querySelectorAll("[data-additional-filter]")];
  const metrics = {
    open: root.querySelector("[data-additional-open]"),
    needed: root.querySelector("[data-additional-needed]"),
    fulfilled: root.querySelector("[data-additional-fulfilled]"),
  };
  let requests = [];
  let activeFilter = "open";
  let generation = 0;
  const scopedSosId = new URLSearchParams(window.location.search).get("sosId");

  const visibleRequests = () => requests.filter((item) => {
    if (scopedSosId && item.sosRequestId !== scopedSosId) return false;
    const status = normalizedStatus(item);
    if (activeFilter === "open") return OPEN_STATUSES.has(status);
    if (activeFilter === "fulfilled") return status === "fulfilled";
    return true;
  });

  const render = () => {
    const visible = visibleRequests();
    list.replaceChildren();
    if (!visible.length) {
      const empty = element("div", "additional-rescue__state");
      empty.append(
        element("strong", "", activeFilter === "open" ? "No reinforcement requests need action" : "No matching requests"),
        element("p", "", "Requests will appear here when a Supporter asks for additional help."),
      );
      list.append(empty);
      return;
    }
    visible.forEach((item) => list.append(renderRequest(item)));
  };

  const updateSummary = () => {
    const scoped = scopedSosId ? requests.filter((item) => item.sosRequestId === scopedSosId) : requests;
    const open = scoped.filter((item) => OPEN_STATUSES.has(normalizedStatus(item)));
    const fulfilled = scoped.filter((item) => normalizedStatus(item) === "fulfilled");
    const needed = open.reduce((total, item) => total + Math.max(
      0,
      Number(item.requestedSupporterCount) - Number(item.acceptedSupporterCount),
    ), 0);
    metrics.open.textContent = String(open.length);
    metrics.needed.textContent = String(needed);
    metrics.fulfilled.textContent = String(fulfilled.length);
    summary.textContent = open.length
      ? `${open.length} request${open.length === 1 ? "" : "s"} still need additional Supporters.`
      : "No additional rescue requests currently need action.";
  };

  const load = async () => {
    const current = ++generation;
    root.setAttribute("aria-busy", "true");
    refresh.disabled = true;
    try {
      const result = await services.listAdditionalRescueRequests();
      if (current !== generation) return;
      requests = result;
      updateSummary();
      render();
    } catch (error) {
      if (current !== generation) return;
      list.replaceChildren();
      const state = element("div", "additional-rescue__state");
      state.append(
        element("strong", "", "Could not load additional rescue requests"),
        element("p", "", error?.message || "Refresh to try again."),
      );
      list.append(state);
      summary.textContent = "Additional rescue request data is unavailable.";
    } finally {
      if (current === generation) {
        root.setAttribute("aria-busy", "false");
        refresh.disabled = false;
      }
    }
  };

  filters.forEach((button) => button.addEventListener("click", () => {
    activeFilter = button.dataset.additionalFilter;
    filters.forEach((item) => item.setAttribute("aria-pressed", String(item === button)));
    render();
  }));
  refresh.addEventListener("click", load);
  document.addEventListener("sos:rescue-status-changed", load);
  void load();
  return { refresh: load };
}
