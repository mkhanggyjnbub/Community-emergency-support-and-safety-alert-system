import { sosApi } from "../api/sosApi.js";

export const sosService = {
  async listActiveRequests(options) {
    const result = await sosApi.getActive(options);
    if (!Array.isArray(result)) throw new Error("The SOS request list is unavailable.");
    return result;
  },
  async getMapDetails(id, options) {
    if (!id) throw new Error("An SOS request is required.");
    const result = await sosApi.getMapDetails(id, options);
    if (!result?.sosRequestId || !result?.requesterName) {
      throw new Error("The SOS map detail response is invalid.");
    }
    return result;
  },
  async listMonitoringRequests(options) {
    const result = await sosApi.getMonitoring(options);
    if (!Array.isArray(result)) throw new Error("The SOS request list is unavailable.");
    return result;
  },
  async listAdditionalRescueRequests(options) {
    const result = await sosApi.getAdditionalRescueRequests(options);
    if (!Array.isArray(result) || result.some((item) =>
      !item?.additionalRescueRequestId || !item?.sosRequestId ||
      !item?.requestingSupporterName || typeof item.requestedSupporterCount !== "number" ||
      typeof item.acceptedSupporterCount !== "number")) {
      throw new Error("The additional rescue request list is unavailable.");
    }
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
  async listSupporterCandidates(id, options) {
    if (!id) throw new Error("An SOS request is required.");
    const result = await sosApi.getSupporterCandidates(id, options);
    if (!Array.isArray(result) || result.some((item) =>
      !item?.supporterUserId || !item?.fullName || typeof item.isReadyToHelp !== "boolean" ||
      typeof item.isOnline !== "boolean" || typeof item.canInvite !== "boolean")) {
      throw new Error("The Supporter list response is invalid.");
    }
    return result;
  },
  async inviteSupporter(id, supporterUserId, options) {
    if (!id || !supporterUserId) throw new Error("Select a Supporter to invite.");
    const result = await sosApi.inviteSupporter(id, supporterUserId, options);
    if (!result?.sosRequestId || !result?.supporterUserId) {
      throw new Error("The Supporter invitation response is invalid.");
    }
    return result;
  },
};
