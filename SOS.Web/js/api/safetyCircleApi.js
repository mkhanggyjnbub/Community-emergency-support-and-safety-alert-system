import { apiClient } from "./apiClient.js";

const memberPath = (circleMemberId) => `/SafetyCircle/${encodeURIComponent(circleMemberId)}`;

export const safetyCircleApi = {
  getOverview: () => apiClient.get("/SafetyCircle/overview"),
  getMemberships: () => apiClient.get("/SafetyCircle/memberships"),
  getMembers: () => apiClient.get("/SafetyCircle/members"),
  updateEvocativeName: (circleMemberId, newName) =>
    apiClient.patch(`${memberPath(circleMemberId)}/name`, { newName }),
  deleteMember: (circleMemberId) => apiClient.delete(memberPath(circleMemberId)),
  requestToJoin: (code) => apiClient.post("/SafetyCircle/join-requests", { code }),
  getJoinPreview: (code) => apiClient.get(`/SafetyCircle/join-preview?code=${encodeURIComponent(code)}`),
  approveJoinRequest: (circleMemberId) =>
    apiClient.post(`/SafetyCircle/join-requests/${encodeURIComponent(circleMemberId)}/approve`, {}),
  declineJoinRequest: (circleMemberId) =>
    apiClient.post(`/SafetyCircle/join-requests/${encodeURIComponent(circleMemberId)}/decline`, {}),
};
