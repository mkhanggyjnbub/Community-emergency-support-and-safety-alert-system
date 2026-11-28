import { violationBehaviorApi } from "../api/violationBehaviorApi.js";

function requireData(response, operation) {
  if (response?.success !== true || !response.data) {
    throw new Error(`Unexpected response while ${operation}.`);
  }
  return response.data;
}

function normalizePayload(input) {
  return {
    behaviorCode: input.behaviorCode.trim().toUpperCase(),
    behaviorName: input.behaviorName.trim(),
    description: input.description.trim(),
    severity: input.severity.trim().toLowerCase(),
    targetActorType: input.targetActorType.trim().toUpperCase(),
    isActive: Boolean(input.isActive),
  };
}

export const violationBehaviorService = {
  async listActive(params = {}) {
    const data = requireData(
      await violationBehaviorApi.list({ ...params, pageNumber: 1, pageSize: 100, isActive: true }),
      "loading active violation behaviors",
    );
    if (!Array.isArray(data.items)) {
      throw new Error("The violation behavior response is invalid.");
    }
    return data.items;
  },

  async list(params = {}) {
    const data = requireData(
      await violationBehaviorApi.list(params),
      "loading violation behaviors",
    );
    if (!Array.isArray(data.items)) {
      throw new Error("Unexpected violation behavior list response.");
    }
    return data;
  },

  async getById(behaviorId) {
    return requireData(
      await violationBehaviorApi.getById(behaviorId),
      "loading the violation behavior",
    );
  },

  async create(input) {
    return requireData(
      await violationBehaviorApi.create(normalizePayload(input)),
      "creating the violation behavior",
    );
  },

  async update(behaviorId, input) {
    return requireData(
      await violationBehaviorApi.update(behaviorId, normalizePayload(input)),
      "updating the violation behavior",
    );
  },

  async delete(behaviorId) {
    return requireData(
      await violationBehaviorApi.delete(behaviorId),
      "deleting the violation behavior",
    );
  },
};
