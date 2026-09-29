import { authSession } from "../utils/authSession.js";

const templateUrl = new URL("../../components/layout/sidebar.html", import.meta.url);

export async function mountSidebar(element) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();

  const session = authSession.get();
  const loginType = session?.loginType?.toUpperCase();
  if (loginType !== "STAFF") {
    element.querySelectorAll("[data-staff-nav]").forEach((link) => link.remove());
  }
  if (loginType !== "USER") {
    element.querySelectorAll("[data-user-nav]").forEach((link) => link.remove());
  }
  if (!authSession.isAdministrator()) {
    element.querySelectorAll("[data-admin-nav]").forEach((link) => link.remove());
  }

  const currentPath = window.location.pathname.toLowerCase();
  element.querySelectorAll("[data-nav-path]").forEach((link) => {
    if (currentPath.endsWith(link.dataset.navPath.toLowerCase())) {
      link.setAttribute("aria-current", "page");
    }
  });
}
