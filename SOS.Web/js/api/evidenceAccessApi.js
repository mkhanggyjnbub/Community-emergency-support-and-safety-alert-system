import { apiClient } from "./apiClient.js";

const encode = encodeURIComponent;

export const evidenceAccessApi = {
  sendMetadata(userId, sosId) {
    const query = new URLSearchParams({ userId });
    if (sosId) query.set("sosId", sosId);
    return apiClient.get(`/evidence-access/send/metadata?${query}`);
  },
  send: (body) => apiClient.post("/evidence-access/send", body),
  viewAccesses: () => apiClient.get("/evidence-access/accesses"),
  viewAccess: (grantId, evidenceId) => apiClient.get(
    `/evidence-access/accesses/${encode(grantId)}/evidence/${encode(evidenceId)}`,
  ),
  exportManifest: (grantId, evidenceId) => apiClient.get(
    `/evidence-access/exports/${encode(grantId)}/evidence/${encode(evidenceId)}/manifest`,
  ),
  exportAccess: (grantId) => apiClient.getBlob(
    `/evidence-access/exports/${encode(grantId)}`,
    { timeoutMs: 120_000 },
  ),
  viewAttachment: (grantId, evidenceId, attachmentId) => apiClient.getBlob(
    `/evidence-access/accesses/${encode(grantId)}/evidence/${encode(evidenceId)}/attachments/${encode(attachmentId)}`,
  ),
  exportAttachment: (grantId, evidenceId, attachmentId) => apiClient.getBlob(
    `/evidence-access/exports/${encode(grantId)}/evidence/${encode(evidenceId)}/attachments/${encode(attachmentId)}`,
  ),
};
