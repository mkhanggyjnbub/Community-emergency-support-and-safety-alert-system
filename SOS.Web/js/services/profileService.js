import { profileApi } from "../api/profileApi.js";

function unwrap(response) {
  if (!response?.success || !response.data) {
    throw new Error(response?.message || "Profile response is unavailable.");
  }
  return response.data;
}

export const profileService = {
  async getProfile() { return unwrap(await profileApi.get()); },
  async updateProfile(formData) { return unwrap(await profileApi.update(formData)); },
};
