import { authService, roleDestination } from "../../services/authService.js";
import { getGoogleClientId } from "../../../config/apiConfig.js";

export async function mountGoogleLogin(container, feedback, loginType = "USER") {
  const clientId = getGoogleClientId();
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
    // Google renders generic text for medium buttons instead of an account name/avatar.
    let renderedWidth;
    const render = () => {
      const width = Math.floor(Math.min(300, container.clientWidth || 300));
      if (width === renderedWidth) return;
      renderedWidth = width;
      container.replaceChildren();
      google.accounts.id.renderButton(container, {
        type: "standard", theme: "outline", size: "medium", text: "signin_with", locale: "en", width,
      });
    };
    render();
    if (typeof ResizeObserver !== "undefined") {
      const observer = new ResizeObserver(render);
      observer.observe(container);
      window.addEventListener("pagehide", () => observer.disconnect(), { once: true });
    }
  } catch (error) {
    showError(error.message);
  }
}
