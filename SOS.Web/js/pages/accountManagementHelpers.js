import { formatter } from "../utils/formatter.js";

export const ACCOUNT_STATUSES = ["pending", "active", "suspended", "deleted"];

export function renderBadge(value, cell) {
  const badge = document.createElement("span");
  badge.className = `status-badge status-badge--${String(value).toLowerCase()}`;
  badge.textContent = value;
  cell.append(badge);
}

export function renderDate(value, cell) {
  cell.textContent = value ? formatter.dateTime(value) : "—";
}

export function createStatusEditor(currentStatus, onSave) {
  const wrapper = document.createElement("div");
  wrapper.className = "inline-actions";
  const select = document.createElement("select");
  select.setAttribute("aria-label", "Account status");
  ACCOUNT_STATUSES.forEach((status) => {
    const option = document.createElement("option");
    option.value = status;
    option.textContent = status;
    option.selected = status === currentStatus.toLowerCase();
    select.append(option);
  });
  const button = document.createElement("button");
  button.type = "button";
  button.className = "button button--small";
  button.textContent = "Save";
  button.addEventListener("click", async () => {
    if (select.value === currentStatus.toLowerCase()) return;
    if (select.value === "deleted"
        && !window.confirm("Mark this account as deleted? The account will no longer be able to sign in.")) {
      select.value = currentStatus.toLowerCase();
      return;
    }
    button.disabled = true;
    try {
      await onSave(select.value);
    } finally {
      button.disabled = false;
    }
  });
  wrapper.append(select, button);
  return wrapper;
}

export function matchesSearch(item, search, fields) {
  if (!search) return true;
  const normalized = search.toLowerCase();
  return fields.some((field) => String(item[field] ?? "").toLowerCase().includes(normalized));
}

export function setFeedback(element, message, isError = false) {
  element.textContent = message;
  element.classList.toggle("form-feedback--error", isError);
  element.classList.toggle("form-feedback--success", !isError);
  element.hidden = !message;
}
