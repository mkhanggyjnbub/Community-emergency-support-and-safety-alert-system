import { apiClient } from "./apiClient.js";

export const supportAssignmentApi = {
  getMine: () => apiClient.get("/support-assignments/me"),
  respond: (assignmentId, accept) => apiClient.post(
    `/support-assignments/${encodeURIComponent(assignmentId)}/respond`,
    { accept },
  ),
};
