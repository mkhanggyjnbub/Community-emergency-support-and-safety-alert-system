import { evidenceService } from "../services/evidenceService.js";

export function mountEvidencePage(root, session) {
  const $ = (selector, scope = root) => scope.querySelector(selector);
  const list = $("[data-list]");
  const loading = $("[data-loading]");
  const empty = $("[data-empty]");
  const listWrap = $("[data-list-wrap]");
  const error = $("[data-error]");
  const search = $("[data-search]");
  const pinDialog = $("[data-pin-dialog]", document);
  const pinManageDialog = $("[data-pin-manage-dialog]", document);
  const detailDialog = $("[data-detail-dialog]", document);
  let access = null;
  let items = [];
  let currentPin = null;
  let activeDetail = null;
  let pinRequest = null;
  let mediaRevision = 0;
  let objectUrls = [];

  const element = (tag, className, text) => {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  };

  function dataError(failure, fallback) {
    if (failure?.retryAfter) return `Too many attempts. Please try again in ${failure.retryAfter} seconds.`;
    if (failure?.status === 401) return "The PIN is incorrect or the protected session has expired.";
    if (failure?.status === 403) return "This account does not have permission to access Evidence.";
    if (failure?.status >= 500 || /^API request failed/i.test(failure?.message || "")) return fallback;
    return failure?.message || fallback;
  }

  function formatDate(value) {
    const date = new Date(value);
    return Number.isNaN(date.valueOf()) ? "—" : new Intl.DateTimeFormat("en-US", {
      dateStyle: "short", timeStyle: "short",
    }).format(date);
  }

  function formatBytes(value) {
    const bytes = Number(value);
    if (!Number.isFinite(bytes)) return "—";
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 ** 2) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / 1024 ** 2).toFixed(1)} MB`;
  }

  function sourceLabel(source) {
    return source === "SOS" ? "From SOS" : "Manual";
  }

  function showPageError(failure, fallback = "Could not load Evidence. Please try again.") {
    $("[data-error-message]").textContent = dataError(failure, fallback);
    error.hidden = false;
  }

  function renderAccess() {
    const banner = $("[data-access-status]");
    const title = $("[data-access-title]");
    const description = $("[data-access-description]");
    const lock = $("[data-lock]");
    const managePin = $("[data-pin-manage]");
    if (!access?.hasPin) {
      banner.dataset.state = "disabled";
      title.textContent = "Evidence does not have a protection PIN";
      description.textContent = "Create a PIN to protect and view Evidence details.";
    } else if (!access.isEnabled) {
      banner.dataset.state = "disabled";
      title.textContent = "Evidence is disabled";
      description.textContent = "Evidence must be enabled before files can be viewed.";
    } else if (!currentPin) {
      banner.dataset.state = "locked";
      title.textContent = "The list is in protected mode";
      description.textContent = "Names and timestamps remain visible; enter your PIN to view files or details.";
    } else {
      banner.dataset.state = "unlocked";
      title.textContent = "Evidence is unlocked for this session";
      description.textContent = "The web is view-only; your PIN will be cleared when you reload or leave this page.";
    }
    lock.hidden = !currentPin;
    managePin.hidden = !access;
    managePin.textContent = access?.hasPin ? "Change PIN" : "Create PIN";
  }

  function openPinManager() {
    const form = $("[data-pin-manage-form]", pinManageDialog);
    const isChange = Boolean(access?.hasPin);
    form.reset();
    form.elements.currentPin.required = isChange;
    $("[data-current-pin-field]", pinManageDialog).hidden = !isChange;
    $("[data-pin-manage-title]", pinManageDialog).textContent = isChange ? "Change Evidence PIN" : "Create Evidence PIN";
    $("[data-pin-manage-description]", pinManageDialog).textContent = isChange
      ? "Verify your current PIN, then enter the new 6-digit PIN twice."
      : "Create a 6-digit PIN to protect your Evidence files.";
    $("[data-new-pin-label]", pinManageDialog).textContent = isChange ? "New PIN" : "PIN";
    $("[data-confirm-pin-label]", pinManageDialog).textContent = isChange ? "Confirm new PIN" : "Confirm PIN";
    $("[data-pin-manage-submit]", pinManageDialog).textContent = isChange ? "Change PIN" : "Create PIN";
    $("[data-pin-manage-error]", pinManageDialog).hidden = true;
    pinManageDialog.showModal();
    (isChange ? form.elements.currentPin : form.elements.newPin).focus();
  }

  async function submitPinManager(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const submit = $("[data-pin-manage-submit]", pinManageDialog);
    const dialogError = $("[data-pin-manage-error]", pinManageDialog);
    const isChange = Boolean(access?.hasPin);
    const newPin = form.elements.newPin.value;
    submit.disabled = true;
    dialogError.hidden = true;
    try {
      if (isChange) {
        await evidenceService.changePin(
          session.userId,
          form.elements.currentPin.value,
          newPin,
          form.elements.confirmPin.value,
        );
        access = await evidenceService.getAccess(session.userId);
      } else {
        access = await evidenceService.setPin(session.userId, newPin, form.elements.confirmPin.value);
      }
      currentPin = newPin;
      renderAccess();
      closeDialog(pinManageDialog);
      form.reset();
    } catch (failure) {
      dialogError.textContent = isChange && failure?.status === 401
        ? "The current PIN is incorrect."
        : dataError(failure, `Could not ${isChange ? "change" : "create"} the PIN. Please try again.`);
      dialogError.hidden = false;
      const target = isChange && failure?.status === 401 ? form.elements.currentPin : form.elements.newPin;
      target.focus();
      target.select();
    } finally {
      submit.disabled = false;
    }
  }

  function renderList() {
    const query = search.value.trim().toLocaleLowerCase("en");
    const filtered = items.filter((item) => !query || [item.evidenceTitle, item.description]
      .some((value) => value?.toLocaleLowerCase("en").includes(query)));
    $("[data-list-count]").textContent = `${filtered.length} Evidence`;
    list.replaceChildren();
    for (const item of filtered) {
      const row = document.createElement("tr");
      const identityCell = document.createElement("td");
      const identity = element("div", "evidence__identity");
      const open = element("button", "", item.evidenceTitle);
      open.type = "button";
      open.addEventListener("click", () => void openDetail(item.evidenceGroupId));
      identity.append(open, element("small", "", item.description || "No description"));
      identityCell.append(identity);
      const source = element("td", "evidence__source", sourceLabel(item.sourceType));
      const attachments = element("td", "evidence__number", `${item.attachments?.length ?? 0} files`);
      const created = element("td", "evidence__number", formatDate(item.createdAt));
      const actionCell = document.createElement("td");
      const action = element("button", "evidence__row-action", "View");
      action.type = "button";
      action.addEventListener("click", () => void openDetail(item.evidenceGroupId));
      actionCell.append(action);
      row.append(identityCell, source, attachments, created, actionCell);
      list.append(row);
    }
    loading.hidden = true;
    empty.hidden = items.length > 0 || Boolean(query);
    listWrap.hidden = filtered.length === 0;
    if (query && filtered.length === 0) {
      empty.hidden = false;
      $("h2", empty).textContent = "No Evidence found";
      $("p", empty).textContent = "Try another keyword in the name or description.";
    } else {
      $("h2", empty).textContent = "No Evidence yet";
      $("p", empty).textContent = "Evidence created in the mobile app will appear here.";
    }
  }

  async function load() {
    loading.hidden = false;
    error.hidden = true;
    try {
      [access, items] = await Promise.all([
        evidenceService.getAccess(session.userId),
        evidenceService.getAll(session.userId),
      ]);
      renderAccess();
      renderList();
    } catch (failure) {
      loading.hidden = true;
      listWrap.hidden = true;
      empty.hidden = true;
      showPageError(failure);
    }
  }

  function closeDialog(dialog) {
    if (dialog.open) dialog.close();
  }

  function openPin() {
    if (!access?.hasPin) throw new Error("Evidence does not have a PIN. Create one before viewing details.");
    if (!access.isEnabled) throw new Error("Evidence is disabled and files cannot be viewed.");
    if (pinRequest) return pinRequest.promise;
    const form = $("[data-pin-form]", pinDialog);
    form.reset();
    $("[data-dialog-error]", pinDialog).hidden = true;
    pinDialog.showModal();
    form.elements.pin.focus();
    let resolveRequest;
    let rejectRequest;
    const promise = new Promise((resolve, reject) => { resolveRequest = resolve; rejectRequest = reject; });
    pinRequest = { promise, resolve: resolveRequest, reject: rejectRequest };
    return promise;
  }

  async function ensureUnlocked() {
    if (currentPin) return currentPin;
    return openPin();
  }

  async function submitPin(event) {
    event.preventDefault();
    if (!pinRequest) return;
    const form = event.currentTarget;
    const submit = $("[data-pin-submit]", pinDialog);
    const dialogError = $("[data-dialog-error]", pinDialog);
    const pin = form.elements.pin.value;
    submit.disabled = true;
    dialogError.hidden = true;
    try {
      await evidenceService.verifyPin(session.userId, pin);
      currentPin = pin;
      renderAccess();
      const request = pinRequest;
      pinRequest = null;
      closeDialog(pinDialog);
      request.resolve(pin);
    } catch (failure) {
      dialogError.textContent = dataError(failure, "Could not verify the PIN. Please try again.");
      dialogError.hidden = false;
      form.elements.pin.select();
    } finally {
      submit.disabled = false;
    }
  }

  function cancelPin() {
    const request = pinRequest;
    pinRequest = null;
    closeDialog(pinDialog);
    request?.reject(new DOMException("PIN entry cancelled.", "AbortError"));
  }

  function clearMedia() {
    mediaRevision++;
    objectUrls.forEach((url) => URL.revokeObjectURL(url));
    objectUrls = [];
    $("[data-detail-media]", detailDialog).replaceChildren();
  }

  async function renderMedia(attachments) {
    clearMedia();
    const revision = mediaRevision;
    const container = $("[data-detail-media]", detailDialog);
    if (!attachments.length) {
      container.append(element("p", "", "This Evidence has no attachments."));
      return;
    }
    for (const attachment of attachments) {
      const frame = element("div", "evidence-detail__media-item", "Loading file…");
      container.append(frame);
      try {
        const blob = await evidenceService.download(attachment.fileUrl, currentPin);
        if (revision !== mediaRevision) return;
        const url = URL.createObjectURL(blob);
        objectUrls.push(url);
        const media = document.createElement(attachment.mediaType === "audio" ? "audio" : "img");
        media.src = url;
        if (media.tagName === "AUDIO") media.controls = true;
        else media.alt = activeDetail?.activeVersion?.evidenceTitle || "Evidence file";
        frame.replaceChildren(media, element("small", "", formatBytes(attachment.fileSizeBytes)));
      } catch (failure) {
        frame.textContent = dataError(failure, "Could not load this file.");
      }
    }
  }

  function appendFact(container, label, value) {
    container.append(element("dt", "", label), element("dd", "", value || "—"));
  }

  async function openDetail(groupId) {
    try {
      await ensureUnlocked();
      activeDetail = await evidenceService.getDetail(session.userId, groupId, currentPin);
      const evidence = activeDetail.activeVersion;
      $("[data-detail-title]", detailDialog).textContent = evidence.evidenceTitle;
      $("[data-detail-meta]", detailDialog).textContent = `${sourceLabel(evidence.sourceType)} · ${formatDate(evidence.createdAt)}`;
      const facts = $("[data-detail-facts]", detailDialog);
      facts.replaceChildren();
      appendFact(facts, "Description", evidence.description || "No description");
      appendFact(facts, "SOS Request", evidence.sosRequestId);
      appendFact(facts, "Files", String(evidence.attachments?.length ?? 0));
      appendFact(facts, "Version", String(evidence.versionNumber));
      const versions = $("[data-version-list]", detailDialog);
      versions.replaceChildren(...activeDetail.versionHistory.map((version) => {
        const item = element("li");
        item.append(element("span", "", `Version ${version.versionNumber} · ${version.versionStatus}`), element("time", "", formatDate(version.createdAt)));
        return item;
      }));
      $("[data-detail-error]", detailDialog).hidden = true;
      detailDialog.showModal();
      void renderMedia(evidence.attachments || []);
    } catch (failure) {
      if (failure?.name !== "AbortError") showPageError(failure, "Could not open Evidence details.");
    }
  }

  for (const dialog of [pinDialog, pinManageDialog, detailDialog]) {
    dialog.querySelectorAll("[data-close], [data-cancel]").forEach((button) => button.addEventListener("click", () => {
      if (dialog === pinDialog) cancelPin(); else closeDialog(dialog);
    }));
    dialog.addEventListener("cancel", (event) => {
      if (dialog === pinDialog && pinRequest) { event.preventDefault(); cancelPin(); }
    });
  }
  pinDialog.addEventListener("close", () => { if (pinRequest) cancelPin(); });
  detailDialog.addEventListener("close", clearMedia);
  $("[data-pin-form]", pinDialog).addEventListener("submit", submitPin);
  $("[data-pin-manage-form]", pinManageDialog).addEventListener("submit", submitPinManager);
  $("[data-pin-manage]").addEventListener("click", openPinManager);
  $("[data-lock]").addEventListener("click", () => {
    currentPin = null;
    activeDetail = null;
    clearMedia();
    renderAccess();
  });
  $("[data-retry]").addEventListener("click", load);
  search.addEventListener("input", renderList);
  void load();
}
