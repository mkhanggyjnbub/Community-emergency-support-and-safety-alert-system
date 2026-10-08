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
  previewMemberByCode: (code) => apiClient.get(`/SafetyCircle/member-preview?code=${encodeURIComponent(code)}`),
  addMemberByCode: (code) => apiClient.post("/SafetyCircle/members/by-code", { code }),
  approveJoinRequest: (circleMemberId) =>
    apiClient.post(`/SafetyCircle/join-requests/${encodeURIComponent(circleMemberId)}/approve`, {}),
  declineJoinRequest: (circleMemberId) =>
    apiClient.post(`/SafetyCircle/join-requests/${encodeURIComponent(circleMemberId)}/decline`, {}),
  getLiveLocations: (circleId) => apiClient.get(`/SafetyCircle/live-locations${circleId ? `?circleId=${encodeURIComponent(circleId)}` : ""}`),
  getMyLiveLocationStatus: () => apiClient.get("/SafetyCircle/live-location/me"),
  startLiveLocation: (request) => apiClient.post("/SafetyCircle/live-location", request),
  updateLiveLocation: (request) => apiClient.put("/SafetyCircle/live-location", request),
  stopLiveLocation: () => apiClient.delete("/SafetyCircle/live-location"),
  updateLocationConsent: (circleId, consent) =>
    apiClient.patch(`/SafetyCircle/${encodeURIComponent(circleId)}/location-consent`, { consent }),
};
