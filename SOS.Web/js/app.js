import { mountLayout } from "./components/layout.js";
import { authService, loginPage, roleDestination } from "./services/authService.js";
import { createSignalRClient } from "./realtime/signalrClient.js?v=20261101.2";
import { API_CONFIG } from "../config/apiConfig.js";
import { liveLocationSharingService } from "./services/liveLocationSharingService.js";
import { notificationService } from "./services/notificationService.js";
import { confirmLogout } from "./components/logoutConfirmation.js";
import { mountUnreadNotificationBadge } from "./components/unreadNotificationBadge.js";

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
  reports: new URL("pages/report/report-management.html", webRoot).href,
  penalties: new URL("pages/admin/penalties.html", webRoot).href,
});

let signalRLibraryPromise;
let realtimeStopped = false;
let realtimeRetryTimer = null;
let realtimeStartPromise = null;
let realtimeClient = null;
let realtimeStarted = false;
let activeSession = null;
let emergencySyncTimer = null;
let emergencySyncPromise = null;
const shownEmergencyNotificationIds = new Set();

function emergencyPopupStorageKey() {
  return activeSession?.userId ? `sos:emergency-popups:${activeSession.userId}` : null;
}

function wasEmergencyNotificationShown(notificationId) {
  if (shownEmergencyNotificationIds.has(notificationId)) return true;
  const key = emergencyPopupStorageKey();
  if (!key) return false;
  try {
    const ids = JSON.parse(sessionStorage.getItem(key) || "[]");
    if (Array.isArray(ids) && ids.includes(notificationId)) {
      shownEmergencyNotificationIds.add(notificationId);
      return true;
    }
  } catch {
    // The in-memory set still prevents duplicates when session storage is unavailable.
  }
  return false;
}

function rememberEmergencyNotification(notificationId) {
  shownEmergencyNotificationIds.add(notificationId);
  const key = emergencyPopupStorageKey();
  if (!key) return;
  try {
    const stored = JSON.parse(sessionStorage.getItem(key) || "[]");
    const ids = Array.isArray(stored) ? stored.filter((id) => id !== notificationId) : [];
    ids.push(notificationId);
    sessionStorage.setItem(key, JSON.stringify(ids.slice(-100)));
  } catch {
    // Popup delivery must not depend on browser storage availability.
  }
}

function showEmergencyNotification(notification) {
  if (notification?.notificationType !== "emergency" ||
      !["Customer", "Supporter"].includes(activeSession?.role) ||
      !notification.notificationId ||
      wasEmergencyNotificationShown(notification.notificationId)) return;
  rememberEmergencyNotification(notification.notificationId);
  const dialog = document.createElement("dialog");
  dialog.className = "emergency-notification-popup";
  const badge = document.createElement("div");
  badge.className = "emergency-notification-popup__badge";
  badge.textContent = "EMERGENCY ALERT";
  const title = document.createElement("h2");
  title.textContent = notification.title || "Emergency alert";
  const sender = document.createElement("p");
  sender.className = "emergency-notification-popup__sender";
  sender.textContent = `From: ${notification.senderName || "Community SOS"} (${notification.senderRole || "Dispatcher"})`;
  const content = document.createElement("p");
  content.className = "emergency-notification-popup__content";
  content.textContent = notification.summary || "";
  const time = document.createElement("p");
  time.className = "emergency-notification-popup__time";
  time.textContent = `Alert time: ${new Intl.DateTimeFormat("en-GB", {
    timeZone: "Asia/Ho_Chi_Minh", dateStyle: "medium", timeStyle: "short",
  }).format(new Date(notification.createdAt))} (UTC+7)`;
  const close = document.createElement("button");
  close.type = "button";
  close.textContent = "Acknowledge";
  close.addEventListener("click", () => dialog.close());
  dialog.append(badge, title, sender, content, time, close);
  dialog.addEventListener("close", () => dialog.remove(), { once: true });
  document.body.append(dialog);
  dialog.showModal();
}

function syncEmergencyNotifications() {
  if (!["Customer", "Supporter"].includes(activeSession?.role)) return Promise.resolve();
  if (emergencySyncPromise) return emergencySyncPromise;
  emergencySyncPromise = notificationService.listNotifications()
    .then((notifications) => {
      if (!Array.isArray(notifications)) return;
      const emergency = notifications.find((notification) =>
        notification.notificationType === "emergency" &&
        !notification.isRead &&
        !wasEmergencyNotificationShown(notification.notificationId));
      if (emergency) showEmergencyNotification(emergency);
    })
    .catch(() => {
      // Realtime remains available when the inbox endpoint is temporarily unavailable.
    })
    .finally(() => { emergencySyncPromise = null; });
  return emergencySyncPromise;
}

function startEmergencyNotificationSync() {
  if (!["Customer", "Supporter"].includes(activeSession?.role) || emergencySyncTimer !== null) return;
  void syncEmergencyNotifications();
  emergencySyncTimer = window.setInterval(() => void syncEmergencyNotifications(), 15000);
}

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

async function startNotificationRealtime() {
  if (realtimeStopped) return;
  if (realtimeStarted) return;
  if (realtimeStartPromise) return realtimeStartPromise;
  realtimeStartPromise = (async () => {
    await loadSignalRLibrary();
    if (realtimeStopped) return;
    const restartingExistingClient = Boolean(realtimeClient);
    if (!realtimeClient) {
      realtimeClient = createSignalRClient();
      realtimeClient.onNotificationReceived((notification) => {
        showEmergencyNotification(notification);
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
      realtimeClient.onCommentCreated((change) => {
        document.dispatchEvent(new CustomEvent("sos:comment-created", { detail: change }));
      });
      realtimeClient.onCommentDeleted((change) => {
        document.dispatchEvent(new CustomEvent("sos:comment-deleted", { detail: change }));
      });
      realtimeClient.onReconnected(() => {
        document.dispatchEvent(new Event("sos:notification-sync"));
        document.dispatchEvent(new Event("sos:location-sync"));
        document.dispatchEvent(new Event("sos:checkpoint-sync"));
        document.dispatchEvent(new Event("sos:dangerous-route-sync"));
        document.dispatchEvent(new Event("sos:comment-reconnected"));
      });
      realtimeClient.onClosed(() => {
        realtimeStarted = false;
        retryNotificationRealtime();
      });
    }
    await realtimeClient.start();
    realtimeStarted = true;
    if (restartingExistingClient) {
      document.dispatchEvent(new Event("sos:comment-reconnected"));
    }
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

async function joinCommentRealtime(targetType, targetId) {
  await startNotificationRealtime();
  if (!realtimeClient || !realtimeStarted) throw new Error("Realtime is unavailable.");
  await realtimeClient.joinCommentGroup(targetType, targetId);
}

async function leaveCommentRealtime(targetType, targetId) {
  if (!realtimeClient || !realtimeStarted) return;
  await realtimeClient.leaveCommentGroup(targetType, targetId);
}

document.addEventListener("sos:comment-join-request", (event) => {
  const { targetType, targetId, resolve, reject } = event.detail ?? {};
  void joinCommentRealtime(targetType, targetId).then(resolve, reject);
});

document.addEventListener("sos:comment-leave-request", (event) => {
  const { targetType, targetId, resolve, reject } = event.detail ?? {};
  void leaveCommentRealtime(targetType, targetId).then(resolve, reject);
});

async function bootstrap() {
  let activeLoginType = "USER";
  let session = null;
  const accountPage = /\/pages\/user\/user-(management|detail|create)(?:\.html)?$/.test(window.location.pathname);
  const reportPage = window.location.pathname.includes("/pages/report/");
  if (document.querySelector(".app-shell")) {
    const shell = document.querySelector(".app-shell");
    const reportMapPage = document.querySelector('[data-feature="map"]') && /(?:[?#&])reportId=/.test(window.location.href);
    const staffPage = accountPage || reportPage || reportMapPage || [
      routes.dashboard,
      routes.sos,
      routes.map,
      routes.mapModeration,
      routes.dangerousRouteModeration,
      routes.violationBehaviors,
      routes.penalties,
      routes.reports,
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
      if (reportPage && (session.loginType !== 'STAFF' || !['Administrator', 'Dispatcher', 'MapModerator'].includes(session.role))) {
        window.location.replace(roleDestination(session) ?? loginPage('STAFF')); return;
      }
      activeLoginType = session.loginType;
      activeSession = session;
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
        activeSession = null;
        shownEmergencyNotificationIds.clear();
        await authService.logout();
      } catch (error) {
        console.warn("Server logout failed; local session was cleared.", error.status);
      } finally {
        window.location.assign(loginPage(activeLoginType));
      }
    });
  });
  if (session) {
    document.addEventListener("sos:notification-sync", () => void syncEmergencyNotifications());
    document.addEventListener("sos:logout", () => {
      realtimeStopped = true;
      if (realtimeRetryTimer !== null) window.clearTimeout(realtimeRetryTimer);
      if (emergencySyncTimer !== null) window.clearInterval(emergencySyncTimer);
      realtimeRetryTimer = null;
      emergencySyncTimer = null;
      realtimeStarted = false;
      void realtimeClient?.stop();
    }, { once: true });
    mountUnreadNotificationBadge();
    startEmergencyNotificationSync();
    void startNotificationRealtime();
  }
  const notificationPage = document.querySelector('[data-feature="notifications"]');
  if (notificationPage) {
    const { mountNotificationPage } = await import("./pages/notificationPage.js");
    mountNotificationPage(notificationPage, loginPage(activeLoginType), session);
  }
  const safetyCirclePage = document.querySelector('[data-feature="safety-circle"]');
  if (safetyCirclePage) {
    const { mountSafetyCircle } = await import("./pages/safetyCirclePage.js");
    mountSafetyCircle(safetyCirclePage, session);
  }
  const mapPage = document.querySelector('[data-feature="map"]');
  if (mapPage) {
    const { mountMap } = await import("./pages/mapPage.js?v=20261103.2");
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
