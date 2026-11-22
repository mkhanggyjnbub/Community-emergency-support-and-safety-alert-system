const TONES = new Set(["danger", "warning", "success", "info"]);

function node(documentRef, tag, className, text) {
  const element = documentRef.createElement(tag);
  if (className) element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

export function createSystemDialog({
  title = "Please confirm",
  message = "",
  detail = "",
  confirmLabel = "Confirm",
  cancelLabel = "Cancel",
  tone = "info",
  dismissible = true,
} = {}, documentRef = document) {
  const safeTone = TONES.has(tone) ? tone : "info";
  const dialog = node(documentRef, "dialog", `system-dialog system-dialog--${safeTone}`);
  const form = node(documentRef, "form", "system-dialog__panel");
  form.method = "dialog";

  const heading = node(documentRef, "div", "system-dialog__heading");
  const icon = node(documentRef, "span", "system-dialog__icon", safeTone === "success" ? "✓" : "!");
  icon.setAttribute("aria-hidden", "true");
  const copy = node(documentRef, "div", "system-dialog__copy");
  const titleElement = node(documentRef, "h2", "system-dialog__title", title);
  titleElement.id = `system-dialog-title-${Math.random().toString(36).slice(2)}`;
  copy.append(titleElement);
  if (message) copy.append(node(documentRef, "p", "system-dialog__message", message));
  heading.append(icon, copy);
  form.append(heading);

  if (detail) form.append(node(documentRef, "p", "system-dialog__detail", detail));

  const actions = node(documentRef, "div", "system-dialog__actions");
  if (dismissible) {
    const cancel = node(documentRef, "button", "system-dialog__button system-dialog__button--secondary", cancelLabel);
    cancel.type = "submit";
    cancel.value = "cancel";
    actions.append(cancel);
  }
  const confirm = node(documentRef, "button", "system-dialog__button system-dialog__button--primary", confirmLabel);
  confirm.type = "submit";
  confirm.value = "confirm";
  actions.append(confirm);
  form.append(actions);

  dialog.setAttribute("aria-labelledby", titleElement.id);
  dialog.append(form);
  form.addEventListener("submit", (event) => {
    const value = event.submitter?.value;
    if (!value) return;
    event.preventDefault();
    dialog.close(value);
  });
  dialog.addEventListener("cancel", (event) => {
    if (!dismissible) event.preventDefault();
  });
  return dialog;
}

function mountDialog(dialog, documentRef, focusSelector, mapResult) {
  const activeElement = documentRef.activeElement;
  if (typeof dialog.close !== "function") {
    dialog.close = (value = "") => {
      dialog.returnValue = value;
      dialog.removeAttribute("open");
      dialog.dispatchEvent(new documentRef.defaultView.Event("close"));
    };
  }
  documentRef.body.append(dialog);
  return new Promise((resolve) => {
    dialog.addEventListener("close", () => {
      const confirmed = dialog.returnValue === "confirm";
      dialog.remove();
      if (activeElement?.isConnected && typeof activeElement.focus === "function") activeElement.focus();
      resolve(mapResult(confirmed));
    }, { once: true });
    if (typeof dialog.showModal === "function") dialog.showModal();
    else {
      dialog.setAttribute("open", "");
      if (!dialog.querySelector(".system-dialog__button--secondary")) {
        queueMicrotask(() => { if (dialog.isConnected) dialog.close("confirm"); });
      }
    }
    dialog.querySelector(focusSelector)?.focus();
  });
}

function openDialog(options, documentRef = document) {
  if (!documentRef?.body || typeof documentRef.createElement !== "function") return Promise.resolve(true);
  const dialog = createSystemDialog(options, documentRef);
  return mountDialog(
    dialog,
    documentRef,
    options.dismissible === false ? ".system-dialog__button--primary" : ".system-dialog__button--secondary",
    (confirmed) => confirmed,
  );
}

export function confirmAction(options = {}, documentRef = document) {
  return openDialog({ tone: "danger", confirmLabel: "Confirm", ...options }, documentRef);
}

export function showNotice(options = {}, documentRef = document) {
  return openDialog({
    title: "Notice",
    confirmLabel: "Got it",
    tone: "info",
    dismissible: false,
    ...options,
  }, documentRef);
}

function getToastRegion(documentRef) {
  let region = documentRef.querySelector(".system-toast-region");
  if (region) return region;
  region = node(documentRef, "section", "system-toast-region");
  region.setAttribute("aria-label", "System messages");
  region.setAttribute("aria-live", "polite");
  region.setAttribute("aria-relevant", "additions");
  documentRef.body.append(region);
  return region;
}

export function showToast({
  title = "Done",
  message = "",
  tone = "success",
  duration = 3600,
} = {}, documentRef = document) {
  if (!documentRef?.body || typeof documentRef.createElement !== "function") return null;
  const safeTone = TONES.has(tone) ? tone : "info";
  const toast = node(documentRef, "article", `system-toast system-toast--${safeTone}`);
  toast.setAttribute("role", safeTone === "danger" ? "alert" : "status");

  const icon = node(documentRef, "span", "system-toast__icon", safeTone === "success" ? "\u2713" : "!");
  icon.setAttribute("aria-hidden", "true");
  const copy = node(documentRef, "div", "system-toast__copy");
  copy.append(node(documentRef, "strong", "system-toast__title", title));
  if (message) copy.append(node(documentRef, "p", "system-toast__message", message));
  const closeButton = node(documentRef, "button", "system-toast__close", "\u00d7");
  closeButton.type = "button";
  closeButton.setAttribute("aria-label", "Dismiss notification");
  const progress = node(documentRef, "span", "system-toast__progress");
  progress.setAttribute("aria-hidden", "true");
  toast.append(icon, copy, closeButton, progress);

  const region = getToastRegion(documentRef);
  region.append(toast);
  const view = documentRef.defaultView;
  const show = () => toast.classList.add("is-visible");
  if (typeof view?.requestAnimationFrame === "function") view.requestAnimationFrame(show);
  else view?.setTimeout?.(show, 0);

  let timer = null;
  let closed = false;
  const close = () => {
    if (closed) return;
    closed = true;
    if (timer !== null) view?.clearTimeout?.(timer);
    toast.classList.remove("is-visible");
    toast.classList.add("is-leaving");
    const remove = () => {
      toast.remove();
      if (!region.childElementCount) region.remove();
    };
    if (view?.matchMedia?.("(prefers-reduced-motion: reduce)").matches) remove();
    else view?.setTimeout?.(remove, 220);
  };

  closeButton.addEventListener("click", close);
  const timeout = Number(duration);
  if (Number.isFinite(timeout) && timeout > 0) {
    progress.style.animationDuration = `${timeout}ms`;
    timer = view?.setTimeout?.(close, timeout) ?? null;
  } else {
    progress.hidden = true;
  }
  return { element: toast, close };
}

export function promptAction({
  label = "Reason",
  placeholder = "Add a short explanation",
  value = "",
  ...options
} = {}, documentRef = document) {
  const dialog = createSystemDialog({
    tone: "warning",
    confirmLabel: "Continue",
    ...options,
  }, documentRef);
  const field = node(documentRef, "label", "system-dialog__field");
  field.append(node(documentRef, "span", "system-dialog__label", label));
  const input = node(documentRef, "textarea", "system-dialog__input");
  input.rows = 3;
  input.maxLength = 500;
  input.required = true;
  input.placeholder = placeholder;
  input.value = value;
  field.append(input);
  dialog.querySelector(".system-dialog__actions").before(field);
  return mountDialog(dialog, documentRef, ".system-dialog__input", (confirmed) => confirmed ? input.value.trim() : null);
}
