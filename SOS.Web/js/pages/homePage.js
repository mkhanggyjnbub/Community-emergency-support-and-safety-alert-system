import { storage } from "../utils/storage.js";
import { mountLayout } from "../components/layout.js";
import { mountHomeMotion } from "./homeMotion.js";

const webRoot = new URL("../../", import.meta.url);
const userRoutes = Object.freeze({
  circle: "pages/safety-circle/safety-circle.html",
  map: "pages/map/map.html",
  notifications: "pages/notification/notification.html",
  settings: "pages/settings/settings.html",
});

const sharedHeader = document.querySelector('[data-component="navbar"]');
await mountLayout();

const demos = Object.freeze({
  circle: { title: "Your circle", description: "People you trust, always within reach.", caption: "Feature illustration · No real location is shown." },
  places: { title: "Support close to you", description: "Explore medical facilities and safety locations.", caption: "Illustrated locations · Open the map to view live data." },
  sharing: { title: "You choose what to share", description: "Manage who can see your location.", caption: "Sharing permission illustration · Your location is not used." },
});
const tabs = [...document.querySelectorAll("[data-demo-tab]")];
function selectDemo(tab) {
  const selected = tab.dataset.demoTab;
  document.querySelector(".map-connections").hidden = selected !== "circle";
  for (const item of tabs) {
    item.setAttribute("aria-selected", String(item === tab));
    item.tabIndex = item === tab ? 0 : -1;
  }
  document.querySelectorAll("[data-demo-layer]").forEach((layer) => {
    layer.hidden = layer.dataset.demoLayer !== selected;
    if (!layer.hidden && !window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      layer.animate([{ opacity: 0, transform: "translateY(10px)" }, { opacity: 1, transform: "translateY(0)" }], { duration: 350, easing: "cubic-bezier(.22,1,.36,1)" });
    }
  });
  document.querySelector("[data-demo-title]").textContent = demos[selected].title;
  document.querySelector("[data-demo-description]").textContent = demos[selected].description;
  const panel = document.getElementById("demo-explanation");
  panel.textContent = demos[selected].caption;
  panel.setAttribute("aria-labelledby", tab.id);
}
tabs.forEach((tab, index) => {
  tab.addEventListener("click", () => selectDemo(tab));
  tab.addEventListener("keydown", (event) => {
    let next;
    if (event.key === "ArrowRight" || event.key === "ArrowDown") next = (index + 1) % tabs.length;
    if (event.key === "ArrowLeft" || event.key === "ArrowUp") next = (index + tabs.length - 1) % tabs.length;
    if (event.key === "Home") next = 0;
    if (event.key === "End") next = tabs.length - 1;
    if (next === undefined) return;
    event.preventDefault();
    selectDemo(tabs[next]);
    tabs[next].focus();
  });
});

const helpDialog = document.querySelector("[data-help-dialog]");
document.querySelector("[data-open-help]").addEventListener("click", () => {
  helpDialog.showModal();
  if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
    helpDialog.animate([{ opacity: 0, transform: "translateY(14px) scale(.98)" }, { opacity: 1, transform: "translateY(0) scale(1)" }], { duration: 280, easing: "cubic-bezier(.22,1,.36,1)" });
  }
});
document.querySelector("[data-close-help]").addEventListener("click", () => helpDialog.close());
helpDialog.addEventListener("click", (event) => {
  const bounds = helpDialog.getBoundingClientRect();
  if (event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) helpDialog.close();
});

let disposeMotion;
let disposeUnreadBadge;
let leavingPage = false;
void mountHomeMotion().then((dispose) => {
  if (leavingPage) dispose();
  else disposeMotion = dispose;
}).catch((error) => {
  // Motion is optional; all navigation and content continue working without it.
  console.warn("Homepage motion is unavailable; the static page remains usable.", error.message);
});
window.addEventListener("pagehide", (event) => {
  // The back-forward cache preserves animations; revert only when unloading.
  if (event.persisted) return;
  leavingPage = true;
  disposeMotion?.();
  disposeUnreadBadge?.();
}, { once: true });
let sessionRequest = false;
async function personalizeHome() {
  if (sessionRequest) return;
  sessionRequest = true;
  const message = document.querySelector("[data-session-message]");
  const retry = document.querySelector("[data-session-retry]");
  retry.disabled = true;
  message.hidden = true;
  try {
    // Public visitors do not need API configuration or a backend connection.
    if (!storage.get("accessToken")) return;
    const sessionId = storage.get("authSessionId");
    const { authService, roleDestination } = await import("../services/authService.js");
    const session = await authService.getSession();
    if (!session || storage.get("authSessionId") !== sessionId || !storage.get("accessToken")) return;
    await mountLayout(document, session);
    disposeUnreadBadge?.();
    const { mountUnreadNotificationBadge } = await import("../components/unreadNotificationBadge.js");
    disposeUnreadBadge = mountUnreadNotificationBadge();
    const destination = roleDestination(session);
    const customer = session.loginType === "USER" && ["Customer", "Supporter"].includes(session.role);
    document.querySelectorAll("[data-account-link]").forEach((link) => {
      link.textContent = "Your account ↗";
      link.href = new URL(customer ? "pages/profile/profile.html" : destination, webRoot).href;
    });
    document.querySelectorAll("[data-start-link]").forEach((link) => {
      link.textContent = customer ? "Open your circle ↗" : "Open dashboard ↗";
      link.href = new URL(customer ? userRoutes.circle : destination, webRoot).href;
    });
    document.querySelectorAll("[data-user-route]").forEach((link) => {
      link.href = new URL(customer ? userRoutes[link.dataset.userRoute] : destination, webRoot).href;
    });
  } catch (error) {
    if (error.status !== 401 && error.status !== 403) message.hidden = false;
  } finally {
    sessionRequest = false;
    retry.disabled = false;
  }
}
document.querySelector("[data-session-retry]").addEventListener("click", personalizeHome);
window.addEventListener("pageshow", (event) => {
  if (!event.persisted) return;
  void mountLayout().then(personalizeHome);
});
void personalizeHome().finally(() => import("../app.js"));
