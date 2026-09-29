import { authService } from "../services/authService.js";
import { authSession } from "../utils/authSession.js";

function getSafeReturnUrl(loginType = "STAFF") {
  const value = new URLSearchParams(window.location.search).get("returnUrl");
  return value?.startsWith("/") && !value.startsWith("//")
    ? value
    : loginType === "USER"
      ? "/pages/safety-circle/safety-circle.html"
      : "/pages/dashboard/dashboard.html";
}

export function mountLoginPage(root) {
  const form = root.querySelector("form");
  const feedback = root.querySelector("[data-login-feedback]");
  const submitButton = form.querySelector('button[type="submit"]');

  if (authSession.get()) {
    window.location.replace(getSafeReturnUrl(authSession.get()?.loginType));
    return;
  }

  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    feedback.hidden = true;
    submitButton.disabled = true;
    submitButton.textContent = "Signing in…";

    const formData = new FormData(form);
    try {
      const result = await authService.login({
        username: String(formData.get("email") ?? "").trim(),
        password: String(formData.get("password") ?? ""),
        loginType: String(formData.get("loginType") ?? "STAFF"),
      });
      window.location.replace(
        result.mustChangePassword
          ? "/pages/auth/change-password.html"
          : getSafeReturnUrl(result.loginType),
      );
    } catch (error) {
      feedback.textContent = error.message ?? "Sign in failed. Please try again.";
      feedback.hidden = false;
    } finally {
      submitButton.disabled = false;
      submitButton.textContent = "Sign in";
    }
  });
}
