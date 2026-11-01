import { safetyCircleService } from "../services/safetyCircleService.js";

export function mountSafetyCircleJoin(root) {
  const addMode = new URLSearchParams(window.location.search).get("mode") === "add";
  const form = root.querySelector("[data-join-form]");
  const codeInput = root.querySelector("[data-join-code]");
  const error = root.querySelector("[data-join-error]");
  const success = root.querySelector("[data-join-success]");
  const submit = root.querySelector("[data-join-submit]");
  const previewPanel = root.querySelector("[data-join-preview]");
  const requestButton = root.querySelector("[data-request-join]");
  const scanButton = root.querySelector("[data-scan-qr]");
  let currentPreview = null;
  codeInput.value = new URLSearchParams(window.location.search).get("code") || "";

  if (addMode) {
    document.title = "Add a member | Community SOS";
    root.querySelector("#join-title").textContent = "Add a member";
    root.querySelector("[data-page-description]").textContent =
      "Enter another user's Profile connection code or scan their QR to add them to your Safety Circle.";
    root.querySelector("[data-code-label]").textContent = "Profile connection code";
    root.querySelector("[data-code-help]").textContent = "Preview the user before adding them to your Circle.";
    submit.textContent = "Preview member";
    requestButton.textContent = "Add to my Safety Circle";
  }

  function showError(message) {
    error.textContent = message;
    error.hidden = false;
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
      showError(addMode ? "Enter a Profile connection code." : "Enter a Safety Circle code.");
      codeInput.focus();
      return;
    }

    submit.disabled = true;
    submit.textContent = "Checking…";
    try {
      currentPreview = addMode
        ? await safetyCircleService.previewMemberByCode(code)
        : await safetyCircleService.getJoinPreview(code);
      root.querySelector("[data-preview-circle]").textContent = addMode
        ? currentPreview.fullName
        : currentPreview.circleName;
      root.querySelector("[data-preview-owner]").textContent = addMode
        ? "Profile verified and ready to add."
        : `Owned by ${currentPreview.ownerName}`;
      previewPanel.hidden = false;
    } catch (requestError) {
      const messages = {
        400: addMode ? "Enter a valid Profile connection code." : "Enter a valid Safety Circle code.",
        401: addMode ? "Please sign in before adding a member." : "Please sign in before viewing this Circle.",
        404: addMode ? "No active user was found for this code." : "No active Circle owner was found for this code.",
        409: addMode ? "This is your own code or this user is already in your Circle." : "You cannot join your own Safety Circle.",
      };
      showError(messages[requestError.status] || "Could not check this code. Please try again.");
    } finally {
      submit.disabled = false;
      submit.textContent = addMode ? "Preview member" : "Preview Circle";
    }
  });

  requestButton.addEventListener("click", async () => {
    if (!currentPreview) return;
    error.hidden = true;
    requestButton.disabled = true;
    requestButton.textContent = addMode ? "Adding member…" : "Sending request…";
    try {
      const result = addMode
        ? await safetyCircleService.addMemberByCode(currentPreview.connectionCode)
        : await safetyCircleService.requestToJoin(currentPreview.connectionCode);
      success.textContent = addMode
        ? `${result.fullName || currentPreview.fullName} was added to your Safety Circle.`
        : `Your request to join ${result.circleName} was sent for approval.`;
      success.hidden = false;
      form.hidden = true;
      previewPanel.hidden = true;
    } catch (requestError) {
      const messages = {
        401: addMode ? "Please sign in before adding a member." : "Please sign in before requesting to join.",
        404: addMode ? "This user is no longer available." : "This Circle is no longer available.",
      };
      showError(requestError.status === 409
        ? requestError.message
        : messages[requestError.status] || "Could not send your request. Please try again.");
    } finally {
      requestButton.disabled = false;
      requestButton.textContent = addMode ? "Add to my Safety Circle" : "Request to join";
    }
  });

  scanButton.addEventListener("click", async () => {
    error.hidden = true;
    if (!("BarcodeDetector" in window) || !navigator.mediaDevices?.getUserMedia) {
      showError("QR scanning is not supported by this browser. Enter the connection code instead.");
      return;
    }

    const dialog = document.createElement("dialog");
    dialog.className = "safety-circle__scanner";
    const title = document.createElement("h2");
    title.textContent = "Scan Profile QR";
    const video = document.createElement("video");
    video.autoplay = true;
    video.playsInline = true;
    video.setAttribute("aria-label", "QR scanner camera preview");
    const message = document.createElement("p");
    message.textContent = addMode
      ? "Point the camera at the user's Profile QR."
      : "Point the camera at the Circle owner’s Profile QR.";
    const close = document.createElement("button");
    close.type = "button";
    close.className = "safety-circle__button";
    close.textContent = "Cancel";
    close.addEventListener("click", () => dialog.close());
    dialog.append(title, video, message, close);
    document.body.append(dialog);

    let stream;
    let active = true;
    let frame = 0;
    const cleanup = () => {
      active = false;
      window.cancelAnimationFrame(frame);
      stream?.getTracks().forEach((track) => track.stop());
      dialog.remove();
      scanButton.focus();
    };
    dialog.addEventListener("close", cleanup, { once: true });
    dialog.showModal();

    try {
      stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: { ideal: "environment" } },
        audio: false,
      });
      if (!active) {
        stream.getTracks().forEach((track) => track.stop());
        return;
      }
      video.srcObject = stream;
      await video.play();
      const detector = new window.BarcodeDetector({ formats: ["qr_code"] });
      const detect = async () => {
        if (!active) return;
        try {
          const codes = await detector.detect(video);
          const value = codes[0]?.rawValue?.trim();
          if (value && /^[A-Za-z0-9_-]{1,100}$/.test(value)) {
            codeInput.value = value;
            dialog.close();
            form.requestSubmit();
            return;
          }
        } catch {
          // A frame can be unavailable while the camera is warming up.
        }
        frame = window.requestAnimationFrame(detect);
      };
      frame = window.requestAnimationFrame(detect);
    } catch {
      dialog.close();
      showError("Camera access is unavailable. Allow camera access or enter the code manually.");
    }
  });

  if (codeInput.value) {
    form.requestSubmit();
  }
}
