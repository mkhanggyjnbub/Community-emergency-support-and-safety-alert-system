import { safetyCircleApi } from "../api/safetyCircleApi.js";

export const safetyCircleService = {
  getMembers: () => safetyCircleApi.getMembers(),
  updateEvocativeName: (circleMemberId, newName) =>
    safetyCircleApi.updateEvocativeName(circleMemberId, newName),
  deleteMember: (circleMemberId) => safetyCircleApi.deleteMember(circleMemberId),
};
