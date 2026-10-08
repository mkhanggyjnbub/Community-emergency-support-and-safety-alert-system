import { authService } from "../../services/authService.js";

export function mountChangePassword(form) {
  if (!form) return;
  const submitButton = form.querySelector('button[type="submit"]');
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const oldPassword = document.getElementById("oldPassword").value;
    const newPassword = document.getElementById("newPassword").value;
    const confirmPassword = document.getElementById("confirmPassword").value;
    if (newPassword !== confirmPassword) {
      alert("New passwords do not match!");
      return;
    }

    if (submitButton.disabled) return;
    submitButton.disabled = true;
    try {
      await authService.changePassword({ oldPassword, newPassword });
      alert("Password changed successfully.");
      window.history.back();
    } catch (error) {
      alert(error.message || "Unable to change password.");
      submitButton.disabled = false;
    }
  });
}

mountChangePassword(document.getElementById("changePasswordForm"));
