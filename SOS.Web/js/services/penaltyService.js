import { penaltyApi } from "../api/penaltyApi.js";

function requireData(response, operation) {
  if (response?.success !== true || !response.data) {
    throw new Error(`Unexpected response while ${operation}.`);
  }
  return response.data;
}

function normalizePayload(input) {
  return {
    behaviorId: input.behaviorId,
    penaltyName: input.penaltyName.trim(),
    credibilityDeduction: Number(input.credibilityDeduction),
    supportPointDeduction: Number(input.supportPointDeduction ?? 0),
    suspensionMinutes: Number(input.suspensionMinutes),
    isPermanentSuspension: Boolean(input.isPermanentSuspension),
    isActive: Boolean(input.isActive),
  };
}

export const penaltyService = {
  async listActive(params = {}) {
    const data = requireData(
      await penaltyApi.list({ ...params, isActive: true }),
      "loading active penalties",
    );
    if (!Array.isArray(data.items)) throw new Error("The penalty response is invalid.");
    return data.items;
  },

  async list(params = {}) {
    const data = requireData(await penaltyApi.list(params), "loading penalties");
    if (!Array.isArray(data.items)) throw new Error("Unexpected penalty list response.");
    return data;
  },

  async getById(penaltyId) {
    return requireData(await penaltyApi.getById(penaltyId), "loading the penalty");
  },

  async create(input) {
    return requireData(await penaltyApi.create(normalizePayload(input)), "creating the penalty");
  },

  async update(penaltyId, input) {
    return requireData(
      await penaltyApi.update(penaltyId, normalizePayload(input)),
      "updating the penalty",
    );
  },

  async delete(penaltyId) {
    return requireData(await penaltyApi.delete(penaltyId), "deleting the penalty");
  },
};
