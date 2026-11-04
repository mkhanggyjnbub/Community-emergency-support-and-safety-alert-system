import { notificationApi } from "../api/notificationApi.js";
import { profileApi } from "../api/profileApi.js";

export const notificationService = {
  listNotifications: () => notificationApi.getAll(),
  searchReceivedNotifications: (query) => notificationApi.searchReceived(query),
  getNotificationDetail: (notificationId) => notificationApi.getDetail(notificationId),
  deleteNotification: (notificationId) => notificationApi.delete(notificationId),
  listCreatedNotifications: () => notificationApi.getCreated(),
  searchCreatedNotifications: (query) => notificationApi.searchCreated(query),
  getCreatedNotification: (notificationId) => notificationApi.getCreatedDetail(notificationId),
  deleteCreatedNotification: (notificationId) => notificationApi.deleteCreated(notificationId),
  createNotification: (request) => notificationApi.create(request),
  updateScheduledNotification: (notificationId, request) => notificationApi.updateScheduled(notificationId, request),
  async getAddressOptions() {
    const response = await profileApi.getAddressOptions();
    if (response?.success !== true || !Array.isArray(response.data)) throw new Error("Address options are unavailable.");
    return response.data;
  },
};
