import { authService } from "../../services/authService.js";
import { showNotice } from "../../components/systemDialog.js";

export function mountForgotPassword(form) {
  if (!form) return;
  const loginType = form.dataset.loginType;
  const emailInput = form.querySelector('input[type="email"]');
  const submitButton = form.querySelector('button[type="submit"]');
  if (!emailInput || !submitButton || !["User", "Staff"].includes(loginType)) return;

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (submitButton.disabled) return;
    submitButton.disabled = true;
    submitButton.textContent = "Sending...";
    try {
      await authService.requestPasswordReset({
        email: emailInput.value.trim(),
        loginType,
      });
      sessionStorage.setItem("temp_register_email", emailInput.value.trim());
      sessionStorage.setItem(
        "otp_flow",
        loginType === "Staff" ? "forgot_password_staff" : "forgot_password_user",
      );
      window.location.href = "./verify_otp.html";
    } catch (error) {
      await showNotice({ title: "Code not sent", message: error.message || "Failed to send OTP.", tone: "danger" });
      submitButton.disabled = false;
      submitButton.textContent = "Send →";
    }
  });
}

mountForgotPassword(document.getElementById("forgotPasswordForm"));
