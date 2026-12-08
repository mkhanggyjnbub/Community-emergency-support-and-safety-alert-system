const staffTemplateUrl = new URL("../../components/layout/staff-sidebar.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

export async function mountSidebar(element, session = null) {
  if (session?.loginType !== "STAFF") return;
  const { role } = session;
  const response = await fetch(staffTemplateUrl);
  if (!response.ok) throw new Error(`Could not load shared sidebar (${response.status}).`);
  element.innerHTML = await response.text();
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  if (role !== "Dispatcher") {
    element.querySelectorAll("[data-supporter-coordination]").forEach((link) => link.remove());
    element.querySelectorAll("[data-supporter-registration-management]").forEach((link) => link.remove());
    element.querySelectorAll("[data-dispatcher-only]").forEach((link) => link.remove());
  }
  if (role !== "Administrator") {
    element.querySelectorAll("[data-credibility-rule-management]").forEach((link) => link.remove());
    element.querySelectorAll("[data-system-log]").forEach((link) => link.remove());
    element.querySelectorAll("[data-evidence-access-management]").forEach((link) => link.remove());
    element.querySelectorAll("[data-account-management]").forEach((link) => link.remove());
  }
  if (role !== "MapModerator") {
    element.querySelectorAll("[data-map-moderator-only]").forEach((link) => link.remove());
  }
  if (!["Administrator", "MapModerator"].includes(role)) {
    element.querySelectorAll("[data-statistics-management]").forEach((link) => link.remove());
  }
  if (!["Administrator", "Dispatcher", "MapModerator"].includes(role)) {
    element.querySelectorAll("[data-report-management]").forEach((link) => link.remove());
  }
  const currentPath = window.location.pathname.toLowerCase();
  element.querySelectorAll("[data-nav-path]").forEach((link) => {
    if (currentPath.endsWith(link.dataset.navPath.toLowerCase()) ||
      (link.dataset.navSection && currentPath.includes(link.dataset.navSection.toLowerCase()))) {
      link.setAttribute("aria-current", "page");
    }
  });
}
