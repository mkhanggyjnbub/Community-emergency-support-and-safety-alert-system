import { userApi } from "../api/userApi.js";

export const userService = {
  listUsers: () => userApi.getAll(),
  getUser: (id) => userApi.getById(id),
};
