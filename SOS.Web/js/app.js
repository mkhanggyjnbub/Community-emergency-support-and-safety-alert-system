import { storage } from "./utils/storage.js";
import { sessionIdentity } from "./services/sessionCache.js";
import { recoverSessionVerification } from "./components/sessionRecovery.js";
import { mountLayout } from "./components/layout.js";
import { authService, loginPage, roleDestination } from "./services/authService.js";
import { createSignalRClient } from "./realtime/signalrClient.js?v=20261123.1";
import { createSupporterPresenceHeartbeat } from "./realtime/supporterPresenceHeartbeat.js?v=20261123.1";
import { API_CONFIG } from "../config/apiConfig.js";
import { liveLocationSharingService } from "./services/liveLocationSharingService.js";
import { notificationService } from "./services/notificationService.js";
import { confirmLogout } from "./components/logoutConfirmation.js";
import { mountUnreadNotificationBadge } from "./components/unreadNotificationBadge.js";
import {
  createManagedNotificationDialog,
  shouldShowManagedNotificationPopup,
} from "./components/managedNotificationPopup.js";

const webRoot = new URL("../", import.meta.url);
const routes = Object.freeze({
  dashboard: new URL("pages/dashboard/dashboard.html", webRoot).href,
  sos: new URL("pages/sos/sos-monitoring.html", webRoot).href,
  rescue: new URL("pages/rescue/rescue-management.html", webRoot).href,
  additionalRescueRequests: new URL("pages/rescue/additional-rescue-requests.html", webRoot).href,
  map: new URL("pages/map/map.html", webRoot).href,
  mapModeration: new URL("pages/map/checkpoint-moderation.html", webRoot).href,
  dangerousRouteModeration: new URL("pages/map/dangerous-route-moderation.html", webRoot).href,
  notifications: new URL("pages/notification/notification.html", webRoot).href,
  users: new URL("pages/user/user-management.html", webRoot).href,
  profile: new URL("pages/profile/profile.html", webRoot).href,
  safetyCircle: new URL("pages/safety-circle/safety-circle.html", webRoot).href,
  evidence: new URL("pages/evidence/evidence.html", webRoot).href,
  evidenceAccess: new URL("pages/evidence/evidence-access.html", webRoot).href,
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
let managedNotificationSyncTimer = null;
let managedNotificationSyncPromise = null;
let supportAvailabilityController = null;
const supporterPresenceHeartbeat = createSupporterPresenceHeartbeat({
  send: () => realtimeClient?.supporterHeartbeat(),
  onError: (error) => {
    console.warn("Could not refresh Supporter online presence.", error);
  },
});
const shownManagedNotificationIds = new Set();
const playedNotificationSoundIds = new Set();
const sosAlertAudioUrl = new URL("assets/audio/sos_alert.mp3", webRoot).href;
const sosSafeAudioUrl = new URL("assets/audio/sos_safe.mp3", webRoot).href;
const reinforcementInvitationAudioUrl = new URL(
  "assets/audio/reinforcement_invitation.mp3",
  webRoot,
).href;
const supportContinuedAudioUrl = new URL(
  "assets/audio/support_continued.mp3",
  webRoot,
).href;

function playNotificationSound(notification) {
  const supportedTypes = [
    "sos_alert",
    "sos_safe",
    "sos_cancelled",
    "additional_rescue_support",
    "sos_support_continued",
  ];
  const roleCanHear = notification?.notificationType === "sos_support_continued"
    ? ["Supporter", "Dispatcher"].includes(activeSession?.role)
    : activeSession?.role === "Supporter";
  if (!roleCanHear || !supportedTypes.includes(notification?.notificationType)) return;
  const notificationId = notification.notificationId;
  if (!notificationId || playedNotificationSoundIds.has(notificationId) || typeof Audio === "undefined") return;
  playedNotificationSoundIds.add(notificationId);
  const ended = ["sos_safe", "sos_cancelled"].includes(notification.notificationType);
  const audioUrl = notification.notificationType === "additional_rescue_support"
    ? reinforcementInvitationAudioUrl
    : notification.notificationType === "sos_support_continued"
      ? supportContinuedAudioUrl
      : ended ? sosSafeAudioUrl : sosAlertAudioUrl;
  const audio = new Audio(audioUrl);
  audio.play().catch((error) => {
    console.warn("Could not play the notification sound. Check browser autoplay permission and the audio asset.", error);
  });
}

function publishRealtimeState(connected) {
  document.documentElement.dataset.sosRealtimeState = connected ? "connected" : "disconnected";
  document.dispatchEvent(new Event(connected
    ? "sos:realtime-connected"
    : "sos:realtime-disconnected"));
}

function startSupporterPresenceHeartbeat() {
  if (activeSession?.role !== "Supporter" || activeSession?.loginType !== "USER" || !realtimeStarted) return;
  void supporterPresenceHeartbeat.start();
}

function stopSupporterPresenceHeartbeat() {
  supporterPresenceHeartbeat.stop();
}

function managedPopupStorageKey() {
  // Preserve acknowledgements stored by the previous emergency-only implementation.
  return activeSession?.userId ? `sos:emergency-popups:${activeSession.userId}` : null;
}

function wasManagedNotificationShown(notificationId) {
  if (shownManagedNotificationIds.has(notificationId)) return true;
  const key = managedPopupStorageKey();
  if (!key) return false;
  try {
    const ids = JSON.parse(sessionStorage.getItem(key) || "[]");
    if (Array.isArray(ids) && ids.includes(notificationId)) {
      shownManagedNotificationIds.add(notificationId);
      return true;
    }
  } catch {
    // The in-memory set still prevents duplicates when session storage is unavailable.
  }
  return false;
}

function rememberManagedNotification(notificationId) {
  shownManagedNotificationIds.add(notificationId);
  const key = managedPopupStorageKey();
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

function showManagedNotification(notification) {
  const alreadyShown = notification?.notificationId
    ? wasManagedNotificationShown(notification.notificationId)
    : false;
  if (!shouldShowManagedNotificationPopup(notification, activeSession?.role, alreadyShown)) return;
  const dialog = createManagedNotificationDialog(notification, document, async () => {
    await notificationService.getNotificationDetail(notification.notificationId);
    document.dispatchEvent(new Event("sos:notification-read"));
  });
  document.body.append(dialog);
  try {
    dialog.showModal();
    rememberManagedNotification(notification.notificationId);
  } catch (error) {
    dialog.remove();
    console.warn("Could not open the notification popup.", error);
  }
}

function publishReceivedNotification(notification) {
  playNotificationSound(notification);
  showManagedNotification(notification);
  document.dispatchEvent(new CustomEvent("sos:notification-received", {
    detail: notification,
  }));
}

function syncManagedNotifications() {
  if (!["Customer", "Supporter", "Dispatcher"].includes(activeSession?.role)) return Promise.resolve();
  if (managedNotificationSyncPromise) return managedNotificationSyncPromise;
  managedNotificationSyncPromise = notificationService.listNotifications()
    .then((notifications) => {
      if (!Array.isArray(notifications)) return;
      const nextNotification = notifications.find((notification) => {
        const alreadyShown = wasManagedNotificationShown(notification.notificationId);
        return shouldShowManagedNotificationPopup(notification, activeSession?.role, alreadyShown);
      });
      if (nextNotification) publishReceivedNotification(nextNotification);
    })
    .catch((error) => {
      // Realtime remains available when the inbox endpoint is temporarily unavailable.
      console.warn("Could not synchronize notification popups.", error);
    })
    .finally(() => { managedNotificationSyncPromise = null; });
  return managedNotificationSyncPromise;
}

function startManagedNotificationSync() {
  if (!["Customer", "Supporter", "Dispatcher"].includes(activeSession?.role) || managedNotificationSyncTimer !== null) return;
  void syncManagedNotifications();
  managedNotificationSyncTimer = window.setInterval(() => void syncManagedNotifications(), 15000);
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
      realtimeClient.onSupporterRegistrationChanged(() => document.dispatchEvent(new Event("sos:supporter-registration-changed")));
      realtimeClient.onReportChanged(() => {
        document.dispatchEvent(new Event("sos:report-changed"));
      });
      realtimeClient.onNotificationReceived(publishReceivedNotification);
      realtimeClient.onSosUpdated((change) => {
        document.dispatchEvent(new CustomEvent("sos:sos-updated", { detail: change }));
      });
      realtimeClient.onRescueStatusChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:rescue-status-changed", { detail: change }));
      });
      realtimeClient.onAccountChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:account-changed", { detail: change }));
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
      realtimeClient.onCredibilityChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:credibility-changed", { detail: change }));
      });
      realtimeClient.onSupportPointsChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:support-points-changed", { detail: change }));
      });
      realtimeClient.onSupporterLifecycleChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:supporter-lifecycle-changed", { detail: change }));
      });
      realtimeClient.onSupporterPerformanceChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:supporter-performance-changed", { detail: change }));
      });
      realtimeClient.onRestoreRequestChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:restore-request-changed", { detail: change }));
      });
      realtimeClient.onViolationCatalogChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:violation-catalog-changed", { detail: change }));
      });
      realtimeClient.onPenaltyCatalogChanged((change) => {
        document.dispatchEvent(new CustomEvent("sos:penalty-catalog-changed", { detail: change }));
      });
      realtimeClient.onReconnected(() => {
        publishRealtimeState(true);
        startSupporterPresenceHeartbeat();
        document.dispatchEvent(new Event("sos:account-sync"));
    document.dispatchEvent(new Event("sos:report-sync"));
    document.dispatchEvent(new Event("sos:supporter-registration-sync"));
        document.dispatchEvent(new Event("sos:notification-sync"));
        document.dispatchEvent(new Event("sos:location-sync"));
        document.dispatchEvent(new Event("sos:checkpoint-sync"));
        document.dispatchEvent(new Event("sos:dangerous-route-sync"));
        document.dispatchEvent(new Event("sos:comment-reconnected"));
        document.dispatchEvent(new Event("sos:credibility-support-sync"));
        document.dispatchEvent(new Event("sos:credibility-catalog-sync"));
      });
      realtimeClient.onReconnecting(() => {
        stopSupporterPresenceHeartbeat();
        publishRealtimeState(false);
      });
      realtimeClient.onClosed(() => {
        stopSupporterPresenceHeartbeat();
        realtimeStarted = false;
        publishRealtimeState(false);
        retryNotificationRealtime();
      });
    }
    await realtimeClient.start();
    realtimeStarted = true;
    startSupporterPresenceHeartbeat();
    document.dispatchEvent(new Event("sos:account-sync"));
    document.dispatchEvent(new Event("sos:report-sync"));
    document.dispatchEvent(new Event("sos:supporter-registration-sync"));
    publishRealtimeState(true);
    if (restartingExistingClient) {
      document.dispatchEvent(new Event("sos:comment-reconnected"));
    }
    document.dispatchEvent(new Event("sos:notification-sync"));
    document.dispatchEvent(new Event("sos:location-sync"));
    document.dispatchEvent(new Event("sos:checkpoint-sync"));
    document.dispatchEvent(new Event("sos:dangerous-route-sync"));
    document.dispatchEvent(new Event("sos:credibility-support-sync"));
    document.dispatchEvent(new Event("sos:credibility-catalog-sync"));
  })().catch(() => {
    stopSupporterPresenceHeartbeat();
    publishRealtimeState(false);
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
  const homePage = document.body.classList.contains("home-page");
  const shell = document.querySelector(".app-shell");
  const accountPage = /\/pages\/user\/user-(management|detail|create)(?:\.html)?$/.test(window.location.pathname);
  const supporterCoordinationPage = window.location.pathname.includes('/pages/supporters/');
  const supporterRegistrationPage = window.location.pathname.includes('/pages/supporter-registration/');
  const additionalRescueRequestsPage = document.querySelector('[data-feature="additional-rescue-requests"]');
  const reportPage = window.location.pathname.includes("/pages/report/");
  const systemLogPage = window.location.pathname.includes('/pages/system-log/');
  const dashboardPage = document.querySelector("[data-role-dashboard]");
  const statisticsPage = window.location.pathname.includes('/pages/statistics/');
  const evidenceAccessPage = document.querySelector('[data-feature="evidence-access"]');
  const mapPage = document.querySelector('[data-feature="map"]');
  const reportMapPage = Boolean(mapPage) && /(?:[?#&])reportId=/.test(window.location.href);
  const publicMapPage = Boolean(mapPage) && !reportMapPage
    && /\/pages\/map\/map(?:\.html)?$/.test(window.location.pathname);
  if (shell) {
    const staffPage = Boolean(dashboardPage) || evidenceAccessPage || systemLogPage || supporterCoordinationPage ||
      supporterRegistrationPage || additionalRescueRequestsPage || accountPage || reportPage || statisticsPage || reportMapPage || [
      routes.dashboard,
      routes.sos,
      routes.additionalRescueRequests,
      routes.mapModeration,
      routes.dangerousRouteModeration,
      routes.violationBehaviors,
      routes.penalties,
      routes.reports,
    ].includes(window.location.href);
    activeLoginType = staffPage ? "STAFF" : "USER";
    shell.hidden = true;
    try {
      session = await recoverSessionVerification(() => authService.getSession(), loginPage(activeLoginType));
      if (!session && !publicMapPage) {
        window.location.replace(loginPage(activeLoginType));
        return;
      }
      if (dashboardPage && (session?.loginType !== 'STAFF' || !['Administrator', 'MapModerator', 'Dispatcher'].includes(session.role))) {
        window.location.replace(roleDestination(session) ?? loginPage('STAFF')); return;
      }
      if (supporterCoordinationPage && (session.loginType !== 'STAFF' || session.role !== 'Dispatcher')) {
        window.location.replace(roleDestination(session) ?? loginPage('STAFF')); return;
      }
      if (supporterRegistrationPage && (session.loginType !== 'STAFF' || session.role !== 'Dispatcher')) {
        window.location.replace(roleDestination(session) ?? loginPage('STAFF')); return;
      }
      if (accountPage && (session.loginType !== "STAFF" || session.role !== "Administrator"
          || (/\/user-create(?:\.html)?$/.test(window.location.pathname) && session.role !== "Administrator"))) {
        window.location.replace(roleDestination(session) ?? loginPage("STAFF"));
        return;
      }
      if (reportPage && (session.loginType !== 'STAFF' || !['Administrator', 'Dispatcher', 'MapModerator'].includes(session.role))) {
        window.location.replace(roleDestination(session) ?? loginPage('STAFF')); return;
      }
      if (((evidenceAccessPage || systemLogPage || statisticsPage) && session.loginType !== 'STAFF') ||
          (evidenceAccessPage && session.role !== 'Administrator') ||
          (systemLogPage && session.role !== 'Administrator') ||
          (statisticsPage && !['Administrator', 'MapModerator'].includes(session.role))) {
        window.location.replace(roleDestination(session) ?? loginPage('STAFF')); return;
      }
      if (session) {
        activeLoginType = session.loginType;
        activeSession = session;
        initializedIdentity = sessionIdentity();
        initializedRole = session.role;
        initializedLoginType = session.loginType;
      }
    } catch (error) {
      throw error;
    }
    if (dashboardPage) {
      const { mountRoleDashboard } = await import('./pages/dashboard/dashboardPage.js');
      mountRoleDashboard(dashboardPage, session);
    }
  } else if (homePage) {
    try {
      session = await authService.getSession();
      if (session) {
        activeLoginType = session.loginType;
        activeSession = session;
      }
    } catch (error) {
      if (![401, 403].includes(error?.status)) {
        console.warn("Could not initialize home-page notifications.", error);
      }
    }
  }

  if (session && ["Customer", "Supporter"].includes(session.role)) {
    void liveLocationSharingService.initialize(session.userId).catch((error) => {
      document.dispatchEvent(new CustomEvent("sos:my-location-error", { detail: error }));
    });
  }

  if (session?.role === "Supporter" && session?.loginType === "USER") {
    void import("./services/supportAvailabilityService.js")
      .then(async ({ supportAvailabilityService }) => {
        supportAvailabilityController = supportAvailabilityService;
        if (document.querySelector('[data-feature="rescue-management"]')) return;
        const profile = await supportAvailabilityService.getProfile();
        supportAvailabilityService.initialize(profile, (error) => {
          document.dispatchEvent(new CustomEvent("sos:support-location-error", {
            detail: error,
          }));
        });
      })
      .catch((error) => {
        console.warn("Could not restore Supporter availability location updates.", error);
      });
  }

  if (!homePage) {
    await mountLayout(shell ?? document, session);
    if (shell) shell.hidden = false;
  }
  document.querySelectorAll('[data-ekyc-user-entry]').forEach(link => { link.hidden = session?.loginType !== 'USER'; });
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
        hideProtectedContent();
        // The logout handler owns navigation after the server revoke attempt.
        initializedIdentity = null;
        activeSession = null;
        shownManagedNotificationIds.clear();
        playedNotificationSoundIds.clear();
        await authService.logout();
      } catch (error) {
        console.warn("Server logout failed; local session was cleared.", error.status);
      } finally {
        window.location.assign(loginPage(activeLoginType));
      }
    });
  });
  if (session) {
    document.addEventListener("sos:notification-sync", () => void syncManagedNotifications());
    document.addEventListener("sos:logout", () => {
      realtimeStopped = true;
      stopSupporterPresenceHeartbeat();
      if (realtimeRetryTimer !== null) window.clearTimeout(realtimeRetryTimer);
      if (managedNotificationSyncTimer !== null) window.clearInterval(managedNotificationSyncTimer);
      realtimeRetryTimer = null;
      managedNotificationSyncTimer = null;
      realtimeStarted = false;
      publishRealtimeState(false);
      supportAvailabilityController?.dispose();
      supportAvailabilityController = null;
      void realtimeClient?.stop();
    }, { once: true });
    if (!homePage) mountUnreadNotificationBadge();
    startManagedNotificationSync();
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
  if (mapPage) {
<<<<<<< HEAD
    const { mountMap } = await import("./pages/mapPage.js?v=20261209.1");
=======
    const { mountMap } = await import("./pages/mapPage.js?v=20261208.1");
>>>>>>> 49c5b0bad344ac59db34eb3f74fb3c53c1a92ef6
    await mountMap(mapPage, session);
  }
  const checkpointModerationPage = document.querySelector('[data-feature="checkpoint-moderation"]');
  if (checkpointModerationPage) {
    if (session?.role !== "MapModerator") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountCheckpointModeration } = await import("./pages/checkpointModerationPage.js?v=20261113.2");
    await mountCheckpointModeration(checkpointModerationPage);
  }
  const dangerousRouteModerationPage = document.querySelector('[data-feature="dangerous-route-moderation"]');
  if (dangerousRouteModerationPage) {
    if (session?.role !== "MapModerator") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountDangerousRouteModeration } = await import("./pages/dangerousRouteModerationPage.js?v=20261126.1");
    await mountDangerousRouteModeration(dangerousRouteModerationPage);
  }
  const evidencePage = document.querySelector('[data-feature="evidence"]');
  const rescuePage = document.querySelector('[data-feature="rescue-management"]');
  const rescueDetailPage = document.querySelector('[data-feature="rescue-detail"]');
  const sosMonitoringPage = document.querySelector('[data-feature="sos-monitoring"]');
  if (additionalRescueRequestsPage) {
    if (session?.role !== "Dispatcher" || session?.loginType !== "STAFF") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountAdditionalRescueRequestsPage } = await import("./pages/additionalRescueRequestsPage.js");
    mountAdditionalRescueRequestsPage(additionalRescueRequestsPage);
  }
  if (evidencePage) {
    if (!["Customer", "Supporter"].includes(session?.role)) {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountEvidencePage } = await import("./pages/evidencePage.js");
    mountEvidencePage(evidencePage, session);
  }
  if (evidenceAccessPage) {
    const { mountEvidenceAccessPage } = await import("./pages/evidenceAccessPage.js");
    mountEvidenceAccessPage(evidenceAccessPage);
  }
  if (rescuePage) {
    const isSupporter = session?.role === "Supporter" && session?.loginType === "USER";
    const isDispatcher = session?.role === "Dispatcher" && session?.loginType === "STAFF";
    if (!isSupporter && !isDispatcher) {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    if (isDispatcher) {
      const { mountRescueReviewPage } = await import("./pages/rescueReviewPage.js");
      await mountRescueReviewPage(rescuePage);
    } else {
      const { mountRescueManagementPage } = await import("./pages/rescueManagementPage.js");
      await mountRescueManagementPage(rescuePage);
    }
  }
  if (rescueDetailPage) {
    if (session?.role !== "Supporter" || session?.loginType !== "USER") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountRescueDetailPage } = await import("./pages/rescueDetailPage.js");
    await mountRescueDetailPage(rescueDetailPage);
  }
  if (sosMonitoringPage) {
    if (session?.role !== "Dispatcher" || session?.loginType !== "STAFF") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountSosMonitoringPage } = await import("./pages/sosMonitoringPage.js");
    mountSosMonitoringPage(sosMonitoringPage);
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
  const credibilityAccessRulesPage = document.querySelector('[data-feature="credibility-access-rules"]');
  if (credibilityAccessRulesPage) {
    if (session?.role !== "Administrator" || session?.loginType !== "STAFF") {
      window.location.replace(roleDestination(session) ?? loginPage(activeLoginType));
      return;
    }
    const { mountCredibilityAccessRulesPage } = await import("./pages/credibilityAccessRulesPage.js");
    await mountCredibilityAccessRulesPage(credibilityAccessRulesPage);
  }
  document.dispatchEvent(new CustomEvent("sos:app-ready", { detail: { routes } }));
}

// Feature controllers dispose on pagehide. Recreate them through normal document
// initialization after verifying a bfcache return, without duplicate mounts.
let bootstrapPromise = null;
let initializedIdentity = null;
let initializedRole = null;
let initializedLoginType = null;
let restored = false;
function startBootstrap() {
  if (bootstrapPromise) return bootstrapPromise;
  bootstrapPromise = bootstrap().then(() => {
    initializedIdentity = sessionIdentity();
    initializedRole = activeSession?.role;
  }).catch((error) => console.error("Application bootstrap failed.", error));
  return bootstrapPromise;
}
function hideProtectedContent() {
  const shell = document.querySelector(".app-shell");
  if (shell) shell.hidden = true;
  else if (document.body.classList.contains("home-page")) {
    document.querySelectorAll('[data-component="navbar"], [data-account-link]').forEach((node) => { node.hidden = true; });
  }
}
function handleIdentityChange() {
  if (!initializedIdentity || initializedIdentity === sessionIdentity()) return;
  hideProtectedContent();
  document.dispatchEvent(new Event("sos:logout"));
  const target = storage.get("accessToken") ? window.location.href : loginPage(initializedLoginType);
  window.location.replace(target);
}
window.addEventListener("storage", handleIdentityChange);
window.addEventListener("sos:auth-cleared", handleIdentityChange);
window.addEventListener("pagehide", (event) => {
  if (event.persisted) {
    hideProtectedContent();
    document.documentElement.style.visibility = "hidden";
  }
});
window.addEventListener("pageshow", (event) => {
  if (!event.persisted || restored) return;
  restored = true;
  hideProtectedContent();
  document.documentElement.style.visibility = "";
  void recoverSessionVerification(() => authService.getSession(), loginPage(activeSession?.loginType))
    .then((session) => {
      if (!session && document.querySelector(".app-shell")) {
        window.location.replace(loginPage(activeSession?.loginType)); return;
      }
      if (session && (initializedIdentity !== sessionIdentity() || initializedRole !== session.role)) {
        window.location.replace(roleDestination(session)); return;
      }
      window.location.reload();
    }).catch((error) => console.error("Session restoration failed.", error));
});
void startBootstrap();

export { routes };
