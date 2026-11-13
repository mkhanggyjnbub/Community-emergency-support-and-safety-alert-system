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

function phoneHref(value) {
  const phone = String(value || "").trim().replace(/[^\d+*#]/g, "");
  return phone ? `tel:${phone}` : null;
}

function canOpenPhoneDialer() {
  if (navigator.userAgentData?.mobile === true) return true;
  return /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent || "");
}

async function copyPhoneNumber(phone) {
  if (navigator.clipboard?.writeText) {
    await navigator.clipboard.writeText(phone);
    return;
  }
  const field = document.createElement("textarea");
  field.value = phone;
  field.setAttribute("readonly", "");
  field.style.position = "fixed";
  field.style.opacity = "0";
  document.body.append(field);
  field.select();
  const copied = document.execCommand("copy");
  field.remove();
  if (!copied) throw new Error("Copy is unavailable.");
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
  const title = element("h2", "", "Create Additional Rescue Request");
  title.id = "rescueDetailAdditionalTitle";
  const context = element("p", "rescue-additional-dialog__context");
  const fieldset = element("fieldset", "rescue-additional-dialog__options");
  fieldset.append(element("legend", "", "Send request to"));
  [
    ["supporters", "Nearby Supporters"],
    ["dispatcher", "Dispatcher"],
    ["both", "Supporters and Dispatcher"],
  ].forEach(([value, label], index) => {
    const option = element("label", "rescue-additional-dialog__option");
    const input = document.createElement("input");
    input.type = "radio";
    input.name = "additionalAudience";
    input.value = value;
    input.checked = index === 0;
    option.append(input, element("strong", "", label));
    fieldset.append(option);
  });
  const feedback = element("p", "rescue-additional-dialog__feedback");
  feedback.setAttribute("role", "alert");
  const actions = element("div", "rescue-additional-dialog__actions");
  const cancel = element("button", "rescue-additional-dialog__cancel", "Cancel");
  cancel.type = "button";
  const submit = element("button", "rescue-additional-dialog__submit", "Send request");
  submit.type = "submit";
  actions.append(cancel, submit);
  form.append(title, context, fieldset, feedback, actions);
  dialog.append(form);
  document.body.append(dialog);
  return { dialog, form, context, feedback, cancel, submit };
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
  onCall,
  onCompletion,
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
  const callHref = phoneHref(phone);
  const contact = element("div", "rescue-detail__contact");
  contact.append(element("span", "", phone || "Phone number unavailable"));
  if (callHref) {
    const directCall = canOpenPhoneDialer();
    const call = element(
      "button",
      "rescue-detail__call",
      directCall ? "Call now" : "Copy phone number",
    );
    call.type = "button";
    call.setAttribute(
      "aria-label",
      directCall
        ? `Call ${detail.requesterName || "Customer"} at ${phone}`
        : `Copy ${detail.requesterName || "Customer"} phone number ${phone}`,
    );
    call.addEventListener("click", onCall);
    contact.append(call);
  }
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
  if (hasCoordinates(detail)) {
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
      "Create Additional Rescue Request",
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
    actions.append(additional, completion);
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
  let detail;
  let actionFeedback;
  let additionalBusy = false;
  let completionBusy = false;
  let previewUrl;

  const rerender = () => renderDetail(root, detail, {
    onAdditional: openAdditional,
    onCall: callCustomer,
    onCompletion: openCompletion,
    feedback: actionFeedback,
  });

  function openAdditional() {
    if (!detail || additionalBusy) return;
    additionalDialog.form.reset();
    additionalDialog.context.textContent = `Request more help for ${detail.requesterName || "this rescue"}.`;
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

  async function callCustomer() {
    const phone = String(detail?.requesterPhoneNumber || "").trim();
    const href = phoneHref(phone);
    if (!href) return;
    if (canOpenPhoneDialer()) {
      try {
        window.location.assign(href);
        return;
      } catch {
        // Fall back to copying when the browser has no registered phone handler.
      }
    }
    try {
      await copyPhoneNumber(phone);
      actionFeedback = {
        tone: "success",
        message: `Phone number ${phone} copied. Paste it into your calling app.`,
      };
    } catch {
      actionFeedback = {
        tone: "error",
        message: `Copy failed. Use this number: ${phone}.`,
      };
    }
    rerender();
  }

  additionalDialog.cancel.addEventListener("click", () => additionalDialog.dialog.close());
  additionalDialog.form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (!detail || additionalBusy) return;
    const data = new FormData(additionalDialog.form);
    const audience = String(data.get("additionalAudience") || "");
    additionalBusy = true;
    additionalDialog.cancel.disabled = true;
    additionalDialog.submit.disabled = true;
    additionalDialog.feedback.textContent = "Sending request...";
    try {
      const result = await rescues.createAdditionalRequest(detail.rescueRequestId, audience);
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

  const load = async () => {
    root.setAttribute("aria-busy", "true");
    renderState(root, "Loading rescue details", "Please wait a moment.");
    try {
      detail = await rescues.getDetail(rescueRequestId);
      rerender();
    } catch (error) {
      renderState(
        root,
        "Could not load rescue details",
        error?.message || "Please try again.",
        () => void load(),
      );
    } finally {
      root.setAttribute("aria-busy", "false");
    }
  };

  await load();
}
