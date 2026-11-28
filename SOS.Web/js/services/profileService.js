import { profileApi } from "../api/profileApi.js";

function requireProfile(response) {
  if (response?.success !== true || !response.data) {
    throw new Error(response?.message || "Profile response is unavailable.");
  }
  return response.data;
}

export const profileService = {
  async getAddressOptions() {
    const result = requireProfile(await profileApi.getAddressOptions());
    if (!Array.isArray(result) || !result.length) throw new Error("Address options are unavailable.");
    return result;
  },
  async getMapCreator(type, id) {
    return requireProfile(await profileApi.getMapCreator(type, id));
  },
  async getSosUser(sosId, notificationId) {
    return requireProfile(await profileApi.getSosUser(sosId, notificationId));
  },
  async getProfile() {
    return requireProfile(await profileApi.get());
  },
  async updateProfile(formData) {
    return requireProfile(await profileApi.update(formData));
  },
  async updateSupportAvailability(isAvailableForSupport) {
    return requireProfile(await profileApi.updateSupportAvailability(isAvailableForSupport));
  },
  async updateSupportLocation(location) {
    const response = await profileApi.updateSupportLocation(location);
    if (response?.success !== true) {
      throw new Error(response?.message || "Support location could not be updated.");
    }
  },
};
