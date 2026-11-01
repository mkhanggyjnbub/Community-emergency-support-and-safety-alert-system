import { contactSettingsApi } from "../api/contactSettingsApi.js";
export const contactSettingsService = {
  getSettings: () => contactSettingsApi.getSettings(),
};
