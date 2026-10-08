import { authService } from "../../services/authService.js";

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
      alert("Passwords do not match!");
      return;
    }

    const email = sessionStorage.getItem("temp_register_email");
    const resetToken = sessionStorage.getItem("reset_token");
    if (!email || !resetToken) {
      alert("Session expired. Please try forgot password again.");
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
      alert("Password reset successfully! You can now log in.");
      window.location.href = loginPage;
    } catch (error) {
      alert(error.message || "Failed to reset password.");
      submitButton.disabled = false;
      submitButton.textContent = "Reset Password";
    }
  });
}

mountResetPassword(document.getElementById("resetPasswordForm"));
