import { rescueService } from "../services/rescueService.js";

const RESCUE_PAGE = new URL("../../pages/rescue/rescue-management.html", import.meta.url);
const MAP_PAGE = new URL("../../pages/map/map.html", import.meta.url);
const ACTIVE_SUPPORT_STATUSES = new Set(["accepted", "en_route", "arrived"]);

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function readable(value) {
  const text = String(value || "unknown").replaceAll("_", " ");
  return `${text.charAt(0).toUpperCase()}${text.slice(1)}`;
}

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? "Unavailable"
    : date.toLocaleString([], { dateStyle: "medium", timeStyle: "short" });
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
  const parts = String(name || "Community member").trim().split(/\s+/).filter(Boolean);
  return parts.slice(0, 2).map((part) => part[0]).join("").toUpperCase() || "CM";
}

function hasCoordinates(detail) {
  if (detail?.latitude == null || detail?.longitude == null) return false;
  const latitude = Number(detail.latitude);
  const longitude = Number(detail.longitude);
  return Number.isFinite(latitude) && latitude >= -90 && latitude <= 90
    && Number.isFinite(longitude) && longitude >= -180 && longitude <= 180;
}

function isActive(detail) {
  const supportStatus = String(detail?.supportStatus || "").toLowerCase();
  const sosStatus = String(detail?.sosStatus || "").toLowerCase();
  return ACTIVE_SUPPORT_STATUSES.has(supportStatus)
    && ["pending", "active"].includes(sosStatus);
}

function detailRow(label, value) {
  const wrapper = element("div", "rescue-detail__fact");
  wrapper.append(element("dt", "", label), element("dd", "", value));
  return wrapper;
}

function requesterAvatar(detail) {
  const frame = element("div", "rescue-detail__avatar");
  const fallback = element("span", "", initials(detail.requesterName));
  const source = safeImageUrl(detail.requesterAvatarUrl);
  if (!source) {
    frame.append(fallback);
    return frame;
  }

  const image = document.createElement("img");
  image.src = source;
  image.alt = `${detail.requesterName || "Customer"} profile photo`;
  image.loading = "lazy";
  image.addEventListener("error", () => frame.replaceChildren(fallback), { once: true });
  frame.append(image);
  return frame;
}

function directionsUrl(detail) {
  const url = new URL(MAP_PAGE);
  url.searchParams.set("directionsLat", String(detail.latitude));
  url.searchParams.set("directionsLng", String(detail.longitude));
  url.searchParams.set(
    "directionsLabel",
    `SOS location for ${detail.requesterName || "community member"}`,
  );
  url.searchParams.set("directionsAutoStart", "true");
  return url.href;
}

export { directionsUrl };

function createAdditionalDialog() {
  const dialog = element("dialog", "rescue-additional-dialog");
  dialog.setAttribute("aria-labelledby", "rescueDetailAdditionalTitle");
  const form = element("form", "rescue-additional-dialog__form");
  const title = element("h2", "", "Additional Rescue Requests");
  title.id = "rescueDetailAdditionalTitle";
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

function createCompletionDialog() {
  const dialog = element("dialog", "rescue-completion-dialog");
  dialog.setAttribute("aria-labelledby", "rescueCompletionTitle");
  const form = element("form", "rescue-completion-dialog__form");
  const title = element("h2", "", "Complete support");
  title.id = "rescueCompletionTitle";
  const context = element(
    "p",
    "rescue-completion-dialog__context",
    "Add one photo as evidence for Dispatcher review.",
  );
  const label = element("label", "rescue-completion-dialog__label", "Completion photo");
  const input = document.createElement("input");
  input.type = "file";
  input.name = "image";
  input.accept = "image/jpeg,image/png";
  input.required = true;
  input.setAttribute("capture", "environment");
  label.append(input);
  const preview = document.createElement("img");
  preview.className = "rescue-completion-dialog__preview";
  preview.alt = "Selected completion evidence";
  preview.hidden = true;
  const feedback = element("p", "rescue-completion-dialog__feedback");
  feedback.setAttribute("role", "alert");
  const actions = element("div", "rescue-completion-dialog__actions");
  const cancel = element("button", "rescue-completion-dialog__cancel", "Cancel");
  cancel.type = "button";
  const submit = element("button", "rescue-completion-dialog__submit", "Submit for review");
  submit.type = "submit";
  actions.append(cancel, submit);
  form.append(title, context, label, preview, feedback, actions);
  dialog.append(form);
  document.body.append(dialog);
  return { dialog, form, input, preview, feedback, cancel, submit };
}

function createCancellationDialog() {
  const dialog = element("dialog", "rescue-cancellation-dialog");
  dialog.setAttribute("aria-labelledby", "rescueCancellationTitle");
  const form = element("form", "rescue-cancellation-dialog__form");
  const title = element("h2", "", "Cancel accepted rescue?");
  title.id = "rescueCancellationTitle";
  const context = element(
    "p",
    "rescue-cancellation-dialog__context",
    "Tell the Customer why you cannot continue. The system will immediately look for another Supporter.",
  );
  const label = element("label", "rescue-cancellation-dialog__label", "Reason for cancelling");
  const input = document.createElement("textarea");
  input.name = "reason";
  input.required = true;
  input.maxLength = 500;
  input.rows = 4;
  input.placeholder = "For example: an urgent personal issue came up";
  label.append(input);
  const feedback = element("p", "rescue-cancellation-dialog__feedback");
  feedback.setAttribute("role", "alert");
  const actions = element("div", "rescue-cancellation-dialog__actions");
  const keep = element("button", "rescue-cancellation-dialog__keep", "Keep rescue");
  keep.type = "button";
  const submit = element("button", "rescue-cancellation-dialog__submit", "Cancel rescue");
  submit.type = "submit";
  actions.append(keep, submit);
  form.append(title, context, label, feedback, actions);
  dialog.append(form);
  document.body.append(dialog);
  return { dialog, form, input, feedback, keep, submit };
}

function additionalRequestMessage(result) {
  const supporterCount = Number(result?.supporterRecipientCount) || 0;
  const dispatcherCount = Number(result?.dispatcherRecipientCount) || 0;
  const recipients = [];
  if (supporterCount) recipients.push(`${supporterCount} Supporter${supporterCount === 1 ? "" : "s"}`);
  if (dispatcherCount) recipients.push(`${dispatcherCount} Dispatcher${dispatcherCount === 1 ? "" : "s"}`);
  return recipients.length
    ? `Additional request sent to ${recipients.join(" and ")}.`
    : "Additional request recorded, but no responder is currently available.";
}

function renderDetail(root, detail, {
  onAdditional,
  onCompletion,
  onCancellation,
  feedback,
}) {
  root.replaceChildren();

  const back = element("a", "rescue-detail__back", "Back to Rescue");
  back.href = RESCUE_PAGE.href;

  const header = element("header", "rescue-detail__header");
  const identity = element("div", "rescue-detail__identity");
  const heading = element("div", "rescue-detail__identity-copy");
  heading.append(
    element("p", "rescue-item__eyebrow", "Rescue request details"),
    element("h1", "", detail.requesterName || "Community member"),
  );
  const phone = String(detail.requesterPhoneNumber || "").trim();
  const contact = element("div", "rescue-detail__contact");
  contact.append(element("span", "", phone || "Phone number unavailable"));
  heading.append(contact);
  identity.append(requesterAvatar(detail), heading);
  const status = element("span", "rescue-badge", readable(detail.supportStatus));
  status.dataset.status = String(detail.supportStatus || "unknown").toLowerCase();
  header.append(identity, status);

  const situation = element("section", "rescue-detail__section");
  situation.append(
    element("h2", "", "Situation"),
    element(
      "p",
      "rescue-detail__message",
      detail.message || "No additional message was provided.",
    ),
  );

  const facts = element("dl", "rescue-detail__facts");
  facts.append(
    detailRow("Location updated", formatDate(detail.locationCapturedAt)),
    detailRow("SOS received", formatDate(detail.triggeredAt)),
    detailRow("Support accepted", formatDate(detail.respondedAt || detail.assignedAt)),
    detailRow("Danger level", readable(detail.dangerLevel)),
    detailRow("SOS status", readable(detail.sosStatus)),
    detailRow("Support status", readable(detail.supportStatus)),
  );

  const evidenceUrl = safeImageUrl(detail.completionImageUrl);
  const evidence = evidenceUrl ? element("section", "rescue-detail__section") : null;
  if (evidence) {
    const image = document.createElement("img");
    image.className = "rescue-detail__evidence";
    image.src = evidenceUrl;
    image.alt = "Completion evidence submitted for Dispatcher review";
    image.loading = "lazy";
    evidence.append(element("h2", "", "Completion evidence"), image);
  }

  const actions = element("div", "rescue-detail__actions");
  if (String(detail.supportStatus || "").toLowerCase() !== "cancelled" && hasCoordinates(detail)) {
    const directions = element(
      "a",
      "rescue-detail__action rescue-detail__action--primary",
      "Get directions to SOS location",
    );
    directions.href = directionsUrl(detail);
    actions.append(directions);
  }
  if (isActive(detail)) {
    const additional = element(
      "button",
      "rescue-detail__action",
      "Additional Rescue Requests",
    );
    additional.type = "button";
    additional.addEventListener("click", onAdditional);
    const completion = element(
      "button",
      "rescue-detail__action",
      "Complete support with photo",
    );
    completion.type = "button";
    completion.addEventListener("click", onCompletion);
    const cancellation = element(
      "button",
      "rescue-detail__action rescue-detail__action--danger",
      "Cancel accepted rescue",
    );
    cancellation.type = "button";
    cancellation.addEventListener("click", onCancellation);
    actions.append(additional, completion, cancellation);
  }
  if (feedback) {
    const message = element("p", "rescue-detail__feedback", feedback.message);
    message.dataset.tone = feedback.tone || "";
    message.setAttribute("role", feedback.tone === "error" ? "alert" : "status");
    actions.append(message);
  }

  root.append(back, header, situation, facts);
  if (evidence) root.append(evidence);
  root.append(actions);
}

function renderState(root, title, message, retry) {
  root.replaceChildren();
  const panel = element("section", "rescue-state");
  panel.append(element("strong", "", title), element("p", "", message));
  if (retry) {
    const button = element("button", "rescue-state__retry", "Retry");
    button.type = "button";
    button.addEventListener("click", retry, { once: true });
    panel.append(button);
  }
  root.append(panel);
}

export async function mountRescueDetailPage(root, { rescues = rescueService } = {}) {
  const rescueRequestId = new URLSearchParams(window.location.search)
    .get("rescueRequestId")?.trim();
  if (!rescueRequestId) {
    renderState(
      root,
      "Rescue request unavailable",
      "Return to Rescue and choose a request to view.",
    );
    root.setAttribute("aria-busy", "false");
    return;
  }

  const additionalDialog = createAdditionalDialog();
  const completionDialog = createCompletionDialog();
  const cancellationDialog = createCancellationDialog();
  let detail;
  let actionFeedback;
  let additionalBusy = false;
  let completionBusy = false;
  let cancellationBusy = false;
  let previewUrl;

  const rerender = () => renderDetail(root, detail, {
    onAdditional: openAdditional,
    onCompletion: openCompletion,
    onCancellation: openCancellation,
    feedback: actionFeedback,
  });

  function openAdditional() {
    if (!detail || additionalBusy) return;
    additionalDialog.form.reset();
    additionalDialog.context.textContent = `Nearby eligible Supporters will be invited for ${detail.requesterName || "this rescue"}. A Dispatcher will be notified; assignment happens only after a Supporter accepts.`;
    additionalDialog.feedback.textContent = "";
    additionalDialog.dialog.showModal();
  }

  function resetPreview() {
    if (previewUrl) URL.revokeObjectURL(previewUrl);
    previewUrl = undefined;
    completionDialog.preview.removeAttribute("src");
    completionDialog.preview.hidden = true;
  }

  function openCompletion() {
    if (!detail || completionBusy) return;
    completionDialog.form.reset();
    completionDialog.feedback.textContent = "";
    resetPreview();
    completionDialog.dialog.showModal();
  }

  function openCancellation() {
    if (!detail || cancellationBusy) return;
    cancellationDialog.form.reset();
    cancellationDialog.feedback.textContent = "";
    cancellationDialog.dialog.showModal();
    cancellationDialog.input.focus();
  }

  additionalDialog.cancel.addEventListener("click", () => additionalDialog.dialog.close());
  additionalDialog.form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!detail || additionalBusy) return;
    const data = new FormData(additionalDialog.form);
    const reason = String(data.get("reason") || "");
    const requestedSupporterCount = Number(data.get("requestedSupporterCount"));
    additionalBusy = true;
    additionalDialog.cancel.disabled = true;
    additionalDialog.submit.disabled = true;
    additionalDialog.feedback.textContent = "Sending request...";
    try {
      const result = await rescues.createAdditionalRequest(
        detail.rescueRequestId,
        reason,
        requestedSupporterCount,
      );
      actionFeedback = { tone: "success", message: additionalRequestMessage(result) };
      additionalDialog.dialog.close();
      rerender();
    } catch (error) {
      additionalDialog.feedback.textContent = error?.message || "Could not send the additional request.";
    } finally {
      additionalBusy = false;
      additionalDialog.cancel.disabled = false;
      additionalDialog.submit.disabled = false;
    }
  });

  completionDialog.cancel.addEventListener("click", () => {
    completionDialog.dialog.close();
    resetPreview();
  });
  completionDialog.input.addEventListener("change", () => {
    resetPreview();
    const image = completionDialog.input.files?.[0];
    if (!image) return;
    previewUrl = URL.createObjectURL(image);
    completionDialog.preview.src = previewUrl;
    completionDialog.preview.hidden = false;
  });
  completionDialog.form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const image = completionDialog.input.files?.[0];
    if (!detail || !image || completionBusy) return;
    completionBusy = true;
    completionDialog.cancel.disabled = true;
    completionDialog.submit.disabled = true;
    completionDialog.feedback.textContent = "Submitting evidence...";
    try {
      const result = await rescues.submitCompletion(detail.rescueRequestId, image);
      detail = {
        ...detail,
        supportStatus: result.status,
        completionImageUrl: result.completionImageUrl,
        completionSubmittedAt: result.submittedAt,
      };
      actionFeedback = {
        tone: "success",
        message: "Completion submitted and waiting for Dispatcher review.",
      };
      completionDialog.dialog.close();
      resetPreview();
      rerender();
    } catch (error) {
      completionDialog.feedback.textContent = error?.message || "Could not submit completion evidence.";
    } finally {
      completionBusy = false;
      completionDialog.cancel.disabled = false;
      completionDialog.submit.disabled = false;
    }
  });

  cancellationDialog.keep.addEventListener("click", () => {
    cancellationDialog.dialog.close();
  });
  cancellationDialog.form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!detail || cancellationBusy) return;
    const reason = cancellationDialog.input.value.trim();
    if (!reason) {
      cancellationDialog.feedback.textContent = "Enter a reason before cancelling.";
      cancellationDialog.input.focus();
      return;
    }
    cancellationBusy = true;
    cancellationDialog.keep.disabled = true;
    cancellationDialog.submit.disabled = true;
    cancellationDialog.feedback.textContent = "Cancelling your response...";
    try {
      const result = await rescues.cancelRescue(detail.rescueRequestId, reason);
      detail = {
        ...detail,
        supportStatus: result.status,
        cancelReason: result.cancelReason,
        cancelledAt: result.cancelledAt,
      };
      actionFeedback = {
        tone: "success",
        message: "Response cancelled. The Customer was notified and the system is finding another Supporter.",
      };
      cancellationDialog.dialog.close();
      rerender();
    } catch (error) {
      cancellationDialog.feedback.textContent = error?.message || "Could not cancel this rescue response.";
    } finally {
      cancellationBusy = false;
      cancellationDialog.keep.disabled = false;
      cancellationDialog.submit.disabled = false;
    }
  });

  const load = async ({ silent = false } = {}) => {
    if (!silent) {
      root.setAttribute("aria-busy", "true");
      renderState(root, "Loading rescue details", "Please wait a moment.");
    }
    try {
      detail = await rescues.getDetail(rescueRequestId);
      rerender();
    } catch (error) {
      if (!silent) {
        renderState(
          root,
          "Could not load rescue details",
          error?.message || "Please try again.",
          () => void load(),
        );
      }
    } finally {
      if (!silent) root.setAttribute("aria-busy", "false");
    }
  };

  const realtimeDetailRefresh = (event) => {
    const change = event?.detail || {};
    const changedRescueId = String(change.rescueRequestId || "");
    const changedSosId = String(change.sosRequestId || "");
    if (changedRescueId && changedRescueId !== rescueRequestId) return;
    if (changedSosId && detail?.sosRequestId && changedSosId !== detail.sosRequestId) return;
    void load({ silent: true });
  };
  document.addEventListener("sos:sos-updated", realtimeDetailRefresh);
  document.addEventListener("sos:rescue-status-changed", realtimeDetailRefresh);

  const dispose = () => {
    document.removeEventListener("sos:sos-updated", realtimeDetailRefresh);
    document.removeEventListener("sos:rescue-status-changed", realtimeDetailRefresh);
    additionalDialog.dialog.remove();
    completionDialog.dialog.remove();
    cancellationDialog.dialog.remove();
    resetPreview();
  };
  window.addEventListener("pagehide", dispose, { once: true });
  document.addEventListener("sos:logout", dispose, { once: true });
  await load();
  return dispose;
}
