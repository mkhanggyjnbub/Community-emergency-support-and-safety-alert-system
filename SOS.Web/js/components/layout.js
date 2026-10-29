import { mountNavbar } from "./navbar.js?v=20261019.2";
import { mountSidebar } from "./sidebar.js?v=20261019.2";
import { mountFooter } from "./footer.js?v=20261019.1";

/** Mount shared chrome and the sidebar appropriate for the signed-in session. */
export async function mountLayout(root = document, session = null) {
  if (root.matches?.(".app-shell")) {
    if (!root.id) root.id = "top";
    if (session?.loginType === "STAFF") root.dataset.layout = "staff";
    let header = root.querySelector(':scope > [data-component="navbar"]');
    if (!header) {
      header = document.createElement("header");
      header.dataset.component = "navbar";
      root.prepend(header);
    }
    if (["profile", "staff"].includes(root.dataset.layout) && !root.querySelector(':scope > [data-component="sidebar"]')) {
      const sidebar = document.createElement("aside");
      sidebar.dataset.component = "sidebar";
      header.after(sidebar);
    }
    if (!root.querySelector(':scope > [data-component="footer"]')) {
      const footer = document.createElement("footer");
      footer.dataset.component = "footer";
      root.append(footer);
    }
  }

  const tasks = [];
  for (const [component, mount] of [["navbar", mountNavbar], ["sidebar", mountSidebar], ["footer", mountFooter]]) {
    root.querySelectorAll(`[data-component="${component}"]`).forEach((element) => {
      tasks.push(mount(element, session));
    });
  }
  await Promise.all(tasks);
}
