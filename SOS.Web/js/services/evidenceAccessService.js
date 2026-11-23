import { evidenceAccessApi } from "../api/evidenceAccessApi.js";

function dataOf(response, action) {
  if (response?.success !== true || response.data == null) throw new Error(`Unexpected response while ${action}.`);
  return response.data;
}

export const evidenceAccessService = {
  metadata: async (userId, sosId) => dataOf(await evidenceAccessApi.metadata(userId, sosId), "loading Evidence metadata"),
  requests: async () => {
    const rows = dataOf(await evidenceAccessApi.requests(), "loading access requests");
    if (!Array.isArray(rows)) throw new Error("Unexpected access request list.");
    return rows;
  },
  create: async (input) => dataOf(await evidenceAccessApi.create(input), "creating an access request"),
  evidence: async (grantId, evidenceId) => dataOf(await evidenceAccessApi.evidence(grantId, evidenceId), "loading granted Evidence"),
  exportManifest: async (grantId, evidenceId) => dataOf(await evidenceAccessApi.exportManifest(grantId, evidenceId), "loading the export manifest"),
  viewAttachment: evidenceAccessApi.viewAttachment,
  exportAttachment: evidenceAccessApi.exportAttachment,
};
