import { apiClient } from "./apiClient.js";

const encode = encodeURIComponent;

export const evidenceAccessApi = {
  metadata(userId, sosId) {
    const query = new URLSearchParams({ userId });
    if (sosId) query.set("sosId", sosId);
    return apiClient.get(`/evidence-access/metadata?${query}`);
  },
  create: (body) => apiClient.post("/evidence-access/requests", body),
  requests: () => apiClient.get("/evidence-access/requests"),
  detail: (id) => apiClient.get(`/evidence-access/requests/${encode(id)}`),
  evidence: (grantId, evidenceId) => apiClient.get(
    `/evidence-access/grants/${encode(grantId)}/evidence/${encode(evidenceId)}/view`,
  ),
  exportManifest: (grantId, evidenceId) => apiClient.get(
    `/evidence-access/grants/${encode(grantId)}/evidence/${encode(evidenceId)}/export-manifest`,
  ),
  viewAttachment: (grantId, evidenceId, attachmentId) => apiClient.getBlob(
    `/evidence-access/grants/${encode(grantId)}/evidence/${encode(evidenceId)}/attachments/${encode(attachmentId)}/view`,
  ),
  exportAttachment: (grantId, evidenceId, attachmentId) => apiClient.getBlob(
    `/evidence-access/grants/${encode(grantId)}/evidence/${encode(evidenceId)}/attachments/${encode(attachmentId)}/export`,
  ),
};
