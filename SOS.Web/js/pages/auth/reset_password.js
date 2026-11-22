import { authService } from "../../services/authService.js";
import { showNotice } from "../../components/systemDialog.js";

const form = document.getElementById("resetPasswordForm");
const button = form.querySelector('button[type="submit"]');
form.addEventListener("submit", async event => {
  event.preventDefault();
  if (button.disabled) return;
  button.disabled = true;
  try {
    const loginType = form.dataset.loginType;
    const email = sessionStorage.getItem("temp_register_email");
    const resetToken = sessionStorage.getItem("reset_token");
    if (!email || !resetToken) throw new Error("Session expired. Please request a new OTP.");
    await authService.resetPassword({
      email, resetToken, loginType,
      newPassword: document.getElementById("newPassword").value,
      confirmPassword: document.getElementById("confirmPassword").value,
    });
    for (const key of ["temp_register_email", "reset_token", "otp_flow"]) sessionStorage.removeItem(key);
    await showNotice({ title: "Password reset", message: "Please sign in again with your new password.", tone: "success" });
    window.location.assign(`./${loginType === "STAFF" ? "staff" : "user"}_login.html`);
  } catch (error) {
    await showNotice({ title: "Password not reset", message: error.message || "Could not reset password. Please try again.", tone: "danger" });
    if (error.status === 410) {
      sessionStorage.removeItem("reset_token");
      const type = form.dataset.loginType === "STAFF" ? "staff" : "user";
      window.location.assign(`./${type}_forgot_password.html`);
    }
  } finally { button.disabled = false; }
});
