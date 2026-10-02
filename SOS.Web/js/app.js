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
  safetyCircle: "/pages/safety-circle/safety-circle.html",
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
  const mapPage = document.querySelector('[data-feature="map"]');
  if (mapPage) {
    const { mountMap } = await import("./pages/mapPage.js");
    await mountMap(mapPage);
  }
  document.dispatchEvent(new CustomEvent("sos:app-ready", { detail: { routes } }));
}

bootstrap().catch((error) => console.error("Application bootstrap failed.", error));

export { routes };
