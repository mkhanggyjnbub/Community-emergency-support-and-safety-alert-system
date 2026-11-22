import { reportService } from "../services/reportService.js?v=20261119.2";
const LABELS = { checkpoint: "Checkpoint", dangerous_route: "Dangerous route", danger_zone: "Danger zone", sos: "SOS request", comment: "Comment" };
function node(tag, cls, text) {
  const el = document.createElement(tag); if (cls) el.className = cls;
  if (text !== undefined) el.textContent = text; return el;
}
export function createReportButton(target, session, { sidebar = false } = {}) {
  if (session?.loginType !== "USER" || !["Customer", "Supporter"].includes(session?.role)) return null;
  if (target.targetType === "sos" && session.role !== "Supporter") return null;
  const button = node("button", sidebar ? "map-report-trigger" : "report-open-button", "⚑");
  button.type = "button"; button.title = `Report ${LABELS[target.targetType] || 'item'}`;
  button.setAttribute("aria-label", button.title);
  button.addEventListener("click", () => openReportForm(target, button));
  return button;
}
export function openReportForm(target, trigger) {
  const dialog = node("dialog", "report-dialog");
  dialog.setAttribute("aria-label", "Submit a report");
  const form = node("form", "report-form");
  const header = node("header", "report-form__header");
  const heading = node("div");
  heading.append(node("span", "report-form__eyebrow", "COMMUNITY SAFETY"), node("h2", "", "Submit a report"));
  const close = node("button", "report-form__close", "×"); close.type = "button"; close.setAttribute("aria-label", "Close report form");
  header.append(heading, close);
  const body = node("div", "report-form__body");
  body.append(node("p", "report-form__intro", "Select a violation behavior, then describe what happened. Your report will be reviewed by the responsible moderation team."));
  const accessNotice = node("p", "report-form__access-notice");
  accessNotice.hidden = true;
  body.append(accessNotice);
  const summary = node("div", "report-form__target");
  summary.append(node("span", "", LABELS[target.targetType] || "Item"), node("strong", "", target.name || LABELS[target.targetType]));
  body.append(summary);
  const behaviorLabel = node("label", "report-form__label", "Violation behavior *");
  const behaviorSelect = node("select", "report-form__behavior"); behaviorSelect.required = true; behaviorSelect.disabled = true;
  behaviorSelect.setAttribute("aria-label", "Violation behavior");
  const behaviorHelp = node("p", "report-form__hint"); behaviorHelp.setAttribute("aria-live", "polite");
  const retryBehaviors = node("button", "report-form__retry", "Retry violation behaviors"); retryBehaviors.type = "button"; retryBehaviors.hidden = true;
  behaviorLabel.append(behaviorSelect); body.append(behaviorLabel, behaviorHelp, retryBehaviors);
  let behaviors = [], loadingBehaviors = false;
  const selectedBehavior = () => behaviors.find(item => item.behaviorId === behaviorSelect.value);
  const reasonLabel = node("label", "report-form__label", "Reason for reporting *");
  const reason = node("textarea", "report-form__reason"); reason.required = true; reason.disabled = true; reason.maxLength = 1000; reason.rows = 4;
  reason.placeholder = "Describe the issue clearly…"; reasonLabel.append(reason);
  const count = node("span", "report-form__count", "0 / 1000");
  function updateCount() {
    const selected = selectedBehavior();
    const limit = selected ? Math.max(0, 1000 - selected.behaviorName.trim().length - 3) : 1000;
    reason.maxLength = limit;
    count.textContent = `${reason.value.length} / ${limit}`;
    reason.setCustomValidity(reason.value.length > limit ? "Shorten the description to fit the selected violation behavior." : "");
  }
  reason.addEventListener("input", updateCount);
  body.append(reasonLabel, count);
  let camera, capture, remove, video, stop, selectedImage = null, previewUrl, stream;
  let openingCamera = false;
  function stopCamera() {
    stream?.getTracks().forEach(track => track.stop());
    stream = null;
    if (video) { video.srcObject = null; video.hidden = true; }
    if (capture) capture.hidden = true;
    if (stop) stop.hidden = true;
  }
  if (target.targetType !== "comment") {
    const photoLabel = node("p", "report-form__label", "Photo (optional)");
    camera = node("button", "report-form__camera", "Take a photo"); camera.type = "button";
    video = node("video", "report-form__video"); video.autoplay = true; video.muted = true; video.playsInline = true; video.hidden = true;
    capture = node("button", "report-form__camera", "Capture photo"); capture.type = "button"; capture.hidden = true;
    stop = node("button", "report-form__remove", "Cancel camera"); stop.type = "button"; stop.hidden = true;
    const preview = node("img", "report-form__preview"); preview.hidden = true; preview.alt = "Captured report photo";
    remove = node("button", "report-form__remove", "Remove photo"); remove.type = "button"; remove.hidden = true;
    function hideCamera() { stopCamera(); video.srcObject = null; video.hidden = true; capture.hidden = true; stop.hidden = true; }
    remove.addEventListener("click", () => {
      if (previewUrl) URL.revokeObjectURL(previewUrl);
      previewUrl = null; selectedImage = null; preview.hidden = true; remove.hidden = true; preview.removeAttribute("src");
    });
    stop.addEventListener("click", hideCamera);
    camera.addEventListener("click", async () => {
      if (openingCamera || busy || submitted || !selectedBehavior()) return;
      if (!navigator.mediaDevices?.getUserMedia) {
        status.textContent = "Camera access is unavailable. Open this site using HTTPS or localhost on a device with a camera.";
        return;
      }
      openingCamera = true; camera.disabled = true; status.textContent = "";
      try {
        hideCamera();
        const nextStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: "environment" }, width: { ideal: 1280 }, height: { ideal: 960 } }, audio: false });
        if (!dialog.isConnected || busy || submitted) { nextStream.getTracks().forEach(track => track.stop()); return; }
        stream = nextStream; video.srcObject = stream; video.hidden = false;
        await video.play(); capture.hidden = false; stop.hidden = false;
      } catch {
        hideCamera(); status.textContent = "Unable to open the camera. Allow camera access and check that a camera is connected.";
      } finally { openingCamera = false; camera.disabled = busy || submitted || !selectedBehavior(); }
    });
    capture.addEventListener("click", async () => {
      if (busy || submitted || !stream || !video.videoWidth) return;
      capture.disabled = true;
      try {
        const canvas = document.createElement("canvas");
        const scale = Math.min(1, 1600 / Math.max(video.videoWidth, video.videoHeight));
        canvas.width = Math.round(video.videoWidth * scale); canvas.height = Math.round(video.videoHeight * scale);
        canvas.getContext("2d").drawImage(video, 0, 0, canvas.width, canvas.height);
        const blob = await new Promise(resolve => canvas.toBlob(resolve, "image/jpeg", 0.85));
        if (!dialog.isConnected || busy || submitted) return;
        if (!blob || !blob.size || blob.size > 5 * 1024 * 1024) throw new Error("capture");
        selectedImage = new File([blob], "report-camera.jpg", { type: "image/jpeg" });
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        previewUrl = URL.createObjectURL(selectedImage); preview.src = previewUrl; preview.hidden = false; remove.hidden = false;
        camera.textContent = "Retake photo"; status.textContent = ""; hideCamera();
      } catch { status.textContent = "Unable to capture the photo. Please try again."; }
      finally { capture.disabled = false; }
    });
    body.append(photoLabel, camera, node("small", "report-form__hint", "Use your camera to take a photo. Existing images cannot be selected."), video, capture, stop, preview, remove);
  }
  if (target.targetType === "sos") body.append(node("p", "report-form__hint", "Only Supporters who participated in this rescue can report it, once resolved or 15 minutes after it was triggered. A dispatcher reviews these reports."));
  const status = node("p", "report-form__status"); status.setAttribute("role", "status"); status.setAttribute("aria-live", "polite"); body.append(status);
  const footer = node("footer", "report-form__footer");
  const cancel = node("button", "report-form__cancel", "Cancel"); cancel.type = "button";
  const submit = node("button", "report-form__submit", "Submit report"); submit.type = "submit";
  footer.append(cancel, submit); form.append(header, body, footer); dialog.append(form);
  let busy = false, submitted = false;
  function updateBehavior() {
    const selected = selectedBehavior();
    reason.disabled = !selected || busy || submitted;
    submit.disabled = !selected || busy || submitted;
    behaviorSelect.disabled = loadingBehaviors || !behaviors.length || busy || submitted;
    if (camera) camera.disabled = !selected || busy || submitted || openingCamera;
    behaviorHelp.textContent = selected?.description || (behaviors.length ? "Select the behavior that best describes this report." : "");
    updateCount();
  }
  async function loadReportAccess() {
    try {
      const decision = await reportService.getSubmissionAccess();
      if (!dialog.isConnected) return null;
      if (decision.isAllowed === false) {
        accessNotice.textContent = decision.message || "Reporting is unavailable at your current credibility level.";
        accessNotice.dataset.mode = "deny";
        accessNotice.hidden = false;
      } else if (decision.accessMode === "RateLimit") {
        accessNotice.textContent = `Limited reporting: ${decision.remaining} of ${decision.limit} submissions remain in your rolling ${decision.windowMinutes}-minute window. Current credibility: ${decision.score}. Serious SOS or critical-safety reports are always accepted.`;
        accessNotice.dataset.mode = "limit";
        accessNotice.hidden = false;
      } else if (decision.accessMode === "RequireReview") {
        accessNotice.textContent = `Review required: submitted reports enter the moderation queue. ${decision.remaining} of ${decision.limit} standard submissions remain in your rolling ${decision.windowMinutes}-minute window. Current credibility: ${decision.score}. Serious SOS or critical-safety reports are always accepted.`;
        accessNotice.dataset.mode = "review";
        accessNotice.hidden = false;
      } else {
        accessNotice.textContent = `Reporting available: ${decision.remaining} of ${decision.limit} submissions remain in your rolling ${decision.windowMinutes}-minute window.`;
        accessNotice.dataset.mode = "allow";
        accessNotice.hidden = false;
      }
      return decision;
    } catch {
      // The backend remains authoritative if this optional UI status cannot load.
      return null;
    }
  }
  behaviorSelect.addEventListener("change", () => { updateBehavior(); status.textContent = ""; });
  async function loadBehaviors() {
    if (loadingBehaviors || busy || submitted) return;
    loadingBehaviors = true; behaviorSelect.disabled = true; submit.disabled = true; reason.disabled = true;
    if (camera) camera.disabled = true;
    retryBehaviors.hidden = true; behaviorHelp.textContent = "Loading violation behaviors…";
    behaviorSelect.replaceChildren(new Option("Loading violation behaviors…", ""));
    try {
      const result = await reportService.getBehaviors();
      if (!dialog.isConnected) return;
      behaviors = result;
      behaviorSelect.replaceChildren(new Option("Select a violation behavior", ""));
      for (const item of behaviors) behaviorSelect.append(new Option(item.behaviorName, item.behaviorId));
      loadingBehaviors = false; updateBehavior();
      if (!behaviors.length) { behaviorHelp.textContent = "No active violation behaviors are available. Please try again later."; retryBehaviors.hidden = false; }
    } catch {
      if (!dialog.isConnected) return;
      behaviors = []; behaviorSelect.replaceChildren(new Option("Violation behaviors unavailable", ""));
      behaviorHelp.textContent = "Could not load violation behaviors. Retry before submitting your report."; retryBehaviors.hidden = false;
    } finally { loadingBehaviors = false; }
  }
  retryBehaviors.addEventListener("click", loadBehaviors);
  function dismiss() { if (!busy) dialog.close(); }
  close.addEventListener("click", dismiss); cancel.addEventListener("click", dismiss);
  dialog.addEventListener("cancel", event => { if (busy) event.preventDefault(); });
  dialog.addEventListener("close", () => { if (previewUrl) URL.revokeObjectURL(previewUrl); stopCamera(); dialog.remove(); if (trigger?.isConnected) trigger.focus(); }, { once: true });
  form.addEventListener("submit", async event => {
    event.preventDefault(); if (busy || submitted) return;
    if (!selectedBehavior()) { status.textContent = "Select a violation behavior before submitting your report."; return; }
    if (!reason.value.trim()) { reason.setCustomValidity("Enter a reason for reporting."); reason.reportValidity(); reason.setCustomValidity(""); return; }
    busy = true; behaviorSelect.disabled = true; submit.disabled = true; cancel.disabled = true; close.disabled = true; reason.disabled = true; stopCamera(); if (camera) camera.disabled = true; if (capture) capture.disabled = true; if (remove) remove.disabled = true;
    submit.textContent = "Submitting…"; status.textContent = "";
    try {
      const result = await reportService.submit({ ...target, behaviorId: behaviorSelect.value, reason: reason.value, image: selectedImage });
      submitted = true;
      const currentAccess = await loadReportAccess();
      const outcome = result?.status === "valid"
        ? "Your report has been submitted and automatically approved."
        : result?.status === "invalid"
          ? "Your report was submitted and automatically marked invalid."
          : "Your report has been submitted and is pending review.";
      const accessSummary = currentAccess?.accessMode === "RequireReview"
        ? ` Your current credibility level requires moderator review. ${currentAccess.remaining} of ${currentAccess.limit} standard submissions remain in the current ${currentAccess.windowMinutes}-minute window.`
        : currentAccess?.accessMode === "RateLimit"
          ? ` ${currentAccess.remaining} of ${currentAccess.limit} submissions remain in your rolling ${currentAccess.windowMinutes}-minute window.`
          : currentAccess
            ? ` ${currentAccess.remaining} of ${currentAccess.limit} submissions remain in the current ${currentAccess.windowMinutes}-minute window.`
            : "";
      status.textContent = `${outcome}${accessSummary}`;
      status.classList.add("is-success");
      submit.hidden = true; cancel.textContent = "Done";
    } catch (error) {
      status.textContent = error.message || "Unable to submit your report. Please try again.";
      void loadReportAccess();
    }
    finally { busy = false; submit.disabled = false; cancel.disabled = false; close.disabled = false; reason.disabled = submitted; if (camera) camera.disabled = submitted || openingCamera; if (capture) capture.disabled = submitted; if (remove) remove.disabled = submitted; submit.textContent = "Submit report"; updateBehavior(); }
  });
  document.body.append(dialog); dialog.showModal(); void loadBehaviors(); void loadReportAccess(); behaviorSelect.focus();
  return dialog;
}
