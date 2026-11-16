import { supportAssignmentApi } from "../api/supportAssignmentApi.js";

function unwrap(response) {
  if (response?.success !== true) {
    throw new Error(response?.message || "Dispatcher requests are unavailable.");
  }
  return response.data;
}

export const supportAssignmentService = {
  async listPending() {
    const result = unwrap(await supportAssignmentApi.getMine());
    if (!Array.isArray(result)) throw new Error("Dispatcher requests are unavailable.");
    return result;
  },

  async respond(assignmentId, accept) {
    if (!assignmentId) throw new Error("A support assignment is required.");
    const result = unwrap(await supportAssignmentApi.respond(assignmentId, Boolean(accept)));
    if (!result?.assignmentId || !result?.status) {
      throw new Error("The support assignment response is unavailable.");
    }
    return result;
  },
};
