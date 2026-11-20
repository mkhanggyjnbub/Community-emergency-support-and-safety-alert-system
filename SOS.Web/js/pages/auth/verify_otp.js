import { authService } from "../../services/authService.js";
import { showNotice } from "../../components/systemDialog.js";

const email = sessionStorage.getItem("temp_register_email");
const displayEmail = document.getElementById("displayEmail");
if (email && displayEmail) displayEmail.textContent = email;

const inputs = document.querySelectorAll(".otp-box");

inputs.forEach((input, index) => {
  input.addEventListener("input", (event) => {
    if (event.target.value.length === 1 && index < inputs.length - 1) inputs[index + 1].focus();
  });

  input.addEventListener("keydown", (event) => {
    if (event.key === "Backspace" && event.target.value === "" && index > 0) inputs[index - 1].focus();
  });

  input.addEventListener("paste", (event) => {
    event.preventDefault();
    const pastedData = event.clipboardData.getData("text").slice(0, 6);
    if (!/^\d+$/.test(pastedData)) return;
    pastedData.split("").forEach((char, i) => {
      if (!inputs[i]) return;
      inputs[i].value = char;
      if (i < inputs.length - 1) inputs[i + 1].focus();
    });
  });
});

const forgotPasswordFlows = Object.freeze({
  forgot_password_user: { loginType: "USER", next: "./user_reset_password.html" },
  forgot_password_staff: { loginType: "STAFF", next: "./staff_reset_password.html" },
});

export function mountVerifyOtp(form) {
  const button = form.querySelector('button[type="submit"]');
  const feedback = form.querySelector("[data-form-error]");

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (button.disabled) return;
    feedback.hidden = true;
    button.disabled = true;
    try {
      const otp = Array.from(inputs, (input) => input.value).join("");
      const flow = forgotPasswordFlows[sessionStorage.getItem("otp_flow")];

      if (flow) {
        const resetToken = await authService.verifyForgotPasswordOtp({ email, otp, loginType: flow.loginType });
        sessionStorage.setItem("reset_token", resetToken);
        window.location.assign(flow.next);
        return;
      }

      await authService.verifyEmail({ email, otp });
      sessionStorage.removeItem("temp_register_email");
      sessionStorage.removeItem("otp_flow");
      await showNotice({ title: "Registration complete", message: "Your email is verified. Please sign in to continue.", tone: "success" });
      window.location.assign("./user_login.html");
    } catch (error) {
      feedback.textContent = error.message || "Invalid OTP or OTP expired.";
      feedback.hidden = false;
      feedback.focus();
    } finally {
      button.disabled = false;
    }
  });
}

const otpForm = document.getElementById("otpForm");
if (otpForm) mountVerifyOtp(otpForm);

const timerElem = document.getElementById("resendTimer");
const resendButton = document.getElementById("resendOtp");
let timerId;
function startCooldown(seconds = 60) {
  clearInterval(timerId);
  const deadline = Date.now() + seconds * 1000;
  const render = () => {
    const remaining = Math.max(0, Math.ceil((deadline - Date.now()) / 1000));
    resendButton.disabled = remaining > 0;
    timerElem.textContent = remaining ? `Resend OTP in ${remaining}s` : "";
    if (!remaining) clearInterval(timerId);
  };
  render();
  timerId = setInterval(render, 1000);
}
if (timerElem && resendButton) {
  startCooldown();
  resendButton.addEventListener("click", async () => {
    if (resendButton.disabled) return;
    const feedback = document.querySelector("[data-form-error]");
    resendButton.disabled = true;
    feedback.hidden = true;
    try {
      if (!email) throw new Error("Session expired. Please start again.");
      const flow = forgotPasswordFlows[sessionStorage.getItem("otp_flow")];
      if (flow) await authService.requestPasswordReset({ email, loginType: flow.loginType });
      else await authService.resendRegistrationOtp({ email });
      inputs.forEach(input => { input.value = ""; });
      timerElem.textContent = "OTP sent.";
      startCooldown();
    } catch (error) {
      feedback.textContent = error.message || "Could not resend OTP.";
      feedback.hidden = false;
      if (error.retryAfter) startCooldown(error.retryAfter);
      else resendButton.disabled = false;
    }
  });
  window.addEventListener("pagehide", () => clearInterval(timerId), { once: true });
}
