import { credibilityAccessRuleService } from "../services/credibilityAccessRuleService.js";

const quotaModes = new Set(["LIMIT", "LIMIT_REVIEW"]);

const auditFields = [
  ["actionCode", "Feature"],
  ["minScore", "Minimum score"],
  ["maxScore", "Maximum score"],
  ["accessType", "Access type"],
  ["maxUsage", "Maximum usage"],
  ["windowMinutes", "Window (minutes)"],
  ["isActive", "Status"],
  ["effectiveFrom", "Effective from"],
  ["description", "Description"],
];

export function parseRuleHistorySnapshot(value) {
  if (value && typeof value === "object" && !Array.isArray(value)) return value;
  if (typeof value !== "string" || !value.trim()) return null;
  try {
    const parsed = JSON.parse(value);
    return parsed && typeof parsed === "object" && !Array.isArray(parsed) ? parsed : null;
  } catch {
    return null;
  }
}

function snapshotValue(snapshot, key) {
  if (!snapshot) return undefined;
  if (Object.hasOwn(snapshot, key)) return snapshot[key];
  const pascalKey = key[0].toUpperCase() + key.slice(1);
  return snapshot[pascalKey];
}

function auditValuesEqual(key, before, after) {
  if (key === "effectiveFrom") {
    const beforeTime = new Date(before).getTime();
    const afterTime = new Date(after).getTime();
    if (!Number.isNaN(beforeTime) && !Number.isNaN(afterTime)) {
      return Math.floor(beforeTime / 1000) === Math.floor(afterTime / 1000);
    }
  }
  return JSON.stringify(before) === JSON.stringify(after);
}

export function buildRuleHistoryChanges(oldValues, newValues) {
  const previous = parseRuleHistorySnapshot(oldValues);
  const next = parseRuleHistorySnapshot(newValues);
  if (!previous || !next) return null;
  return auditFields.flatMap(([key, label]) => {
    const before = snapshotValue(previous, key);
    const after = snapshotValue(next, key);
    return auditValuesEqual(key, before, after) ? [] : [{ key, label, before, after }];
  });
}

function auditValue(key, value) {
  if (value == null || value === "") return "Not set";
  if (key === "isActive") return value ? "Active" : "Disabled";
  if (key === "effectiveFrom") {
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? String(value) : date.toLocaleString();
  }
  return String(value);
}

function node(tag, className, text) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text != null) element.textContent = text;
  return element;
}

function cell(row, value) {
  const node = document.createElement("td");
  node.textContent = value;
  row.append(node);
  return node;
}

function dateValue(value) {
  const date = new Date(value);
  const offset = date.getTimezoneOffset();
  return new Date(date.getTime() - offset * 60000).toISOString().slice(0, 19);
}

export async function mountCredibilityAccessRulesPage(root) {
  const body = root.querySelector("[data-rule-rows]");
  const feedback = root.querySelector("[data-feedback]");
  const dialog = root.querySelector("[data-editor]");
  const form = root.querySelector("[data-editor-form]");
  const preview = root.querySelector("[data-preview]");
  const saveStatus = root.querySelector("[data-save-status]");
  const historyDialog = root.querySelector("[data-history-dialog]");
  const historyContext = root.querySelector("[data-history-context]");
  const historyFeedback = root.querySelector("[data-history-feedback]");
  const historyList = root.querySelector("[data-history-list]");
  const historyRetry = root.querySelector("[data-history-retry]");
  let rules = [];
  let selected = null;
  let historyRule = null;
  let historyRequest = 0;

  const showFeedback = (message, kind = "error") => {
    feedback.textContent = message;
    feedback.dataset.kind = kind;
    feedback.hidden = !message;
  };

  function quotaState() {
    const needsQuota = quotaModes.has(form.elements.accessType.value);
    for (const name of ["maxUsage", "windowMinutes"]) {
      form.elements[name].disabled = !needsQuota;
      form.elements[name].required = needsQuota;
      if (!needsQuota) form.elements[name].value = "";
    }
  }

  function updatePreview() {
    if (!selected) return;
    const max = form.elements.maxUsage.value || "—";
    const window = form.elements.windowMinutes.value || "—";
    preview.textContent = `${selected.accessType} (${selected.maxUsage ?? "—"}/${selected.windowMinutes ?? "—"} min) → `
      + `${form.elements.accessType.value} (${max}/${window} min), `
      + `${form.elements.isActive.checked ? "active" : "disabled"}.`;
  }

  function render() {
    body.replaceChildren();
    for (const rule of rules) {
      const row = document.createElement("tr");
      cell(row, rule.featureCode);
      cell(row, `${rule.credibilityLevel} (${rule.minScore}–${rule.maxScore})`);
      cell(row, rule.accessType);
      cell(row, rule.maxUsage == null ? "—" : `${rule.maxUsage} / ${rule.windowMinutes} min`);
      cell(row, rule.isActive ? "Active" : "Disabled");
      cell(row, new Date(rule.effectiveFrom).toLocaleString());
      cell(row, `v${rule.version}`);
      const action = cell(row, "");
      action.className = "behavior-table__actions";
      const actions = node("div", "behavior-table__action-group");
      const historyButton = node("button", "behavior-action", "History");
      historyButton.type = "button";
      historyButton.setAttribute("aria-label", `View history for ${rule.featureCode}, ${rule.credibilityLevel}`);
      historyButton.addEventListener("click", () => openHistory(rule));
      const editButton = node("button", "behavior-action", "Edit");
      editButton.type = "button";
      editButton.setAttribute("aria-label", `Edit ${rule.featureCode}, ${rule.credibilityLevel}`);
      editButton.addEventListener("click", () => openEditor(rule));
      actions.append(historyButton, editButton);
      action.append(actions);
      body.append(row);
    }
  }

  function renderHistory(items) {
    historyList.replaceChildren();
    if (items.length === 0) {
      historyList.append(node("p", "rule-history-empty", "No changes have been recorded for this rule."));
      return;
    }
    for (const item of items) {
      const card = node("article", "rule-history-entry");
      const heading = node("header", "rule-history-entry__header");
      const version = node("h3", "", `Version ${item.previousVersion} → ${item.newVersion}`);
      const created = node("time", "", new Date(item.createdAt).toLocaleString());
      created.dateTime = item.createdAt;
      heading.append(version, created);
      const actor = node("p", "rule-history-entry__actor");
      actor.append(`Updated by ${item.updatedByStaffName || "Administrator"} · `, node("code", "", item.updatedByStaffId));
      const changes = buildRuleHistoryChanges(item.oldValues, item.newValues);
      const changeList = node("dl", "rule-history-changes");
      if (changes == null) {
        changeList.append(node("p", "rule-history-entry__warning", "The stored audit snapshot could not be read."));
      } else if (changes.length === 0) {
        changeList.append(node("p", "rule-history-entry__unchanged", "No policy field differences were recorded."));
      } else {
        for (const change of changes) {
          const row = node("div", "rule-history-change");
          row.append(
            node("dt", "", change.label),
            node("dd", "rule-history-change__before", auditValue(change.key, change.before)),
            node("span", "rule-history-change__arrow", "→"),
            node("dd", "rule-history-change__after", auditValue(change.key, change.after)),
          );
          changeList.append(row);
        }
      }
      const notification = node("p", "rule-history-entry__notification");
      notification.append("Notification ", node("code", "", item.notificationId));
      card.append(heading, actor, changeList, notification);
      historyList.append(card);
    }
  }

  async function loadHistory() {
    if (!historyRule) return;
    const request = ++historyRequest;
    historyFeedback.textContent = "Loading access rule history...";
    historyFeedback.dataset.kind = "loading";
    historyRetry.hidden = true;
    historyList.replaceChildren();
    try {
      const items = await credibilityAccessRuleService.history(historyRule.ruleId);
      if (request !== historyRequest) return;
      historyFeedback.textContent = "";
      renderHistory(items);
    } catch (error) {
      if (request !== historyRequest) return;
      historyFeedback.textContent = error.message || "Unable to load access rule history.";
      historyFeedback.dataset.kind = "error";
      historyRetry.hidden = false;
    }
  }

  function openHistory(rule) {
    historyRule = rule;
    historyContext.textContent = `${rule.featureCode} · ${rule.credibilityLevel} (${rule.minScore}–${rule.maxScore})`;
    historyDialog.showModal();
    void loadHistory();
  }

  function openEditor(rule) {
    selected = rule;
    form.elements.featureCode.value = rule.featureCode;
    form.elements.credibilityLevel.value = rule.credibilityLevel;
    form.elements.accessType.value = rule.accessType;
    form.elements.maxUsage.value = rule.maxUsage ?? "";
    form.elements.windowMinutes.value = rule.windowMinutes ?? "";
    form.elements.isActive.checked = rule.isActive;
    form.elements.effectiveFrom.value = dateValue(rule.effectiveFrom);
    form.elements.description.value = rule.description || "";
    form.elements.notificationTitle.value = "";
    form.elements.notificationContent.value = "";
    saveStatus.textContent = "";
    quotaState();
    updatePreview();
    dialog.showModal();
  }

  async function load() {
    showFeedback("Loading credibility access rules...", "success");
    try {
      rules = await credibilityAccessRuleService.list();
      render();
      showFeedback("");
    } catch (error) {
      showFeedback(error.message || "Unable to load credibility access rules.");
    }
  }

  form.elements.accessType.addEventListener("change", () => { quotaState(); updatePreview(); });
  for (const name of ["maxUsage", "windowMinutes", "isActive", "effectiveFrom"])
    form.elements[name].addEventListener("input", updatePreview);
  root.querySelector("[data-editor-cancel]").addEventListener("click", () => dialog.close());
  root.querySelector("[data-history-close]").addEventListener("click", () => historyDialog.close());
  historyRetry.addEventListener("click", () => void loadHistory());
  historyDialog.addEventListener("close", () => {
    historyRequest++;
    historyRule = null;
    historyList.replaceChildren();
    historyFeedback.textContent = "";
    historyRetry.hidden = true;
  });

  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (!selected || !form.reportValidity()) return;
    const limited = quotaModes.has(form.elements.accessType.value);
    const request = {
      featureCode: selected.featureCode,
      credibilityLevel: selected.credibilityLevel,
      accessType: form.elements.accessType.value,
      maxUsage: limited ? Number(form.elements.maxUsage.value) : null,
      windowMinutes: limited ? Number(form.elements.windowMinutes.value) : null,
      isActive: form.elements.isActive.checked,
      effectiveFrom: new Date(form.elements.effectiveFrom.value).toISOString(),
      description: form.elements.description.value.trim() || null,
      notificationTitle: form.elements.notificationTitle.value.trim(),
      notificationContent: form.elements.notificationContent.value.trim(),
      version: selected.version,
    };
    const submit = form.querySelector('[type="submit"]');
    submit.disabled = true;
    saveStatus.textContent = "Saving policy and queueing notification...";
    try {
      const result = await credibilityAccessRuleService.update(selected.ruleId, request);
      saveStatus.textContent = result.notificationQueued
        ? "Saved. The broadcast notification is queued for delivery."
        : "No policy values changed; no notification was queued.";
      if (result.changed) {
        rules = rules.map(rule => rule.ruleId === selected.ruleId ? result.rule : rule);
        selected = result.rule;
        render();
      }
    } catch (error) {
      saveStatus.textContent = error.status === 409
        ? "This rule was changed by another administrator. Close and reopen it to load the latest version."
        : error.message || "Unable to save the policy.";
    } finally {
      submit.disabled = false;
    }
  });

  await load();
}
