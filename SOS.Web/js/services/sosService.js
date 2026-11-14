import { sosApi } from "../api/sosApi.js";

export const sosService = {
  async listActiveRequests(options) {
    const result = await sosApi.getActive(options);
    if (!Array.isArray(result)) throw new Error("The SOS request list is unavailable.");
    return result;
  },
  async getTracking(id, options) {
    if (!id) throw new Error("An SOS request is required.");
    const result = await sosApi.getTracking(id, options);
    if (!result?.sosRequestId || !result?.requesterName || !Array.isArray(result.supporters) ||
        (result.additionalRescueRequests != null && !Array.isArray(result.additionalRescueRequests))) {
      throw new Error("The SOS tracking response is invalid.");
    }
    return result;
  },
};
