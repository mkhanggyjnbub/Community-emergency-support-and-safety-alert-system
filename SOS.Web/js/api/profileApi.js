import { apiClient } from "./apiClient.js";

export const profileApi = {
  getMapCreator: (type, id) => apiClient.get(`/profile/map-creator/${encodeURIComponent(type)}/${encodeURIComponent(id)}`),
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
