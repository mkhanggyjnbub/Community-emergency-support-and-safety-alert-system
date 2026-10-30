import { authService } from "../../services/authService.js";
import { validator } from "../../utils/validator.js";
import { mountPasswordToggle } from "./login.js";

const ruleElements = {
  length: "rule-length",
  case: "rule-case",
  number: "rule-number",
  special: "rule-special",
};

function renderPasswordRules(value) {
  const rules = validator.passwordRules(value);
  for (const [rule, id] of Object.entries(ruleElements)) {
    const element = document.getElementById(id);
    if (!element) continue;
    element.classList.toggle("invalid", !rules[rule]);
    element.setAttribute("aria-label", `${rules[rule] ? "Met" : "Not met"}: ${element.textContent.trim()}`);
  }
}

export function mountRegister(form) {
  const button = form.querySelector('button[type="submit"]');
  const feedback = form.querySelector("[data-form-error]");
  const passwordInput = form.elements.password;
  const originalButtonText = button.innerHTML;
  const cooldownKey = "registration_retry_until";
  let timerId;
  let submitting = false;
  let rateLimitFeedback = false;
  let retryUntil = Number(sessionStorage.getItem(cooldownKey)) || 0;

  function renderCooldown() {
    const remaining = Math.max(0, Math.ceil((retryUntil - Date.now()) / 1000));
    button.disabled = submitting || remaining > 0;
    if (rateLimitFeedback) {
      feedback.textContent = remaining
        ? `Please wait ${remaining} seconds before requesting another verification email.`
        : "You can try registering again now.";
    }
    if (remaining) button.textContent = `Try again in ${remaining}s`;
    else {
      clearInterval(timerId);
      sessionStorage.removeItem(cooldownKey);
      button.innerHTML = originalButtonText;
    }
  }

  function startCooldown(seconds) {
    if (!Number.isFinite(seconds) || seconds <= 0) return;
    retryUntil = Date.now() + Math.ceil(seconds) * 1000;
    sessionStorage.setItem(cooldownKey, String(retryUntil));
    clearInterval(timerId);
    renderCooldown();
    timerId = setInterval(renderCooldown, 1000);
  }

  if (retryUntil > Date.now()) startCooldown((retryUntil - Date.now()) / 1000);
  else renderCooldown();
  window.addEventListener("pagehide", () => clearInterval(timerId));
  window.addEventListener("pageshow", () => {
    clearInterval(timerId);
    renderCooldown();
    if (retryUntil > Date.now()) timerId = setInterval(renderCooldown, 1000);
  });

  renderPasswordRules(passwordInput.value);
  passwordInput.addEventListener("input", () => renderPasswordRules(passwordInput.value));

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (submitting || button.disabled) return;
    feedback.hidden = true;
    rateLimitFeedback = false;
    submitting = true;
    button.disabled = true;
    try {
      const email = form.elements.email.value.trim();
      await authService.register({
        fullName: form.elements.fullName.value,
        phone: form.elements.phone.value,
        email,
        password: passwordInput.value,
        confirmPassword: form.elements.confirmPassword.value,
      });
      sessionStorage.setItem("temp_register_email", email);
      sessionStorage.setItem("otp_flow", "register");
      window.location.assign("./verify_otp.html");
    } catch (error) {
      feedback.textContent = error.message || "Could not create the account. Please try again.";
      feedback.hidden = false;
      feedback.focus();
      rateLimitFeedback = error.status === 429;
      const retryAfter = Number(error.retryAfter);
      if (retryAfter > 0) startCooldown(retryAfter);
      else if (error.status === 429) startCooldown(60);
    } finally {
      submitting = false;
      renderCooldown();
    }
  });
}

const registerForm = document.getElementById("registerForm");
if (registerForm) mountRegister(registerForm);
document.querySelectorAll("[data-register-password-toggle]").forEach((button) => {
  mountPasswordToggle(button, document.getElementById(button.getAttribute("aria-controls")));
});
