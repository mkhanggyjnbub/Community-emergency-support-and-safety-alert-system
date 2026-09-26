import { rescueApi } from "../api/rescueApi.js";

export const rescueService = {
  listRescues: () => rescueApi.getAll(),
  getRescue: (id) => rescueApi.getById(id),
};
