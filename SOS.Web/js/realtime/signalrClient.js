import { API_CONFIG } from "../../config/apiConfig.js";

const eventNames = Object.freeze({
  sosUpdated: "SosUpdated",
  notificationReceived: "NotificationReceived",
  rescueStatusChanged: "RescueStatusChanged",
});

let connection;

export function createSignalRClient(signalR = globalThis.signalR) {
  if (!signalR) {
    throw new Error("Load the official SignalR browser client before starting realtime communication.");
  }

  connection = new signalR.HubConnectionBuilder()
    .withUrl(API_CONFIG.signalRHubUrl)
    .withAutomaticReconnect()
    .build();

  return {
    onSosUpdated: (handler) => connection.on(eventNames.sosUpdated, handler),
    onNotificationReceived: (handler) => connection.on(eventNames.notificationReceived, handler),
    onRescueStatusChanged: (handler) => connection.on(eventNames.rescueStatusChanged, handler),
    start: () => connection.start(),
    stop: () => connection.stop(),
  };
}
