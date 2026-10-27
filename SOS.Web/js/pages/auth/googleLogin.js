import { authService, roleDestination } from "../../services/authService.js";
import "../../../config/apiConfig.js";

export async function mountGoogleLogin(container, feedback, loginType = "USER") {
  const clientId = globalThis.APP_CONFIG?.googleClientId;
  const showError = (message) => {
    feedback.textContent = message;
    feedback.hidden = false;
  };
  if (!clientId) {
    showError("Google sign-in has not been configured.");
    return;
  }
  let submitting = false;
  try {
    if (!globalThis.google?.accounts?.id) {
      await new Promise((resolve, reject) => {
        const script = document.createElement("script");
        script.src = "https://accounts.google.com/gsi/client";
        script.async = true;
        script.onload = resolve;
        script.onerror = () => reject(new Error("Could not load Google sign-in. Please reload to retry."));
        document.head.append(script);
      });
    }
    google.accounts.id.initialize({
      client_id: clientId,
      auto_select: false,
      callback: async ({ credential }) => {
        if (submitting) return;
        submitting = true;
        container.inert = true;
        feedback.hidden = true;
        try {
          const session = await authService.googleLogin(credential, document.getElementById("password")?.value || undefined, loginType);
          window.location.assign(roleDestination(session));
        } catch (error) {
          showError(error.message || "Google sign-in failed. Please try again.");
        } finally {
          submitting = false;
          container.inert = false;
        }
      },
    });
    google.accounts.id.renderButton(container, { theme: "outline", size: "large", text: "signin_with" });
  } catch (error) {
    showError(error.message);
  }
}
