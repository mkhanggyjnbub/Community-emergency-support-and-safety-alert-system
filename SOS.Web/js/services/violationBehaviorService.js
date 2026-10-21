import { violationBehaviorApi } from "../api/violationBehaviorApi.js";

export const violationBehaviorService = {
  async listActive() {
    const response = await violationBehaviorApi.list();
    const data = response?.data;
    if (response?.success !== true || !Array.isArray(data?.items)) {
      throw new Error("The violation behavior response is invalid.");
    }
    return data.items;
  },
};
