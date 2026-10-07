import { authService } from "../../services/authService.js";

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

// Simulate countdown
let timeLeft = 48;
const timerElem = document.getElementById("resendTimer");
if (timerElem) {
  const timerId = setInterval(() => {
    if (timeLeft <= 0) {
      clearInterval(timerId);
      timerElem.innerHTML = '<a href="#" style="color:#2563eb;text-decoration:none;">Resend OTP Now</a>';
    } else {
      timerElem.innerText = `Resend OTP in 00:${timeLeft < 10 ? "0" + timeLeft : timeLeft}`;
    }
    timeLeft--;
  }, 1000);
}
