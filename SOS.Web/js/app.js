import { mountNavbar } from "./components/navbar.js";
import { mountSidebar } from "./components/sidebar.js";
import { authSession } from "./utils/authSession.js";

const routes = Object.freeze({
  dashboard: "/pages/dashboard/dashboard.html",
  sos: "/pages/sos/sos-monitoring.html",
  rescue: "/pages/rescue/rescue-management.html",
  map: "/pages/map/map.html",
  notifications: "/pages/notification/notification.html",
  users: "/pages/user/user-management.html",
  staff: "/pages/staff/staff-management.html",
  profile: "/pages/profile/profile.html",
  safetyCircle: "/pages/safety-circle/safety-circle.html",
});

async function bootstrap() {
  const session = authSession.get();
  const isChangePasswordPage = window.location.pathname
    .toLowerCase()
    .endsWith("/pages/auth/change-password.html");
  if (session?.mustChangePassword && !isChangePasswordPage) {
    window.location.replace("/pages/auth/change-password.html");
    return;
  }

  const adminPage = document.querySelector("[data-requires-admin]");
  if (adminPage && !authSession.isAdministrator()) {
    if (!authSession.get()) {
      const returnUrl = `${window.location.pathname}${window.location.search}`;
      window.location.replace(
        `/pages/auth/login.html?returnUrl=${encodeURIComponent(returnUrl)}`,
      );
      return;
    }
    adminPage.replaceChildren();
    const heading = document.createElement("h1");
    heading.textContent = "Access denied";
    const message = document.createElement("p");
    message.textContent = "Only Administrator staff accounts can access this page.";
    adminPage.append(heading, message);
  }

  const tasks = [];
  document.querySelectorAll('[data-component="navbar"]').forEach((element) => {
    tasks.push(mountNavbar(element));
  });
  document.querySelectorAll('[data-component="sidebar"]').forEach((element) => {
    tasks.push(mountSidebar(element));
  });
  await Promise.all(tasks);
  const loginPage = document.querySelector('[data-feature="login"]');
  if (loginPage) {
    const { mountLoginPage } = await import("./pages/loginPage.js");
    mountLoginPage(loginPage);
  }
  const changePasswordPage = document.querySelector('[data-feature="change-password"]');
  if (changePasswordPage) {
    const { mountChangePasswordPage } = await import("./pages/changePasswordPage.js");
    mountChangePasswordPage(changePasswordPage);
  }
  if (adminPage && !authSession.isAdministrator()) return;
  const userManagementPage = document.querySelector('[data-feature="user-management"]');
  if (userManagementPage) {
    const { mountUserManagementPage } = await import("./pages/userManagementPage.js");
    mountUserManagementPage(userManagementPage);
  }
  const staffManagementPage = document.querySelector('[data-feature="staff-management"]');
  if (staffManagementPage) {
    const { mountStaffManagementPage } = await import("./pages/staffManagementPage.js");
    mountStaffManagementPage(staffManagementPage);
  }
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
  document.dispatchEvent(new CustomEvent("sos:app-ready", { detail: { routes } }));
}

bootstrap().catch((error) => console.error("Application bootstrap failed.", error));

export { routes };
