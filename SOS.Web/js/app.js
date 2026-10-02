import { mountNavbar } from "./components/navbar.js";
import { mountSidebar } from "./components/sidebar.js";
import { authService, loginPage, roleDestination } from "./services/authService.js";

const webRoot = new URL("../", import.meta.url);
const routes = Object.freeze({
<<<<<<< HEAD
  dashboard: "/pages/dashboard/dashboard.html",
  sos: "/pages/sos/sos-monitoring.html",
  rescue: "/pages/rescue/rescue-management.html",
  map: "/pages/map/map.html",
  notifications: "/pages/notification/notification.html",
  users: "/pages/user/user-management.html",
  profile: "/pages/profile/profile.html",
  safetyCircle: "/pages/safety-circle/safety-circle.html",
=======
  dashboard: new URL("pages/dashboard/dashboard.html", webRoot).href,
  sos: new URL("pages/sos/sos-monitoring.html", webRoot).href,
  rescue: new URL("pages/rescue/rescue-management.html", webRoot).href,
  map: new URL("pages/map/map.html", webRoot).href,
  notifications: new URL("pages/notification/notification.html", webRoot).href,
  users: new URL("pages/user/user-management.html", webRoot).href,
  profile: new URL("pages/profile/staff_profile.html", webRoot).href,
  safetyCircle: new URL("pages/safety-circle/safety-circle.html", webRoot).href,
  contacts: new URL("pages/contact/contacts.html", webRoot).href,
>>>>>>> origin/develop
});

async function bootstrap() {
  let activeLoginType = "USER";
  let session = null;
  if (document.querySelector(".app-shell")) {
    const shell = document.querySelector(".app-shell");
    const staffPage = [routes.dashboard, routes.sos, routes.map].includes(window.location.href);
    activeLoginType = staffPage ? "STAFF" : "USER";
    shell.hidden = true;
    try {
      session = await authService.getSession();
      if (!session) {
        window.location.replace(loginPage(activeLoginType));
        return;
      }
      activeLoginType = session.loginType;
    } catch (error) {
      if (error.status === 401 || error.status === 403) {
        window.location.replace(loginPage(activeLoginType));
        return;
      }
      const message = document.createElement("p");
      message.textContent = "Could not verify your session. Please refresh to try again.";
      message.setAttribute("role", "alert");
      document.body.append(message);
      return;
    }
    shell.hidden = false;
  }

  const tasks = [];
  document.querySelectorAll('[data-component="navbar"]').forEach((element) => {
    tasks.push(mountNavbar(element));
  });
  document.querySelectorAll('[data-component="sidebar"]').forEach((element) => {
    tasks.push(mountSidebar(element, session));
  });
  await Promise.all(tasks);
<<<<<<< HEAD
=======

  document.querySelectorAll('[data-component="navbar"] a:last-child').forEach((link) => {
    link.textContent = "Logout";
    link.href = loginPage(activeLoginType);
    link.dataset.logout = "";
  });
  document.querySelectorAll("[data-logout]").forEach((link) => {
    link.addEventListener("click", async (event) => {
      event.preventDefault();
      try {
        await authService.logout();
      } catch (error) {
        console.warn("Server logout failed; local session was cleared.", error.status);
      } finally {
        window.location.assign(loginPage(activeLoginType));
      }
    });
  });
>>>>>>> origin/develop
  const safetyCirclePage = document.querySelector('[data-feature="safety-circle"]');
  if (safetyCirclePage) {
    const { mountSafetyCircle } = await import("./pages/safetyCirclePage.js");
    mountSafetyCircle(safetyCirclePage);
  }
  const safetyCircleJoinPage = document.querySelector('[data-feature="safety-circle-join"]');
  if (safetyCircleJoinPage) {
    const { mountSafetyCircleJoin } = await import("./pages/safetyCircleJoinPage.js");
    mountSafetyCircleJoin(safetyCircleJoinPage);
  }
<<<<<<< HEAD
  const mapPage = document.querySelector('[data-feature="map"]');
  if (mapPage) {
    const { mountMap } = await import("./pages/mapPage.js");
    await mountMap(mapPage);
=======
  const contactsPage = document.querySelector('[data-feature="contacts"]');
  if (contactsPage) {
    if (!["Customer", "Supporter"].includes(session?.role)) {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountContactPage } = await import("./pages/contactPage.js");
    mountContactPage(contactsPage);
>>>>>>> origin/develop
  }
  document.dispatchEvent(new CustomEvent("sos:app-ready", { detail: { routes } }));
}

bootstrap().catch((error) => console.error("Application bootstrap failed.", error));

export { routes };
