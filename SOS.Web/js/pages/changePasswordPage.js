import { authService } from "../services/authService.js";
import { authSession } from "../utils/authSession.js";

export function mountChangePasswordPage(root) {
  const session = authSession.get();
  if (!session) {
    window.location.replace("/pages/auth/login.html");
    return;
  }

  const form = root.querySelector("form");
  const feedback = root.querySelector("[data-change-password-feedback]");
  const submitButton = form.querySelector('button[type="submit"]');
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const data = new FormData(form);
    const oldPassword = String(data.get("oldPassword") ?? "");
    const newPassword = String(data.get("newPassword") ?? "");
    const confirmation = String(data.get("confirmPassword") ?? "");
    if (newPassword !== confirmation) {
      feedback.textContent = "The new passwords do not match.";
      feedback.hidden = false;
      return;
    }

    submitButton.disabled = true;
    feedback.hidden = true;
    try {
      await authService.changePassword({ oldPassword, newPassword });
      authSession.markPasswordChanged();
      window.location.replace("/pages/dashboard/dashboard.html");
    } catch (error) {
      feedback.textContent = error.message ?? "Password change failed.";
      feedback.hidden = false;
    } finally {
      submitButton.disabled = false;
    }
  });
}
