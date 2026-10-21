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
    if (failure?.retryAfter) return `Thao tác quá nhanh. Vui lòng thử lại sau ${failure.retryAfter} giây.`;
    if (failure?.status === 401) return "PIN không đúng hoặc phiên bảo vệ đã hết hạn.";
    if (failure?.status === 403) return "Tài khoản không có quyền truy cập Evidence.";
    if (failure?.status >= 500 || /^API request failed/i.test(failure?.message || "")) return fallback;
    return failure?.message || fallback;
  }

  function formatDate(value) {
    const date = new Date(value);
    return Number.isNaN(date.valueOf()) ? "—" : new Intl.DateTimeFormat("vi-VN", {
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
    return source === "SOS" ? "Từ SOS" : "Thủ công";
  }

  function showPageError(failure, fallback = "Không thể tải Evidence. Vui lòng thử lại.") {
    $("[data-error-message]").textContent = dataError(failure, fallback);
    error.hidden = false;
  }

  function renderAccess() {
    const banner = $("[data-access-status]");
    const title = $("[data-access-title]");
    const description = $("[data-access-description]");
    const lock = $("[data-lock]");
    if (!access?.hasPin) {
      banner.dataset.state = "disabled";
      title.textContent = "Evidence chưa có PIN bảo vệ";
      description.textContent = "Hãy thiết lập PIN trên ứng dụng di động trước khi xem chi tiết trên web.";
    } else if (!access.isEnabled) {
      banner.dataset.state = "disabled";
      title.textContent = "Evidence đang tắt";
      description.textContent = "Hãy bật lại Evidence trên ứng dụng di động để xem tệp trên web.";
    } else if (!currentPin) {
      banner.dataset.state = "locked";
      title.textContent = "Danh sách đang ở chế độ an toàn";
      description.textContent = "Tên và thời gian vẫn hiển thị; nhập PIN khi cần xem tệp hoặc chi tiết.";
    } else {
      banner.dataset.state = "unlocked";
      title.textContent = "Evidence đã mở khóa trong phiên này";
      description.textContent = "Web chỉ cho phép xem; PIN sẽ bị xóa khi tải lại hoặc rời trang.";
    }
    lock.hidden = !currentPin;
  }

  function renderList() {
    const query = search.value.trim().toLocaleLowerCase("vi");
    const filtered = items.filter((item) => !query || [item.evidenceTitle, item.description]
      .some((value) => value?.toLocaleLowerCase("vi").includes(query)));
    $("[data-list-count]").textContent = `${filtered.length} Evidence`;
    list.replaceChildren();
    for (const item of filtered) {
      const row = document.createElement("tr");
      const identityCell = document.createElement("td");
      const identity = element("div", "evidence__identity");
      const open = element("button", "", item.evidenceTitle);
      open.type = "button";
      open.addEventListener("click", () => void openDetail(item.evidenceGroupId));
      identity.append(open, element("small", "", item.description || "Không có mô tả"));
      identityCell.append(identity);
      const source = element("td", "evidence__source", sourceLabel(item.sourceType));
      const attachments = element("td", "evidence__number", `${item.attachments?.length ?? 0} tệp`);
      const created = element("td", "evidence__number", formatDate(item.createdAt));
      const actionCell = document.createElement("td");
      const action = element("button", "evidence__row-action", "Xem");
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
      $("h2", empty).textContent = "Không tìm thấy Evidence";
      $("p", empty).textContent = "Thử một từ khóa khác trong tên hoặc mô tả.";
    } else {
      $("h2", empty).textContent = "Chưa có Evidence";
      $("p", empty).textContent = "Evidence được tạo từ ứng dụng di động sẽ xuất hiện tại đây.";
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
    if (!access?.hasPin) throw new Error("Evidence chưa có PIN. Hãy thiết lập PIN trên ứng dụng di động.");
    if (!access.isEnabled) throw new Error("Evidence đang tắt. Hãy bật lại trên ứng dụng di động.");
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
      dialogError.textContent = dataError(failure, "Không thể xác minh PIN. Vui lòng thử lại.");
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
      container.append(element("p", "", "Evidence này không có tệp đính kèm."));
      return;
    }
    for (const attachment of attachments) {
      const frame = element("div", "evidence-detail__media-item", "Đang tải tệp…");
      container.append(frame);
      try {
        const blob = await evidenceService.download(attachment.fileUrl, currentPin);
        if (revision !== mediaRevision) return;
        const url = URL.createObjectURL(blob);
        objectUrls.push(url);
        const media = document.createElement(attachment.mediaType === "audio" ? "audio" : "img");
        media.src = url;
        if (media.tagName === "AUDIO") media.controls = true;
        else media.alt = activeDetail?.activeVersion?.evidenceTitle || "Tệp Evidence";
        frame.replaceChildren(media, element("small", "", formatBytes(attachment.fileSizeBytes)));
      } catch (failure) {
        frame.textContent = dataError(failure, "Không thể tải tệp này.");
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
      appendFact(facts, "Mô tả", evidence.description || "Không có mô tả");
      appendFact(facts, "Yêu cầu SOS", evidence.sosRequestId);
      appendFact(facts, "Số tệp", String(evidence.attachments?.length ?? 0));
      appendFact(facts, "Phiên bản", String(evidence.versionNumber));
      const versions = $("[data-version-list]", detailDialog);
      versions.replaceChildren(...activeDetail.versionHistory.map((version) => {
        const item = element("li");
        item.append(element("span", "", `Phiên bản ${version.versionNumber} · ${version.versionStatus}`), element("time", "", formatDate(version.createdAt)));
        return item;
      }));
      $("[data-detail-error]", detailDialog).hidden = true;
      detailDialog.showModal();
      void renderMedia(evidence.attachments || []);
    } catch (failure) {
      if (failure?.name !== "AbortError") showPageError(failure, "Không thể mở chi tiết Evidence.");
    }
  }

  for (const dialog of [pinDialog, detailDialog]) {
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
