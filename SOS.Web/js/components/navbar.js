const templateUrl = new URL("../../components/layout/navbar.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

export async function mountNavbar(element, session) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  const avatar = element.querySelector("[data-avatar]");
  const authLink = element.querySelector("[data-auth-link]");
  avatar.textContent = session?.role?.charAt(0) || "U";
  if (session) {
    authLink.textContent = "Logout";
    authLink.href = new URL(
      `pages/auth/${session.loginType === "STAFF" ? "staff" : "user"}_login.html`,
      webRoot,
    ).href;
    authLink.dataset.logout = "";
  } else {
    element.querySelector("[data-notification-link]").hidden = true;
    avatar.hidden = true;
    authLink.textContent = "Sign in";
    authLink.href = new URL("pages/auth/user_login.html", webRoot).href;
    delete authLink.dataset.logout;
  }
}
