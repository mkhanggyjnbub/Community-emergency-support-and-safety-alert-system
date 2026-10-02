import { safetyCircleService } from "../services/safetyCircleService.js";

export function mountSafetyCircleJoin(root) {
  const form = root.querySelector("[data-join-form]");
  const codeInput = root.querySelector("[data-join-code]");
  const error = root.querySelector("[data-join-error]");
  const success = root.querySelector("[data-join-success]");
  const submit = root.querySelector("[data-join-submit]");
  const previewPanel = root.querySelector("[data-join-preview]");
  const requestButton = root.querySelector("[data-request-join]");
  const scanner = root.querySelector("[data-scanner]");
  const video = root.querySelector("[data-scan-video]");
  let currentPreview = null;
  let cameraStream = null;
  codeInput.value = new URLSearchParams(window.location.search).get("code") || "";

  function showError(message) {
    error.textContent = message;
    error.hidden = false;
  }

  function stopCamera() {
    cameraStream?.getTracks().forEach((track) => track.stop());
    cameraStream = null;
    video.srcObject = null;
    scanner.hidden = true;
  }

  codeInput.addEventListener("input", () => {
    currentPreview = null;
    previewPanel.hidden = true;
    error.hidden = true;
  });

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const code = codeInput.value.trim();
    error.hidden = true;
    success.hidden = true;
    previewPanel.hidden = true;
    currentPreview = null;
    if (!code) {
      showError("Enter a Safety Circle code.");
      codeInput.focus();
      return;
    }

    submit.disabled = true;
    submit.textContent = "Checking…";
    try {
      currentPreview = await safetyCircleService.getJoinPreview(code);
      root.querySelector("[data-preview-circle]").textContent = currentPreview.circleName;
      root.querySelector("[data-preview-owner]").textContent = `Circle owner: ${currentPreview.ownerName}`;
      previewPanel.hidden = false;
    } catch (requestError) {
      const messages = {
        400: "Enter a valid Safety Circle code.",
        401: "Please sign in before viewing this Circle.",
        404: "No Safety Circle was found for this code.",
      };
      showError(messages[requestError.status] || "Could not check this code. Please try again.");
    } finally {
      submit.disabled = false;
      submit.textContent = "Preview Circle";
    }
  });

  requestButton.addEventListener("click", async () => {
    if (!currentPreview) return;
    error.hidden = true;
    requestButton.disabled = true;
    requestButton.textContent = "Sending request…";
    try {
      const result = await safetyCircleService.requestToJoin(currentPreview.connectionCode);
      success.textContent = `Your request to join ${result.circleName} was sent to ${result.ownerName}. Wait for their approval.`;
      success.hidden = false;
      form.hidden = true;
      previewPanel.hidden = true;
      stopCamera();
      root.querySelector("[data-scan-qr]").hidden = true;
    } catch (requestError) {
      const messages = {
        401: "Please sign in before requesting to join.",
        404: "This Safety Circle is no longer available.",
        409: "You are already the owner, a member, or have a pending request for this Circle.",
      };
      showError(messages[requestError.status] || "Could not send your request. Please try again.");
    } finally {
      requestButton.disabled = false;
      requestButton.textContent = "Request to join";
    }
  });

  root.querySelector("[data-scan-qr]").addEventListener("click", async () => {
    if (cameraStream) return;
    if (!window.BarcodeDetector || !navigator.mediaDevices?.getUserMedia) {
      showError("QR scanning is unavailable on this device. Enter the code instead.");
      return;
    }
    try {
      const detector = new BarcodeDetector({ formats: ["qr_code"] });
      cameraStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment" } });
      video.srcObject = cameraStream;
      scanner.hidden = false;
      await video.play();
      async function scanFrame() {
        if (!cameraStream) return;
        try {
          const matches = await detector.detect(video);
          if (matches.length && cameraStream) {
            codeInput.value = matches[0].rawValue.trim();
            stopCamera();
            form.requestSubmit();
            return;
          }
        } catch {
          // A frame may be unavailable while the camera starts.
        }
        if (cameraStream) requestAnimationFrame(scanFrame);
      }
      requestAnimationFrame(scanFrame);
    } catch {
      stopCamera();
      showError("Camera access is unavailable. Enter the code instead.");
    }
  });

  root.querySelector("[data-stop-scan]").addEventListener("click", stopCamera);
  window.addEventListener("pagehide", stopCamera, { once: true });
  if (codeInput.value) {
    form.requestSubmit();
  }
}
