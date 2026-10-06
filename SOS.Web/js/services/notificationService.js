import { notificationApi } from "../api/notificationApi.js";

export const notificationService = {
  listNotifications: () => notificationApi.getAll(),
  getNotificationDetail: (notificationId) => notificationApi.getDetail(notificationId),
};
