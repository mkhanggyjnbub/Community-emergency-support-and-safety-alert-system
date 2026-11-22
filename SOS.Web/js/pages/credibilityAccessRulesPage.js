import { credibilityAccessRuleService } from "../services/credibilityAccessRuleService.js";

const quotaModes = new Set(["LIMIT", "LIMIT_REVIEW"]);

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
  let rules = [];
  let selected = null;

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
      const button = document.createElement("button");
      button.type = "button";
      button.className = "btn btn-secondary";
      button.textContent = "Edit";
      button.addEventListener("click", () => openEditor(rule));
      action.append(button);
      body.append(row);
    }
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
