import { apiClient } from "./apiClient.js";

const memberPath = (circleMemberId) => `/SafetyCircle/${encodeURIComponent(circleMemberId)}`;

export const safetyCircleApi = {
  getMembers: () => apiClient.get("/SafetyCircle/members"),
  updateEvocativeName: (circleMemberId, newName) =>
    apiClient.patch(`${memberPath(circleMemberId)}/name`, { newName }),
  deleteMember: (circleMemberId) => apiClient.delete(memberPath(circleMemberId)),
};
