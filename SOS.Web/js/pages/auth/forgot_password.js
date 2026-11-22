import { authService } from "../../services/authService.js";
import { showNotice } from "../../components/systemDialog.js";

const form = document.getElementById("forgotPasswordForm");
const button = form.querySelector('button[type="submit"]');
form.addEventListener("submit", async event => {
  event.preventDefault();
  if (button.disabled) return;
  button.disabled = true;
  try {
    const email = document.getElementById("email").value.trim();
    const loginType = form.dataset.loginType;
    await authService.requestPasswordReset({ email, loginType });
    sessionStorage.setItem("temp_register_email", email);
    sessionStorage.setItem("otp_flow", `forgot_password_${loginType.toLowerCase()}`);
    sessionStorage.removeItem("reset_token");
    window.location.assign("./verify_otp.html");
  } catch (error) {
    await showNotice({ title: "Code not sent", message: error.message || "Could not send OTP. Please try again.", tone: "danger" });
  } finally { button.disabled = false; }
});
