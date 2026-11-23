const profileTemplateUrl = new URL("../../components/layout/sidebar.html", import.meta.url);
const staffTemplateUrl = new URL("../../components/layout/staff-sidebar.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

export async function mountSidebar(element, session = null) {
  const isStaff = session?.loginType === "STAFF";
  const response = await fetch(isStaff ? staffTemplateUrl : profileTemplateUrl);
  if (!response.ok) throw new Error(`Could not load shared sidebar (${response.status}).`);
  element.innerHTML = await response.text();
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  if (!isStaff || session?.role !== 'Dispatcher') element.querySelectorAll('[data-supporter-coordination]').forEach(link => link.remove());
  if (!["Administrator", "Dispatcher", "MapModerator"].includes(session?.role)) element.querySelectorAll("[data-report-management]").forEach(link => link.remove());
  if (!isStaff || session?.role !== "Administrator") element.querySelectorAll("[data-credibility-rule-management]").forEach(link => link.remove());
  if (!isStaff || session?.role !== 'Administrator') element.querySelectorAll('[data-system-log]').forEach(link => link.remove());
  if (!isStaff || !['Administrator', 'MapModerator'].includes(session?.role)) element.querySelectorAll('[data-statistics-management]').forEach(link => link.remove());
  if (!isStaff || session?.role !== 'Administrator') element.querySelectorAll('[data-evidence-access-management]').forEach(link => link.remove());
  if (!isStaff || session?.role !== 'Dispatcher') element.querySelectorAll('[data-supporter-registration-management]').forEach(link => link.remove());
  if (isStaff) {
    if (session?.role !== "MapModerator") {
      element.querySelectorAll("[data-map-moderator-only]").forEach((link) => link.remove());
    }
    if (session?.role !== "Administrator") {
      element.querySelectorAll("[data-account-management]").forEach((link) => link.remove());
    }
  } else if (!["Customer", "Supporter"].includes(session?.role)) {
    element.querySelectorAll("[data-user-only]").forEach((link) => link.remove());
  }
  if (!isStaff || session?.role !== 'Dispatcher') element.querySelectorAll('[data-dispatcher-only]').forEach(link => link.remove());
  const currentPath = window.location.pathname.toLowerCase();
  if (!isStaff) element.dataset.profileNavigation = "";
  element.querySelectorAll("[data-nav-path]").forEach((link) => {
    if (currentPath.endsWith(link.dataset.navPath.toLowerCase()) ||
      (link.dataset.navSection && currentPath.includes(link.dataset.navSection.toLowerCase()))) {
      link.setAttribute("aria-current", "page");
    }
  });
}
