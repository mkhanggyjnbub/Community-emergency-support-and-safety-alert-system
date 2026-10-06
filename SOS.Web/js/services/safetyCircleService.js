import { safetyCircleApi } from "../api/safetyCircleApi.js";

function circleStats(members) {
  const accepted = members.filter((member) => member.status === "accepted");
  return {
    totalPeople: 1 + accepted.length,
    memberCount: accepted.length,
    sharingConsentCount: accepted.filter((member) => member.locationSharingConsent === true).length,
  };
}

function memberDisplayName(member) {
  return member.evocativeName?.trim() || member.fullName;
}

export const safetyCircleService = {
  async getOverview() {
    const overview = await safetyCircleApi.getOverview();
    if (!overview?.owner || !Array.isArray(overview.members)) {
      throw new Error("Unexpected Safety Circle response.");
    }

    return { ...overview, ...circleStats(overview.members) };
  },
  getCircleStats: circleStats,
  getMemberDisplayName: memberDisplayName,
  async getMemberships() {
    const memberships = await safetyCircleApi.getMemberships();
    if (!Array.isArray(memberships) || memberships.some((membership) =>
      !membership?.circleId || !membership?.circleName ||
      !["accepted", "invited"].includes(membership.status) ||
      !Array.isArray(membership.members))) {
      throw new Error("Unexpected Safety Circle membership response.");
    }
    return memberships;
  },
  getMembers: () => safetyCircleApi.getMembers(),
  updateEvocativeName: (circleMemberId, newName) =>
    safetyCircleApi.updateEvocativeName(circleMemberId, newName),
  deleteMember: (circleMemberId) => safetyCircleApi.deleteMember(circleMemberId),
  requestToJoin: (code) => safetyCircleApi.requestToJoin(code),
  getJoinPreview: (code) => safetyCircleApi.getJoinPreview(code),
  previewMemberByCode: (code) => safetyCircleApi.previewMemberByCode(code),
  addMemberByCode: (code) => safetyCircleApi.addMemberByCode(code),
  approveJoinRequest: (circleMemberId) => safetyCircleApi.approveJoinRequest(circleMemberId),
  declineJoinRequest: (circleMemberId) => safetyCircleApi.declineJoinRequest(circleMemberId),
  getLiveLocations: (circleId) => safetyCircleApi.getLiveLocations(circleId),
  getMyLiveLocationStatus: () => safetyCircleApi.getMyLiveLocationStatus(),
  startLiveLocation: (request) => safetyCircleApi.startLiveLocation(request),
  updateLiveLocation: (request) => safetyCircleApi.updateLiveLocation(request),
  stopLiveLocation: () => safetyCircleApi.stopLiveLocation(),
  updateLocationConsent: (circleId, consent) => safetyCircleApi.updateLocationConsent(circleId, consent),
};
