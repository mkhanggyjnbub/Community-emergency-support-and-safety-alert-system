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
    document.getElementById(id)?.classList.toggle("invalid", !rules[rule]);
  }
}

export function mountRegister(form) {
  const button = form.querySelector('button[type="submit"]');
  const feedback = form.querySelector("[data-form-error]");
  const passwordInput = form.elements.password;

  passwordInput.addEventListener("input", () => renderPasswordRules(passwordInput.value));

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (button.disabled) return;
    feedback.hidden = true;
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
    } finally {
      button.disabled = false;
    }
  });
}

const registerForm = document.getElementById("registerForm");
if (registerForm) mountRegister(registerForm);
document.querySelectorAll("[data-register-password-toggle]").forEach((button) => {
  mountPasswordToggle(button, document.getElementById(button.getAttribute("aria-controls")));
});
