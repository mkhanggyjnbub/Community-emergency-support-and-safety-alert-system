import { authService } from "../../services/authService.js";
import { showNotice } from "../../components/systemDialog.js";

export function mountResetPassword(form) {
  if (!form) return;
  const loginType = form.dataset.loginType;
  const forgotPage = loginType === "Staff"
    ? "./staff_forgot_password.html"
    : "./user_forgot_password.html";
  const loginPage = loginType === "Staff" ? "./staff_login.html" : "./user_login.html";
  const submitButton = form.querySelector('button[type="submit"]');

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const newPassword = document.getElementById("newPassword").value;
    const confirmPassword = document.getElementById("confirmPassword").value;
    if (newPassword !== confirmPassword) {
      await showNotice({ title: "Passwords do not match", message: "Enter the same password in both fields.", tone: "warning" });
      return;
    }

    const email = sessionStorage.getItem("temp_register_email");
    const resetToken = sessionStorage.getItem("reset_token");
    if (!email || !resetToken) {
      await showNotice({ title: "Session expired", message: "Request a new password reset code to continue.", tone: "warning" });
      window.location.href = forgotPage;
      return;
    }

    if (submitButton.disabled) return;
    submitButton.disabled = true;
    submitButton.textContent = "Resetting...";
    try {
      await authService.resetPassword({ email, resetToken, newPassword, loginType });
      sessionStorage.removeItem("temp_register_email");
      sessionStorage.removeItem("reset_token");
      sessionStorage.removeItem("otp_flow");
      await showNotice({ title: "Password reset", message: "You can now sign in with your new password.", tone: "success" });
      window.location.href = loginPage;
    } catch (error) {
      await showNotice({ title: "Password not reset", message: error.message || "Failed to reset password.", tone: "danger" });
      submitButton.disabled = false;
      submitButton.textContent = "Reset Password";
    }
  });
}

mountResetPassword(document.getElementById("resetPasswordForm"));
