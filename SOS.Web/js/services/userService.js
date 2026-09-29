import { userApi } from "../api/userApi.js";

export const userService = {
  async listUsers() {
    const response = await userApi.getAll();
    return response?.data ?? [];
  },
  async getUser(id) {
    const response = await userApi.getById(id);
    return response?.data ?? null;
  },
  async updateStatus(id, status) {
    const response = await userApi.updateStatus(id, status);
    return response?.data ?? null;
  },
};
