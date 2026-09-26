import { mountNavbar } from "./components/navbar.js";
import { mountSidebar } from "./components/sidebar.js";

const routes = Object.freeze({
  dashboard: "/pages/dashboard/dashboard.html",
  sos: "/pages/sos/sos-monitoring.html",
  rescue: "/pages/rescue/rescue-management.html",
  map: "/pages/map/map.html",
  notifications: "/pages/notification/notification.html",
  users: "/pages/user/user-management.html",
  profile: "/pages/profile/profile.html",
});

async function bootstrap() {
  const tasks = [];
  document.querySelectorAll('[data-component="navbar"]').forEach((element) => {
    tasks.push(mountNavbar(element));
  });
  document.querySelectorAll('[data-component="sidebar"]').forEach((element) => {
    tasks.push(mountSidebar(element));
  });
  await Promise.all(tasks);
  document.dispatchEvent(new CustomEvent("sos:app-ready", { detail: { routes } }));
}

bootstrap().catch((error) => console.error("Application bootstrap failed.", error));

export { routes };
