import { mountLayout } from "./components/layout.js";
import { authService, loginPage, roleDestination } from "./services/authService.js";
import { notificationService } from "./services/notificationService.js";
import { createSignalRClient } from "./realtime/signalrClient.js";
import { API_CONFIG } from "../config/apiConfig.js";
import { liveLocationSharingService } from "./services/liveLocationSharingService.js";
import { confirmLogout } from "./components/logoutConfirmation.js";

const webRoot = new URL("../", import.meta.url);
const routes = Object.freeze({
  dashboard: new URL("pages/dashboard/dashboard.html", webRoot).href,
  sos: new URL("pages/sos/sos-monitoring.html", webRoot).href,
  rescue: new URL("pages/rescue/rescue-management.html", webRoot).href,
  map: new URL("pages/map/map.html", webRoot).href,
  mapModeration: new URL("pages/map/checkpoint-moderation.html", webRoot).href,
  dangerousRouteModeration: new URL("pages/map/dangerous-route-moderation.html", webRoot).href,
  notifications: new URL("pages/notification/notification.html", webRoot).href,
  users: new URL("pages/user/user-management.html", webRoot).href,
  profile: new URL("pages/profile/profile.html", webRoot).href,
  safetyCircle: new URL("pages/safety-circle/safety-circle.html", webRoot).href,
  settings: new URL("pages/settings/settings.html", webRoot).href,
  contactSettings: new URL("pages/settings/contact-settings.html", webRoot).href,
  evidence: new URL("pages/evidence/evidence.html", webRoot).href,
  violationBehaviors: new URL("pages/admin/violation-behaviors.html", webRoot).href,
  penalties: new URL("pages/admin/penalties.html", webRoot).href,
});

let signalRLibraryPromise;
let realtimeStopped = false;
let realtimeRetryTimer = null;
let realtimeStartPromise = null;
let realtimeClient = null;

function retryNotificationRealtime() {
  if (realtimeStopped || realtimeRetryTimer !== null) return;
  realtimeRetryTimer = window.setTimeout(() => {
    realtimeRetryTimer = null;
    void startNotificationRealtime();
  }, 15000);
}

function loadSignalRLibrary() {
  if (globalThis.signalR) return Promise.resolve();
  if (!signalRLibraryPromise) {
    signalRLibraryPromise = new Promise((resolve, reject) => {
      const script = document.createElement("script");
      script.src = API_CONFIG.signalRClientUrl;
      script.onload = () => globalThis.signalR
        ? resolve()
        : reject(new Error("SignalR client is unavailable."));
      script.onerror = () => reject(new Error("SignalR client could not load."));
      document.head.append(script);
    }).catch((error) => {
      signalRLibraryPromise = null;
      throw error;
    });
  }
  return signalRLibraryPromise;
}

function mountUnreadBadge() {
  const badge = document.querySelector("[data-unread-badge]");
  if (!badge) return;
  const bell = badge.closest("[data-notification-link]");
  let loadSequence = 0;
  async function refresh() {
    const sequence = ++loadSequence;
    try {
      const notifications = await notificationService.listNotifications();
      if (sequence !== loadSequence || !Array.isArray(notifications)) return;
      const unread = notifications.filter((item) => !item.isRead).length;
      badge.textContent = unread > 99 ? "99+" : String(unread);
      badge.hidden = unread === 0;
      bell?.setAttribute("aria-label", unread === 0
        ? "Notifications" : `Notifications, ${unread} unread`);
    } catch {
      // Keep the last confirmed count until REST can synchronize again.
    }
  }
  document.addEventListener("sos:notification-received", refresh);
  document.addEventListener("sos:notification-read", refresh);
  document.addEventListener("sos:notification-sync", refresh);
  void refresh();
}

async function startNotificationRealtime() {
  if (realtimeStopped) return;
  if (realtimeStartPromise) return realtimeStartPromise;
  realtimeStartPromise = (async () => {
    await loadSignalRLibrary();
    if (realtimeStopped) return;
    if (!realtimeClient) {
      realtimeClient = createSignalRClient();
      realtimeClient.onNotificationReceived((notification) => {
        document.dispatchEvent(new CustomEvent("sos:notification-received", {
          detail: notification,
        }));
      });
      realtimeClient.onLocationSharingStarted((location) => {
        document.dispatchEvent(new CustomEvent("sos:location-updated", { detail: location }));
      });
      realtimeClient.onLocationUpdated((location) => {
        document.dispatchEvent(new CustomEvent("sos:location-updated", { detail: location }));
      });
      realtimeClient.onLocationSharingStopped((state) => {
        document.dispatchEvent(new CustomEvent("sos:location-stopped", { detail: state }));
      });
      realtimeClient.onLocationAccessRevoked((state) => {
        document.dispatchEvent(new CustomEvent("sos:location-access-revoked", { detail: state }));
      });
      realtimeClient.onCheckpointChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:checkpoint-changed", { detail: change }));
      });
      realtimeClient.onDangerousRouteChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:dangerous-route-changed", { detail: change }));
      });
      realtimeClient.onReconnected(() => {
        document.dispatchEvent(new Event("sos:notification-sync"));
        document.dispatchEvent(new Event("sos:location-sync"));
        document.dispatchEvent(new Event("sos:checkpoint-sync"));
        document.dispatchEvent(new Event("sos:dangerous-route-sync"));
      });
      realtimeClient.onClosed(retryNotificationRealtime);
    }
    await realtimeClient.start();
    document.dispatchEvent(new Event("sos:notification-sync"));
    document.dispatchEvent(new Event("sos:location-sync"));
    document.dispatchEvent(new Event("sos:checkpoint-sync"));
    document.dispatchEvent(new Event("sos:dangerous-route-sync"));
  })().catch(() => {
    // REST remains authoritative while realtime is unavailable.
    retryNotificationRealtime();
  }).finally(() => { realtimeStartPromise = null; });
  return realtimeStartPromise;
}

async function bootstrap() {
  let activeLoginType = "USER";
  let session = null;
  const accountPage = /\/pages\/user\/user-(management|detail|create)(?:\.html)?$/.test(window.location.pathname);
  if (document.querySelector(".app-shell")) {
    const shell = document.querySelector(".app-shell");
    const staffPage = accountPage || [
      routes.dashboard,
      routes.sos,
      routes.map,
      routes.mapModeration,
      routes.dangerousRouteModeration,
      routes.violationBehaviors,
      routes.penalties,
    ].includes(window.location.href);
    activeLoginType = staffPage ? "STAFF" : "USER";
    shell.hidden = true;
    try {
      session = await authService.getSession();
      if (!session) {
        window.location.replace(loginPage(activeLoginType));
        return;
      }
      if (accountPage && (session.loginType !== "STAFF" || !["Administrator", "Dispatcher", "MapModerator"].includes(session.role)
          || (/\/user-create(?:\.html)?$/.test(window.location.pathname) && session.role !== "Administrator"))) {
        window.location.replace(roleDestination(session) ?? loginPage("STAFF"));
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

  if (session && ["Customer", "Supporter"].includes(session.role)) {
    void liveLocationSharingService.initialize(session.userId).catch((error) => {
      document.dispatchEvent(new CustomEvent("sos:my-location-error", { detail: error }));
    });
  }

  await mountLayout(document.querySelector(".app-shell") ?? document, session);
  if (session?.role !== "Administrator") {
    document.querySelectorAll("[data-violation-viewer], [data-penalty-viewer]").forEach((link) => link.remove());
  }

  document.querySelectorAll("[data-logout]").forEach((link) => {
    link.addEventListener("click", async (event) => {
      event.preventDefault();
      if (link.disabled) return;
      link.disabled = true;
      if (!await confirmLogout()) {
        link.disabled = false;
        link.focus();
        return;
      }
      try {
        if (session && ["Customer", "Supporter"].includes(session.role)) {
          try { await liveLocationSharingService.stop(); }
          catch (error) { console.warn("Could not confirm location sharing stopped.", error); }
        }
        document.dispatchEvent(new Event("sos:logout"));
        await authService.logout();
      } catch (error) {
        console.warn("Server logout failed; local session was cleared.", error.status);
      } finally {
        window.location.assign(loginPage(activeLoginType));
      }
    });
  });
  if (session) {
    document.addEventListener("sos:logout", () => {
      realtimeStopped = true;
      if (realtimeRetryTimer !== null) window.clearTimeout(realtimeRetryTimer);
      realtimeRetryTimer = null;
      void realtimeClient?.stop();
    }, { once: true });
    mountUnreadBadge();
    void startNotificationRealtime();
  }
  const notificationPage = document.querySelector('[data-feature="notifications"]');
  if (notificationPage) {
    const { mountNotificationPage } = await import("./pages/notificationPage.js");
    mountNotificationPage(notificationPage, loginPage(activeLoginType));
  }
  const safetyCirclePage = document.querySelector('[data-feature="safety-circle"]');
  if (safetyCirclePage) {
    const { mountSafetyCircle } = await import("./pages/safetyCirclePage.js");
    mountSafetyCircle(safetyCirclePage, session);
  }
  const safetyCircleJoinPage = document.querySelector('[data-feature="safety-circle-join"]');
  if (safetyCircleJoinPage) {
    const { mountSafetyCircleJoin } = await import("./pages/safetyCircleJoinPage.js");
    mountSafetyCircleJoin(safetyCircleJoinPage);
  }
  const mapPage = document.querySelector('[data-feature="map"]');
  if (mapPage) {
    const { mountMap } = await import("./pages/mapPage.js?v=20261029.6");
    await mountMap(mapPage, session);
  }
  const checkpointModerationPage = document.querySelector('[data-feature="checkpoint-moderation"]');
  if (checkpointModerationPage) {
    if (session?.role !== "MapModerator") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountCheckpointModeration } = await import("./pages/checkpointModerationPage.js?v=20261029.2");
    await mountCheckpointModeration(checkpointModerationPage);
  }
  const dangerousRouteModerationPage = document.querySelector('[data-feature="dangerous-route-moderation"]');
  if (dangerousRouteModerationPage) {
    if (session?.role !== "MapModerator") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountDangerousRouteModeration } = await import("./pages/dangerousRouteModerationPage.js?v=20261029.2");
    await mountDangerousRouteModeration(dangerousRouteModerationPage);
  }
  const settingsHome = document.querySelector('[data-feature="settings-home"]');
  const contactSettingsPage = document.querySelector('[data-feature="contact-settings"]');
  const evidencePage = document.querySelector('[data-feature="evidence"]');
  if (settingsHome && !["Customer", "Supporter"].includes(session?.role)) {
    window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
    return;
  }
  if (settingsHome) {
    const { mountSettingsPage } = await import("./pages/settingsPage.js");
    mountSettingsPage(settingsHome);
  }
  if (contactSettingsPage) {
    if (!["Customer", "Supporter"].includes(session?.role)) {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountContactSettingsPage } = await import("./pages/contactSettingsPage.js");
    mountContactSettingsPage(contactSettingsPage);
  }
  if (evidencePage) {
    if (!["Customer", "Supporter"].includes(session?.role)) {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountEvidencePage } = await import("./pages/evidencePage.js");
    mountEvidencePage(evidencePage, session);
  }
  const violationBehaviorPage = document.querySelector('[data-feature="violation-behaviors"]');
  if (violationBehaviorPage) {
    if (session?.role !== "Administrator") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountViolationBehaviorPage } = await import("./pages/violationBehaviorPage.js");
    mountViolationBehaviorPage(violationBehaviorPage, {
      canManage: session.role === "Administrator",
    });
  }
  const penaltyPage = document.querySelector('[data-feature="penalties"]');
  if (penaltyPage) {
    if (session?.role !== "Administrator") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountPenaltyPage } = await import("./pages/penaltyPage.js");
    mountPenaltyPage(penaltyPage);
  }
  document.dispatchEvent(new CustomEvent("sos:app-ready", { detail: { routes } }));
}

bootstrap().catch((error) => console.error("Application bootstrap failed.", error));

export { routes };
