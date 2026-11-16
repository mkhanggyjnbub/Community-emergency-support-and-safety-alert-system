import { rescueApi } from "../api/rescueApi.js";

export const rescueService = {
  async listRescues() {
    const result = await rescueApi.getAll();
    if (!Array.isArray(result)) throw new Error("Rescue requests are unavailable.");
    return result.filter((item) => {
      const sosStatus = String(item?.sosStatus || "").toLowerCase();
      const supportStatus = String(item?.supportStatus || "").toLowerCase();
      const isPendingDispatcherAssignment = Boolean(item?.rescueRequestId)
        && supportStatus === "pending";
      return ["pending", "active"].includes(sosStatus) && !isPendingDispatcherAssignment;
    });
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
  async cancelRescue(rescueRequestId, reason) {
    if (!rescueRequestId) throw new Error("A rescue request is required.");
    const normalizedReason = String(reason || "").trim();
    if (!normalizedReason) throw new Error("Enter a reason before cancelling.");
    if (normalizedReason.length > 500) {
      throw new Error("The cancellation reason cannot exceed 500 characters.");
    }
    const result = await rescueApi.cancel(rescueRequestId, normalizedReason);
    if (!result?.rescueRequestId || !result?.sosRequestId
      || result?.status !== "cancelled" || !result?.cancelledAt) {
      throw new Error("The rescue cancellation response is unavailable.");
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
  async createAdditionalRequest(rescueRequestId, reason, requestedSupporterCount) {
    if (!rescueRequestId) throw new Error("A rescue request is required.");
    const normalizedReason = String(reason || "").trim();
    const count = Number(requestedSupporterCount);
    if (!normalizedReason) throw new Error("Enter a reason for requesting reinforcement.");
    if (normalizedReason.length > 500) throw new Error("The reinforcement reason cannot exceed 500 characters.");
    if (![1, 2].includes(count)) throw new Error("Choose one or two additional Supporters.");
    const result = await rescueApi.createAdditionalRequest(
      rescueRequestId,
      normalizedReason,
      count,
    );
    if (!result?.additionalRescueRequestId || !result?.rescueRequestId || !result?.sosRequestId) {
      throw new Error("The additional rescue request response is unavailable.");
    }
    return result;
  },
  async submitCompletion(rescueRequestId, image) {
    if (!rescueRequestId) throw new Error("A rescue request is required.");
    if (!image || typeof image.size !== "number" || image.size <= 0) {
      throw new Error("Choose a JPG or PNG completion photo.");
    }
    if (image.size > 5 * 1024 * 1024) {
      throw new Error("The completion photo cannot exceed 5 MB.");
    }
    if (image.type && !["image/jpeg", "image/png"].includes(image.type)) {
      throw new Error("The completion photo must be a JPG or PNG file.");
    }
    const result = await rescueApi.submitCompletion(rescueRequestId, image);
    if (!result?.rescueRequestId || !result?.completionImageUrl || !result?.status) {
      throw new Error("The rescue completion response is unavailable.");
    }
    return result;
  },
  async getPendingReviews(page = 1, pageSize = 20) {
    const result = await rescueApi.getPendingReviews(page, pageSize);
    if (!result || !Array.isArray(result.items)) {
      throw new Error("Rescue completion reviews are unavailable.");
    }
    return {
      items: result.items,
      totalCount: Number(result.totalCount) || 0,
      page: Number(result.page) || page,
      pageSize: Number(result.pageSize) || pageSize,
      totalPages: Number(result.totalPages) || 0,
    };
  },
  async getReviewDetail(rescueRequestId) {
    if (!rescueRequestId) throw new Error("A rescue request is required.");
    const result = await rescueApi.getReviewDetail(rescueRequestId);
    if (!result?.rescueRequestId || !result?.completionImageUrl) {
      throw new Error("Rescue completion evidence is unavailable.");
    }
    return result;
  },
  async reviewCompletion(rescueRequestId, approved, note = "", options = {}) {
    if (!rescueRequestId) throw new Error("A rescue request is required.");
    const normalizedNote = String(note || "").trim();
    const overridePairLimit = Boolean(options.overridePairLimit);
    const overrideReason = String(options.overrideReason || "").trim();
    if (!approved && !normalizedNote) throw new Error("A rejection reason is required.");
    if (overridePairLimit && !approved) throw new Error("A pair-limit exception can only be approved.");
    if (overridePairLimit && !overrideReason) throw new Error("A pair-limit exception reason is required.");
    return rescueApi.reviewCompletion(
      rescueRequestId,
      approved,
      normalizedNote || null,
      overridePairLimit,
      overrideReason || null,
    );
  },
};
