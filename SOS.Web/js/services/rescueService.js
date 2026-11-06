import { rescueApi } from "../api/rescueApi.js";

export const rescueService = {
  async listRescues() {
    const result = await rescueApi.getAll();
    if (!Array.isArray(result)) throw new Error("Rescue requests are unavailable.");
    return result.filter((item) => ["pending", "active"].includes(
      String(item?.sosStatus || "").toLowerCase(),
    ));
  },
  async acceptRescue(sosRequestId) {
    if (!sosRequestId) throw new Error("An SOS request is required.");
    const result = await rescueApi.accept(sosRequestId);
    if (!result?.rescueRequestId || !result?.sosRequestId || !result?.status) {
      throw new Error("The rescue acceptance response is unavailable.");
    }
    return result;
  },
  async getDetail(rescueRequestId) {
    if (!rescueRequestId) throw new Error("A rescue request is required.");
    const result = await rescueApi.getDetail(rescueRequestId);
    if (!result?.rescueRequestId || !result?.sosRequestId || !result?.requesterName) {
      throw new Error("The protected rescue details are unavailable.");
    }
    return result;
  },
  async getHistory(page = 1, pageSize = 20) {
    const result = await rescueApi.getHistory(page, pageSize);
    if (!result || !Array.isArray(result.items)) {
      throw new Error("Rescue history is unavailable.");
    }
    return {
      items: result.items,
      totalCount: Number(result.totalCount) || 0,
      page: Number(result.page) || page,
      pageSize: Number(result.pageSize) || pageSize,
      totalPages: Number(result.totalPages) || 0,
    };
  },
};
