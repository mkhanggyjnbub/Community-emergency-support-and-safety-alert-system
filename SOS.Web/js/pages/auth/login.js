import { authService, roleDestination } from "../../services/authService.js";

export function mountLogin(form) {
  const loginType = form.dataset.loginType;
  const button = form.querySelector('button[type="submit"]');
  const feedback = form.querySelector("[data-login-error]");
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    if (button.disabled) return;
    feedback.hidden = true;
    button.disabled = true;
    try {
      const session = await authService.login({
        username: form.elements.username.value.trim(),
        password: form.elements.password.value,
        loginType,
      });
      window.location.assign(roleDestination(session));
    } catch (error) {
      feedback.textContent = error.message || "Could not sign in. Please try again.";
      feedback.hidden = false;
      feedback.focus();
    } finally {
      button.disabled = false;
    }
  });
}

export function mountPasswordToggle(button, input) {
  button.addEventListener("click", () => {
    const visible = input.type === "password";
    input.type = visible ? "text" : "password";
    button.setAttribute("aria-pressed", String(visible));
    button.setAttribute("aria-label", visible ? "Hide password" : "Show password");
  });
}
