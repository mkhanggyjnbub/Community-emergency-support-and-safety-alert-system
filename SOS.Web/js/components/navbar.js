const templateUrl = new URL("../../components/layout/navbar.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

function resolveRootedAssets(element) {
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  element.querySelectorAll('img[src^="/"]').forEach((image) => {
    image.src = new URL(image.getAttribute("src").slice(1), webRoot).href;
  });
}

function markCurrentNavigation(element) {
  const currentPath = window.location.pathname.toLowerCase();
  element.querySelectorAll("[data-nav-path]").forEach((link) => {
    if (currentPath.endsWith(link.dataset.navPath.toLowerCase())) link.setAttribute("aria-current", "page");
  });
  element.querySelectorAll("[data-nav-section]").forEach((link) => {
    if (currentPath.includes(link.dataset.navSection.toLowerCase())) link.setAttribute("aria-current", "page");
  });
}

export async function mountNavbar(element, session = null) {
  element._navbarCleanup?.();
  const response = await fetch(templateUrl);
  if (!response.ok) throw new Error(`Could not load shared header (${response.status}).`);
  element.innerHTML = await response.text();
  resolveRootedAssets(element);

  const isUser = ["Customer", "Supporter"].includes(session?.role);
  const isStaff = session?.loginType === "STAFF";
  if (session && !isUser) element.querySelectorAll("[data-user-only]").forEach((link) => link.remove());
  if (!isStaff) element.querySelectorAll("[data-staff-only]").forEach((link) => link.remove());
  if (!isStaff && session?.role !== "Supporter") element.querySelectorAll("[data-rescue-navigation]").forEach((link) => link.remove());
  if (session?.role !== "MapModerator") element.querySelectorAll("[data-map-moderator-only]").forEach((link) => link.remove());
  if (!isStaff || !["Administrator", "Dispatcher", "MapModerator"].includes(session?.role)) {
    element.querySelectorAll("[data-account-management]").forEach((link) => link.remove());
  }
  if (!["Administrator", "Customer", "Supporter"].includes(session?.role)) {
    element.querySelectorAll("[data-violation-viewer]").forEach((link) => link.remove());
  }

  const menuToggle = element.querySelector("[data-navigation-toggle]");
  const shell = element.closest(".app-shell");
  if (shell?.dataset.layout === "profile") menuToggle.setAttribute("aria-controls", "primary-navigation app-navigation");
  const controller = new AbortController();
  const { signal } = controller;
  function closeNavigation() {
    menuToggle.setAttribute("aria-expanded", "false");
    menuToggle.setAttribute("aria-label", "Mở điều hướng");
    element.removeAttribute("data-navigation-open");
    shell?.removeAttribute("data-navigation-open");
  }
  menuToggle.addEventListener("click", () => {
    const open = menuToggle.getAttribute("aria-expanded") !== "true";
    menuToggle.setAttribute("aria-expanded", String(open));
    menuToggle.setAttribute("aria-label", open ? "Đóng điều hướng" : "Mở điều hướng");
    element.toggleAttribute("data-navigation-open", open);
    shell?.toggleAttribute("data-navigation-open", open);
  }, { signal });
  element.addEventListener("click", (event) => {
    if (event.target.closest("nav a")) closeNavigation();
  }, { signal });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && menuToggle.getAttribute("aria-expanded") === "true") {
      closeNavigation();
      menuToggle.focus();
    }
  }, { signal });
  shell?.querySelector(".page-content")?.addEventListener("click", closeNavigation, { signal });
  element._navbarCleanup = () => controller.abort();

  const avatar = element.querySelector("[data-avatar]");
  const profileLink = element.querySelector("[data-profile-link]");
  const authLink = element.querySelector("[data-auth-link]");
  const mobileAuthLink = element.querySelector("[data-mobile-auth-link]");
  element.toggleAttribute("data-authenticated", Boolean(session));
  mobileAuthLink.hidden = !session;
  avatar.textContent = session?.role?.charAt(0) || "U";
  if (session) {
    authLink.textContent = "Đăng xuất";
    authLink.href = new URL(
      `pages/auth/${session.loginType === "STAFF" ? "staff" : "user"}_login.html`,
      webRoot,
    ).href;
    authLink.dataset.logout = "";
    mobileAuthLink.href = authLink.href;
    mobileAuthLink.dataset.logout = "";
  } else {
    element.querySelector("[data-notification-link]").hidden = true;
    profileLink.hidden = true;
    authLink.textContent = "Đăng nhập";
    authLink.href = new URL("pages/auth/user_login.html", webRoot).href;
    delete authLink.dataset.logout;
  }
  markCurrentNavigation(element);
}
