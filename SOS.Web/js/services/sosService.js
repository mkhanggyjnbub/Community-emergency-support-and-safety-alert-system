import { sosApi } from "../api/sosApi.js";

export const sosService = {
  listActiveRequests: () => sosApi.getActive(),
  getRequest: (id) => sosApi.getById(id),
};
