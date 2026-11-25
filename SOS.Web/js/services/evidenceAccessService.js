import { evidenceAccessApi } from "../api/evidenceAccessApi.js";

function dataOf(response, action) {
  if (response?.success !== true || response.data == null) throw new Error(`Unexpected response while ${action}.`);
  return response.data;
}

export const evidenceAccessService = {
  sendMetadata: async (userId, sosId) => dataOf(await evidenceAccessApi.sendMetadata(userId, sosId), "loading Send Evidence Access metadata"),
  sendAllActive: async (userId, reason) => {
    const metadata = dataOf(await evidenceAccessApi.sendMetadata(userId), "loading Send Evidence Access metadata");
    const evidenceIds = Array.isArray(metadata.evidence)
      ? metadata.evidence.map((item) => item.evidenceId).filter(Boolean)
      : [];
    if (!evidenceIds.length) throw new Error("This user has no active Evidence to request.");
    return dataOf(await evidenceAccessApi.send({
      targetUserId: userId,
      targetSosRequestId: null,
      reason: reason.trim(),
      allEvidenceForSos: false,
      evidenceIds,
      permissions: ["view", "export"],
    }), "sending Evidence access");
  },
  viewAccesses: async () => {
    const rows = dataOf(await evidenceAccessApi.viewAccesses(), "viewing Evidence accesses");
    if (!Array.isArray(rows)) throw new Error("Unexpected access request list.");
    return rows;
  },
  send: async (input) => dataOf(await evidenceAccessApi.send(input), "sending Evidence access"),
  viewAccess: async (grantId, evidenceId) => dataOf(await evidenceAccessApi.viewAccess(grantId, evidenceId), "viewing granted Evidence"),
  exportManifest: async (grantId, evidenceId) => dataOf(await evidenceAccessApi.exportManifest(grantId, evidenceId), "loading the export manifest"),
  exportAccess: evidenceAccessApi.exportAccess,
  viewAttachment: evidenceAccessApi.viewAttachment,
  exportAttachment: evidenceAccessApi.exportAttachment,
};
