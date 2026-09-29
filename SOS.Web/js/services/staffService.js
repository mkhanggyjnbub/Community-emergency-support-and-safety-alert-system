import { staffApi } from "../api/staffApi.js";

export const staffService = {
  async listStaff() {
    const response = await staffApi.getAll();
    return response?.data ?? [];
  },
  async getStaff(id) {
    const response = await staffApi.getById(id);
    return response?.data ?? null;
  },
  async createStaff(request) {
    const response = await staffApi.create(request);
    return response?.data ?? null;
  },
  async updateStaff(id, request) {
    const response = await staffApi.update(id, request);
    return response?.data ?? null;
  },
  async updateStatus(id, status) {
    const response = await staffApi.updateStatus(id, status);
    return response?.data ?? null;
  },
};
