import { notificationApi } from "../api/notificationApi.js";
import { profileApi } from "../api/profileApi.js";

export const notificationService = {
  listNotifications: () => notificationApi.getAll(),
  getNotificationDetail: (notificationId) => notificationApi.getDetail(notificationId),
  listCreatedNotifications: () => notificationApi.getCreated(),
  getCreatedNotification: (notificationId) => notificationApi.getCreatedDetail(notificationId),
  createNotification: (request) => notificationApi.create(request),
  updateScheduledNotification: (notificationId, request) => notificationApi.updateScheduled(notificationId, request),
  async getAddressOptions() {
    const response = await profileApi.getAddressOptions();
    if (response?.success !== true || !Array.isArray(response.data)) throw new Error("Address options are unavailable.");
    return response.data;
  },
};
