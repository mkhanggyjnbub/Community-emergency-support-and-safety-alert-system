// Keep protected content hidden while allowing a user-driven retry without remounting the app.
export async function recoverSessionVerification(verify, loginUrl) {
  let panel = null;
  try {
    while (true) {
      try { return await verify(); }
      catch (error) {
        if (error.status === 401) { window.location.replace(loginUrl); return null; }
        if (!panel) {
          const stylesheet = new URL("../../css/components/session-recovery.css", import.meta.url).href;
          if (!document.querySelector('link[data-session-recovery-style]')) {
            const link = document.createElement("link");
            link.rel = "stylesheet"; link.href = stylesheet; link.dataset.sessionRecoveryStyle = "";
            document.head.append(link);
          }
          panel = document.createElement("section"); panel.className = "session-recovery";
          panel.setAttribute("aria-label", "Session verification");
          document.body.append(panel);
        }
        const heading = document.createElement("h1"); heading.textContent = "Community SOS";
        const message = document.createElement("p"); message.setAttribute("role", "alert");
        message.textContent = error.sessionChanged ? "Your session changed. Please retry to continue with the current account."
          : error.status === 429
          ? "Too many requests. Please wait a moment before trying again."
          : error.status === 403 ? "Session verification was denied. Retry or sign in with another account."
          : error.status >= 500 ? "The server is temporarily unavailable. Please try again shortly."
          : !error.status ? "Unable to connect to the server. Please check your connection and try again."
          : "Could not verify your session. Please try again.";
        const retry = document.createElement("button"); retry.type = "button"; retry.textContent = "Retry";
        const login = document.createElement("a"); login.href = loginUrl; login.textContent = "Go to sign in";
        panel.replaceChildren(heading, message, retry, login);
        await new Promise((resolve) => {
          const remaining = error.status === 429 ? Math.max(1, error.retryAfter || 5) : 0;
          retry.disabled = remaining > 0;
          let timer;
          const until = Date.now() + remaining * 1000;
          if (remaining) timer = window.setInterval(() => {
            const seconds = Math.max(0, Math.ceil((until - Date.now()) / 1000));
            retry.textContent = seconds ? `Retry in ${seconds}s` : "Retry";
            retry.disabled = seconds > 0;
            if (!seconds) window.clearInterval(timer);
          }, 250);
          retry.addEventListener("click", () => {
            retry.disabled = true; retry.textContent = "Verifying…";
            window.clearInterval(timer); resolve();
          }, { once: true });
        });
      }
    }
  } finally { panel?.remove(); }
}
