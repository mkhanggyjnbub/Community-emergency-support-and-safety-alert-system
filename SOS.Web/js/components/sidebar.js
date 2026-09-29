const templateUrl = new URL("../../components/layout/sidebar.html", import.meta.url);

export async function mountSidebar(element) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();

  const currentPath = window.location.pathname.toLowerCase();
  element.querySelectorAll("[data-nav-path]").forEach((link) => {
    if (currentPath.endsWith(link.dataset.navPath.toLowerCase())) {
      link.setAttribute("aria-current", "page");
    }
  });
}
