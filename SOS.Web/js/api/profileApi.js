import { apiClient } from "./apiClient.js";

export const profileApi = {
  getSosUser: (sosId, notificationId) => apiClient.get(`/profile/sos/${encodeURIComponent(sosId)}${notificationId ? `?notificationId=${encodeURIComponent(notificationId)}` : ''}`),
  get: () => apiClient.get("/profile"),
  getAddressOptions: () => apiClient.get("/profile/address-options"),
  update: (formData) => apiClient.put("/profile", formData),
  updateSupportAvailability: (isAvailableForSupport) => apiClient.put(
    "/profile/support-availability",
    { isAvailableForSupport },
  ),
  updateSupportLocation: (location) => apiClient.put(
    "/profile/support-location",
    location,
  ),
};
