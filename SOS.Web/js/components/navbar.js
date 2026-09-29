import { authService } from "../services/authService.js";
import { authSession } from "../utils/authSession.js";

const templateUrl = new URL("../../components/layout/navbar.html", import.meta.url);

export async function mountNavbar(element) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();

  const session = authSession.get();
  const userElement = element.querySelector("[data-auth-user]");
  const loginLink = element.querySelector("[data-auth-login]");
  const logoutButton = element.querySelector("[data-auth-logout]");
  if (!session) return;

  userElement.textContent = `${session.fullName} · ${session.role || session.loginType}`;
  userElement.hidden = false;
  loginLink.hidden = true;
  logoutButton.hidden = false;
  logoutButton.addEventListener("click", async () => {
    logoutButton.disabled = true;
    try {
      await authService.logout();
    } finally {
      window.location.replace("/pages/auth/login.html");
    }
  });
}
