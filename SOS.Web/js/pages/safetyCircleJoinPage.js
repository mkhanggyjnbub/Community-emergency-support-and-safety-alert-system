import { safetyCircleService } from "../services/safetyCircleService.js";

export function mountSafetyCircleJoin(root) {
  const form = root.querySelector("[data-join-form]");
  const codeInput = root.querySelector("[data-join-code]");
  const error = root.querySelector("[data-join-error]");
  const success = root.querySelector("[data-join-success]");
  const submit = root.querySelector("[data-join-submit]");
  const previewPanel = root.querySelector("[data-join-preview]");
  const requestButton = root.querySelector("[data-request-join]");
  let currentPreview = null;
  codeInput.value = new URLSearchParams(window.location.search).get("code") || "";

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
      showError("Enter a Safety Circle code.");
      codeInput.focus();
      return;
    }

    submit.disabled = true;
    submit.textContent = "Checking…";
    try {
      currentPreview = await safetyCircleService.previewMemberByCode(code);
      root.querySelector("[data-preview-circle]").textContent = currentPreview.fullName;
      previewPanel.hidden = false;
    } catch (requestError) {
      const messages = {
        400: "Enter a valid Safety Circle code.",
        401: "Please sign in before viewing this Circle.",
        404: "No active account was found for this code.",
        409: "You cannot add your own account.",
      };
      showError(messages[requestError.status] || "Could not check this code. Please try again.");
    } finally {
      submit.disabled = false;
      submit.textContent = "Preview account";
    }
  });

  requestButton.addEventListener("click", async () => {
    if (!currentPreview) return;
    error.hidden = true;
    requestButton.disabled = true;
    requestButton.textContent = "Adding member…";
    try {
      const result = await safetyCircleService.addMemberByCode(currentPreview.connectionCode);
      success.textContent = `${result.fullName} was added to your Safety Circle.`;
      success.hidden = false;
      form.hidden = true;
      previewPanel.hidden = true;
    } catch (requestError) {
      const messages = {
        401: "Please sign in before adding a member.",
        404: "This account is no longer available.",
      };
      showError(requestError.status === 409
        ? requestError.message
        : messages[requestError.status] || "Could not add this member. Please try again.");
    } finally {
      requestButton.disabled = false;
      requestButton.textContent = "Add member";
    }
  });

  if (codeInput.value) {
    form.requestSubmit();
  }
}
