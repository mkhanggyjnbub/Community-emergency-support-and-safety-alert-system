import { API_CONFIG } from "../../config/apiConfig.js";
import { storage } from "../utils/storage.js";

const eventNames = Object.freeze({
  reportChanged: "ReportChanged",
  accountChanged: "AccountChanged",
  sosUpdated: "SosUpdated",
  notificationReceived: "NotificationReceived",
  rescueStatusChanged: "RescueStatusChanged",
  locationSharingStarted: "LocationSharingStarted",
  locationUpdated: "LocationUpdated",
  locationSharingStopped: "LocationSharingStopped",
  locationAccessRevoked: "LocationAccessRevoked",
  checkpointChanged: "CheckpointChanged",
  dangerousRouteChanged: "DangerousRouteChanged",
  commentCreated: "CommentCreated",
  commentDeleted: "CommentDeleted",
  credibilityChanged: "CredibilityChanged",
  supportPointsChanged: "SupportPointsChanged",
  supporterLifecycleChanged: "SupporterLifecycleChanged",
  supporterPerformanceChanged: "SupporterPerformanceChanged",
  restoreRequestChanged: "RestoreRequestChanged",
  violationCatalogChanged: "ViolationCatalogChanged",
  penaltyCatalogChanged: "PenaltyCatalogChanged",
});

export function createSignalRClient(signalR = globalThis.signalR) {
  if (!signalR) {
    throw new Error("Load the official SignalR browser client before starting realtime communication.");
  }

  const connection = new signalR.HubConnectionBuilder()
    .withUrl(API_CONFIG.signalRHubUrl, {
      accessTokenFactory: () => storage.get("accessToken") || "",
    })
    .withAutomaticReconnect()
    .build();

  return {
    onSupporterRegistrationChanged: (handler) => connection.on("SupporterRegistrationChanged", handler),
    onReportChanged: (handler) => connection.on(eventNames.reportChanged, handler),
    onAccountChanged: (handler) => connection.on(eventNames.accountChanged, handler),
    onSosUpdated: (handler) => connection.on(eventNames.sosUpdated, handler),
    onNotificationReceived(handler) {
      connection.on(eventNames.notificationReceived, handler);
      return () => connection.off(eventNames.notificationReceived, handler);
    },
    onRescueStatusChanged: (handler) => connection.on(eventNames.rescueStatusChanged, handler),
    onLocationSharingStarted: (handler) => connection.on(eventNames.locationSharingStarted, handler),
    onLocationUpdated: (handler) => connection.on(eventNames.locationUpdated, handler),
    onLocationSharingStopped: (handler) => connection.on(eventNames.locationSharingStopped, handler),
    onLocationAccessRevoked: (handler) => connection.on(eventNames.locationAccessRevoked, handler),
    onCheckpointChanged: (handler) => connection.on(eventNames.checkpointChanged, handler),
    onDangerousRouteChanged: (handler) => connection.on(eventNames.dangerousRouteChanged, handler),
    onCommentCreated: (handler) => connection.on(eventNames.commentCreated, handler),
    onCommentDeleted: (handler) => connection.on(eventNames.commentDeleted, handler),
    onCredibilityChanged: (handler) => connection.on(eventNames.credibilityChanged, handler),
    onSupportPointsChanged: (handler) => connection.on(eventNames.supportPointsChanged, handler),
    onSupporterLifecycleChanged: (handler) => connection.on(eventNames.supporterLifecycleChanged, handler),
    onSupporterPerformanceChanged: (handler) => connection.on(eventNames.supporterPerformanceChanged, handler),
    onRestoreRequestChanged: (handler) => connection.on(eventNames.restoreRequestChanged, handler),
    onViolationCatalogChanged: (handler) => connection.on(eventNames.violationCatalogChanged, handler),
    onPenaltyCatalogChanged: (handler) => connection.on(eventNames.penaltyCatalogChanged, handler),
    onReconnected: (handler) => connection.onreconnected(handler),
    onReconnecting: (handler) => connection.onreconnecting(handler),
    onClosed: (handler) => connection.onclose(handler),
    joinCommentGroup: (targetType, targetId) =>
      connection.invoke("JoinCommentGroup", targetType, targetId),
    leaveCommentGroup: (targetType, targetId) =>
      connection.invoke("LeaveCommentGroup", targetType, targetId),
    supporterHeartbeat: () => connection.invoke("SupporterHeartbeat"),
    start: () => connection.start(),
    stop: () => connection.stop(),
  };
}
