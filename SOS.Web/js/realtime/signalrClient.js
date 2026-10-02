import { API_CONFIG } from "../../config/apiConfig.js";
import { storage } from "../utils/storage.js";

const eventNames = Object.freeze({
  sosUpdated: "SosUpdated",
  notificationReceived: "NotificationReceived",
  rescueStatusChanged: "RescueStatusChanged",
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
    onSosUpdated: (handler) => connection.on(eventNames.sosUpdated, handler),
    onNotificationReceived(handler) {
      connection.on(eventNames.notificationReceived, handler);
      return () => connection.off(eventNames.notificationReceived, handler);
    },
    onRescueStatusChanged: (handler) => connection.on(eventNames.rescueStatusChanged, handler),
    onReconnected: (handler) => connection.onreconnected(handler),
    onClosed: (handler) => connection.onclose(handler),
    start: () => connection.start(),
    stop: () => connection.stop(),
  };
}
