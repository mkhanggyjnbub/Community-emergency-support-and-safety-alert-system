import { profileApi } from "../api/profileApi.js";

function requireProfile(response) {
  if (response?.success !== true || !response.data?.id) {
    throw new Error("The profile response is invalid.");
  }
  return response.data;
}

export const profileService = {
  async getProfile() {
    return requireProfile(await profileApi.get());
  },
  async updateProfile(formData) {
    return requireProfile(await profileApi.update(formData));
  },
};
