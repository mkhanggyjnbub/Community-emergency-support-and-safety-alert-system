import { penaltyService } from "../services/penaltyService.js";
import { violationBehaviorService } from "../services/violationBehaviorService.js";

export function mountPenaltyPage(root) {
  if (!root || root.dataset.penaltyMounted === "true") return;
  root.dataset.penaltyMounted = "true";
  const documentRef = root.ownerDocument;
  const audienceTabs = [...root.querySelectorAll("[data-audience]")];
  const editor = root.querySelector("[data-editor]");
  const editorForm = root.querySelector("[data-editor-form]");
  const deleteDialog = root.querySelector("[data-delete-dialog]");
  const tableBody = root.querySelector("[data-penalty-rows]");
  const feedback = root.querySelector("[data-feedback]");
  const pageLabel = root.querySelector("[data-page-label]");
  const previousButton = root.querySelector("[data-page-previous]");
  const nextButton = root.querySelector("[data-page-next]");
  const submitButton = editorForm.querySelector('button[type="submit"]');
  const deleteButton = deleteDialog.querySelector("[data-confirm-delete]");
  let currentPage = 1;
  let totalPages = 1;
  let editingId = null;
  let editingPenalty = null;
  let deletingPenalty = null;
  let loadSequence = 0;
  let currentAudience = "customer";
  let behaviorsById = new Map();

  function showFeedback(message, kind = "info") {
    feedback.textContent = message;
    feedback.dataset.kind = kind;
    feedback.hidden = !message;
    if (kind === "error") feedback.focus();
  }

  function textCell(value) {
    const cell = documentRef.createElement("td");
    cell.textContent = value;
    return cell;
  }

  function renderMessageRow(message) {
    const row = documentRef.createElement("tr");
    const cell = textCell(message);
    cell.colSpan = 7;
    cell.className = "behavior-table__message";
    row.append(cell);
    tableBody.replaceChildren(row);
  }

  function actionButton(label, className, handler) {
    const button = documentRef.createElement("button");
    button.type = "button";
    button.className = className;
    button.textContent = label;
    button.addEventListener("click", handler);
    return button;
  }

  function formatDuration(minutes, isPermanent = false) {
    if (isPermanent) return "Permanent";
    if (minutes === 0) return "None";
    const days = Math.floor(minutes / 1440);
    const hours = Math.floor((minutes % 1440) / 60);
    const remaining = minutes % 60;
    return [days && `${days}d`, hours && `${hours}h`, remaining && `${remaining}m`]
      .filter(Boolean).join(" ");
  }

  function renderRows(items) {
    if (items.length === 0) {
      renderMessageRow("No penalties match the current filters.");
      return;
    }
    const rows = items.map((penalty) => {
      const row = documentRef.createElement("tr");
      row.append(textCell(penalty.penaltyName));
      const behavior = textCell(`${penalty.behaviorCode} — ${penalty.behaviorName}`);
      behavior.className = "behavior-table__description";
      row.append(behavior);
      row.append(textCell(`${penalty.credibilityDeduction} pts`));
      row.append(textCell(`${penalty.supportPointDeduction ?? 0} pts`));
      row.append(textCell(formatDuration(penalty.suspensionMinutes, penalty.isPermanentSuspension)));

      const statusCell = documentRef.createElement("td");
      const status = documentRef.createElement("span");
      status.className = penalty.isActive
        ? "behavior-status behavior-status--active"
        : "behavior-status behavior-status--inactive";
      status.textContent = penalty.isActive ? "Active" : "Inactive";
      statusCell.append(status);
      row.append(statusCell);

      const actions = documentRef.createElement("td");
      actions.className = "behavior-table__actions";
      const actionGroup = documentRef.createElement("div");
      actionGroup.className = "behavior-table__action-group";
      actionGroup.append(
        actionButton("Edit", "behavior-action", () => openEditor(penalty)),
        actionButton("Delete", "behavior-action behavior-action--danger", () => openDelete(penalty)),
      );
      actions.append(actionGroup);
      row.append(actions);
      return row;
    });
    tableBody.replaceChildren(...rows);
  }

  async function loadBehaviorOptions() {
    const result = await violationBehaviorService.list({
      audience: currentAudience,
      pageNumber: 1,
      pageSize: 100,
    });
    const select = editorForm.elements.behaviorId;
    const firstOption = select.options[0];
    behaviorsById = new Map(result.items.map((behavior) => [behavior.behaviorId, behavior]));
    const options = result.items.map((behavior) => {
      const option = documentRef.createElement("option");
      option.value = behavior.behaviorId;
      option.textContent = `${behavior.behaviorCode} — ${behavior.behaviorName}${behavior.isActive ? "" : " (inactive)"}`;
      return option;
    });
    select.replaceChildren(firstOption, ...options);
    if (editingPenalty) {
      select.value = editingPenalty.behaviorId;
      syncBehaviorConsequences(editingPenalty.targetActorType);
    }
  }

  function syncBehaviorConsequences(fallbackActorType = "") {
    const behavior = behaviorsById.get(editorForm.elements.behaviorId.value);
    const actorType = String(behavior?.targetActorType || fallbackActorType).toUpperCase();
    const supportInput = editorForm.elements.supportPointDeduction;
    const note = editor.querySelector("[data-behavior-note]");

    if (actorType === "CUSTOMER") {
      supportInput.value = 0;
      supportInput.disabled = true;
      note.textContent = "Customer penalties cannot deduct Support Points.";
    } else if (actorType === "SUPPORTER") {
      supportInput.disabled = false;
      note.textContent = "Supporter penalties may combine Credibility, Support Point, and suspension consequences.";
    } else if (actorType === "GENERAL") {
      supportInput.disabled = false;
      note.textContent = "For a general behavior, Support Points are deducted only when the actual violator is a Supporter.";
    } else {
      supportInput.value = 0;
      supportInput.disabled = true;
      note.textContent = "Select a behavior to see which consequences are available.";
    }
  }

  function queryParams() {
    return {
      audience: currentAudience,
      pageNumber: currentPage,
      pageSize: 10,
    };
  }

  async function load() {
    const sequence = ++loadSequence;
    renderMessageRow("Loading penalties...");
    showFeedback("");
    try {
      const result = await penaltyService.list(queryParams());
      if (sequence !== loadSequence) return;
      currentPage = result.pageNumber;
      totalPages = Math.max(1, result.totalPages || 1);
      pageLabel.textContent = `Page ${currentPage} of ${totalPages} · ${result.totalItems} total`;
      previousButton.disabled = currentPage <= 1;
      nextButton.disabled = currentPage >= totalPages;
      renderRows(result.items);
    } catch (error) {
      if (sequence !== loadSequence) return;
      renderMessageRow("Could not load penalties.");
      showFeedback(error.message || "Could not load penalties.", "error");
    }
  }

  function openEditor(penalty = null) {
    editingId = penalty?.penaltyId ?? null;
    editingPenalty = penalty;
    editorForm.reset();
    editor.querySelector("[data-editor-title]").textContent = editingId
      ? "Edit penalty" : "Create penalty";
    editorForm.elements.behaviorId.value = penalty?.behaviorId ?? "";
    editorForm.elements.penaltyName.value = penalty?.penaltyName ?? "";
    editorForm.elements.credibilityDeduction.value = penalty?.credibilityDeduction ?? 0;
    editorForm.elements.supportPointDeduction.value = penalty?.supportPointDeduction ?? 0;
    editorForm.elements.suspensionMinutes.value = penalty?.suspensionMinutes ?? 0;
    editorForm.elements.isPermanentSuspension.checked = penalty?.isPermanentSuspension ?? false;
    editorForm.elements.suspensionMinutes.disabled = penalty?.isPermanentSuspension ?? false;
    editorForm.elements.isActive.checked = penalty?.isActive ?? true;
    syncBehaviorConsequences(penalty?.targetActorType);
    editor.querySelector("[data-editor-error]").textContent = "";
    editor.showModal();
    editorForm.elements.behaviorId.focus();
  }

  function payload() {
    return {
      behaviorId: editorForm.elements.behaviorId.value,
      penaltyName: editorForm.elements.penaltyName.value,
      credibilityDeduction: editorForm.elements.credibilityDeduction.value,
      supportPointDeduction: editorForm.elements.supportPointDeduction.value,
      suspensionMinutes: editorForm.elements.suspensionMinutes.value,
      isPermanentSuspension: editorForm.elements.isPermanentSuspension.checked,
      isActive: editorForm.elements.isActive.checked,
    };
  }

  async function save(event) {
    event.preventDefault();
    if (submitButton.disabled || !editorForm.reportValidity()) return;
    const errorElement = editor.querySelector("[data-editor-error]");
    submitButton.disabled = true;
    errorElement.textContent = "";
    try {
      if (editingId) await penaltyService.update(editingId, payload());
      else {
        await penaltyService.create(payload());
        currentPage = 1;
      }
      const message = editingId ? "Penalty saved." : "Penalty created.";
      editor.close();
      editingPenalty = null;
      await load();
      showFeedback(message, "success");
    } catch (error) {
      errorElement.textContent = error.message || "Could not save the penalty.";
      errorElement.focus();
    } finally {
      submitButton.disabled = false;
    }
  }

  function openDelete(penalty) {
    deletingPenalty = penalty;
    deleteDialog.querySelector("[data-delete-name]").textContent = penalty.penaltyName;
    deleteDialog.querySelector("[data-delete-error]").textContent = "";
    deleteDialog.showModal();
    deleteButton.focus();
  }

  async function confirmDelete() {
    if (!deletingPenalty || deleteButton.disabled) return;
    const errorElement = deleteDialog.querySelector("[data-delete-error]");
    deleteButton.disabled = true;
    errorElement.textContent = "";
    try {
      const result = await penaltyService.delete(deletingPenalty.penaltyId);
      deleteDialog.close();
      deletingPenalty = null;
      await load();
      showFeedback(result.message || (result.action === "deleted"
        ? "Penalty deleted successfully."
        : "Penalty deactivated to preserve violation history."), "success");
    } catch (error) {
      errorElement.textContent = error.message || "Could not delete the penalty.";
      errorElement.focus();
    } finally {
      deleteButton.disabled = false;
    }
  }

  root.querySelector("[data-create]").addEventListener("click", () => openEditor());
  editorForm.elements.behaviorId.addEventListener("change", () => syncBehaviorConsequences());
  editorForm.elements.isPermanentSuspension.addEventListener("change", (event) => {
    const permanent = event.currentTarget.checked;
    if (permanent) editorForm.elements.suspensionMinutes.value = 0;
    editorForm.elements.suspensionMinutes.disabled = permanent;
  });
  root.querySelector("[data-editor-cancel]").addEventListener("click", () => {
    if (!submitButton.disabled) {
      editingPenalty = null;
      editor.close();
    }
  });
  root.querySelector("[data-delete-cancel]").addEventListener("click", () => deleteDialog.close());
  deleteButton.addEventListener("click", confirmDelete);
  editorForm.addEventListener("submit", save);
  for (const tab of audienceTabs) {
    tab.addEventListener("click", () => {
      currentAudience = tab.dataset.audience;
      currentPage = 1;
      for (const item of audienceTabs) {
        item.setAttribute("aria-selected", String(item === tab));
      }
      root.querySelector("[data-list-description]").textContent = currentAudience === "general"
        ? "Penalties for everyone."
        : `${currentAudience[0].toUpperCase()}${currentAudience.slice(1)} penalties.`;
      void loadBehaviorOptions().catch((error) => {
        showFeedback(error.message || "Could not load violation behaviors.", "error");
      });
      void load();
    });
  }
  previousButton.addEventListener("click", () => {
    if (currentPage > 1) { currentPage--; void load(); }
  });
  nextButton.addEventListener("click", () => {
    if (currentPage < totalPages) { currentPage++; void load(); }
  });

  let realtimeReloadTimer = null;
  const scheduleRealtimeReload = () => {
    if (realtimeReloadTimer !== null) window.clearTimeout(realtimeReloadTimer);
    realtimeReloadTimer = window.setTimeout(() => {
      void loadBehaviorOptions().catch((error) => {
        showFeedback(error.message || "Could not load violation behaviors.", "error");
      });
      void load();
    }, 150);
  };
  document.addEventListener("sos:penalty-catalog-changed", scheduleRealtimeReload);
  document.addEventListener("sos:violation-catalog-changed", scheduleRealtimeReload);
  document.addEventListener("sos:credibility-catalog-sync", scheduleRealtimeReload);
  window.addEventListener("pagehide", () => {
    if (realtimeReloadTimer !== null) window.clearTimeout(realtimeReloadTimer);
    document.removeEventListener("sos:penalty-catalog-changed", scheduleRealtimeReload);
    document.removeEventListener("sos:violation-catalog-changed", scheduleRealtimeReload);
    document.removeEventListener("sos:credibility-catalog-sync", scheduleRealtimeReload);
  }, { once: true });

  void loadBehaviorOptions().catch((error) => {
    showFeedback(error.message || "Could not load violation behaviors.", "error");
  });
  void load();
}
