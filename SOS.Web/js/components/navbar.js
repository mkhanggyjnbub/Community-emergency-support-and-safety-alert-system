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
  if (!session || !isUser) element.querySelectorAll("[data-user-only]").forEach((link) => link.remove());
  if (!isStaff) element.querySelectorAll("[data-staff-only]").forEach((link) => link.remove());
  if (!isStaff || session?.role !== 'Dispatcher') element.querySelectorAll('[data-dispatcher-only]').forEach(link => link.remove());
  if (!(isStaff && session?.role === 'Dispatcher') && !(session?.loginType === 'USER' && session?.role === 'Supporter')) element.querySelectorAll("[data-rescue-navigation]").forEach((link) => link.remove());
  if (session?.role !== "MapModerator") element.querySelectorAll("[data-map-moderator-only]").forEach((link) => link.remove());
  if (!isStaff || session?.role !== "Administrator") {
    element.querySelectorAll("[data-account-management]").forEach((link) => link.remove());
  }
  const menuToggle = element.querySelector("[data-navigation-toggle]");
  const shell = element.closest(".app-shell");
  if (isStaff && shell?.dataset.layout === "staff") {
    element.querySelector("[data-primary-navigation]").remove();
    menuToggle.setAttribute("aria-controls", "app-navigation");
    element.querySelector(".navbar__brand").href = new URL("pages/dashboard/dashboard.html", webRoot).href;
  } else if (shell?.dataset.layout === "profile") {
    menuToggle.setAttribute("aria-controls", "primary-navigation app-navigation");
  }
  const controller = new AbortController();
  const { signal } = controller;
  const qrButton = element.querySelector('[data-personal-qr]');
  qrButton.hidden = !isUser || session?.loginType !== 'USER';
  let qrDialog = null;
  let openingQr = false;
  qrButton.addEventListener('click', async () => {
    if (openingQr || qrDialog?.open) return;
    openingQr = true;
    try {
      const { openPersonalQr } = await import('./personalQr.js');
      if (!signal.aborted) qrDialog = openPersonalQr(qrButton);
    } catch {
      if (!signal.aborted) {
        qrButton.title = 'Could not load QR code. Please try again.';
      }
    } finally { openingQr = false; }
  }, { signal });
  signal.addEventListener('abort', () => qrDialog?.close(), { once: true });
  document.addEventListener('sos:logout', () => qrDialog?.close(), { signal });
  const staffSidebar = isStaff && shell?.dataset.layout === "staff";
  const compactNavigation = window.matchMedia?.("(max-width: 48rem)") ?? null;
  const sidebarPreferenceKey = "sos:staff-sidebar-collapsed";

  function isCompactNavigation() {
    return compactNavigation?.matches ?? false;
  }

  function sidebarIsCollapsed() {
    return shell?.hasAttribute("data-sidebar-collapsed") ?? false;
  }

  function updateNavigationToggle() {
    if (staffSidebar && !isCompactNavigation()) {
      const collapsed = sidebarIsCollapsed();
      menuToggle.setAttribute("aria-expanded", String(!collapsed));
      menuToggle.setAttribute("aria-label", collapsed ? "Expand navigation sidebar" : "Collapse navigation sidebar");
      menuToggle.title = collapsed ? "Expand sidebar" : "Collapse sidebar";
      return;
    }
    const open = shell?.hasAttribute("data-navigation-open") ?? false;
    menuToggle.setAttribute("aria-expanded", String(open));
    menuToggle.setAttribute("aria-label", open ? "Close navigation" : "Open navigation");
    menuToggle.title = open ? "Close navigation" : "Open navigation";
  }

  function closeNavigation() {
    menuToggle.setAttribute("aria-expanded", "false");
    element.removeAttribute("data-navigation-open");
    shell?.removeAttribute("data-navigation-open");
    updateNavigationToggle();
  }

  if (staffSidebar) {
    let collapsed = false;
    try {
      collapsed = window.localStorage?.getItem(sidebarPreferenceKey) === "true";
    } catch {
      // Navigation remains usable when browser storage is unavailable.
    }
    shell.toggleAttribute("data-sidebar-collapsed", collapsed);
  }
  updateNavigationToggle();

  menuToggle.addEventListener("click", () => {
    if (staffSidebar && !isCompactNavigation()) {
      const collapsed = !sidebarIsCollapsed();
      shell.toggleAttribute("data-sidebar-collapsed", collapsed);
      try {
        window.localStorage?.setItem(sidebarPreferenceKey, String(collapsed));
      } catch {
        // Sidebar state only lasts for this page when browser storage is unavailable.
      }
      updateNavigationToggle();
      return;
    }
    const open = menuToggle.getAttribute("aria-expanded") !== "true";
    element.toggleAttribute("data-navigation-open", open);
    shell?.toggleAttribute("data-navigation-open", open);
    updateNavigationToggle();
  }, { signal });
  element.addEventListener("click", (event) => {
    if (event.target.closest("nav a")) closeNavigation();
  }, { signal });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && shell?.hasAttribute("data-navigation-open")) {
      closeNavigation();
      menuToggle.focus();
    }
  }, { signal });
  shell?.querySelector(".page-content")?.addEventListener("click", closeNavigation, { signal });
  compactNavigation?.addEventListener?.("change", closeNavigation, { signal });
  element._navbarCleanup = () => controller.abort();

  const avatar = element.querySelector("[data-avatar]");
  const profileLink = element.querySelector("[data-profile-link]");
  const authLink = element.querySelector("[data-auth-link]");
  element.toggleAttribute("data-authenticated", Boolean(session));
  avatar.textContent = session?.role?.charAt(0) || "U";
  authLink.hidden = Boolean(session || element.closest(".auth-surface"));
  element.querySelector("[data-app-download]").hidden = Boolean(session);
  authLink.textContent = "Log in";
  authLink.href = new URL("pages/auth/user_login.html", webRoot).href;
  if (!session) {
    element.querySelector("[data-notification-link]").hidden = true;
    profileLink.hidden = true;
  }
  markCurrentNavigation(element);
}
