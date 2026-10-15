const templateUrl = new URL("../../components/layout/sidebar.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

export async function mountSidebar(element, session = null) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  if (!["Customer", "Supporter"].includes(session?.role)) {
    element.querySelectorAll("[data-user-only]").forEach((link) => link.remove());
  }
  if (session?.role !== "MapModerator") {
    element.querySelectorAll("[data-map-moderator-only]").forEach((link) => link.remove());
  }

  if (session?.loginType !== "STAFF" || !["Administrator", "Dispatcher", "MapModerator"].includes(session?.role)) {
    element.querySelectorAll("[data-account-management]").forEach(link => link.remove());
  }
  const currentPath = window.location.pathname.toLowerCase();
  element.querySelectorAll("[data-nav-group]").forEach((group) => {
    if (currentPath.includes(group.dataset.navGroup.toLowerCase())) group.open = true;
  });
  element.querySelectorAll("[data-nav-path]").forEach((link) => {
    if (currentPath.endsWith(link.dataset.navPath.toLowerCase()) ||
        (link.dataset.navSection && currentPath.includes(link.dataset.navSection.toLowerCase()))) {
      link.setAttribute("aria-current", "page");
    }
  });
}
