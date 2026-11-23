import { evidenceAccessApi } from "../api/evidenceAccessApi.js";

function dataOf(response, action) {
  if (response?.success !== true || response.data == null) throw new Error(`Unexpected response while ${action}.`);
  return response.data;
}

export const evidenceAccessService = {
  metadata: async (userId, sosId) => dataOf(await evidenceAccessApi.metadata(userId, sosId), "loading Evidence metadata"),
  requestAllActive: async (userId, reason) => {
    const metadata = dataOf(await evidenceAccessApi.metadata(userId), "loading Evidence metadata");
    const evidenceIds = Array.isArray(metadata.evidence)
      ? metadata.evidence.map((item) => item.evidenceId).filter(Boolean)
      : [];
    if (!evidenceIds.length) throw new Error("This user has no active Evidence to request.");
    return dataOf(await evidenceAccessApi.create({
      targetUserId: userId,
      targetSosRequestId: null,
      reason: reason.trim(),
      allEvidenceForSos: false,
      evidenceIds,
      permissions: ["view", "export"],
    }), "creating an access request");
  },
  viewAccesses: async () => {
    const rows = dataOf(await evidenceAccessApi.viewAccesses(), "viewing Evidence accesses");
    if (!Array.isArray(rows)) throw new Error("Unexpected access request list.");
    return rows;
  },
  create: async (input) => dataOf(await evidenceAccessApi.create(input), "creating an access request"),
  viewAccess: async (grantId, evidenceId) => dataOf(await evidenceAccessApi.viewAccess(grantId, evidenceId), "viewing granted Evidence"),
  exportManifest: async (grantId, evidenceId) => dataOf(await evidenceAccessApi.exportManifest(grantId, evidenceId), "loading the export manifest"),
  exportAccess: evidenceAccessApi.exportAccess,
  viewAttachment: evidenceAccessApi.viewAttachment,
  exportAttachment: evidenceAccessApi.exportAttachment,
};
