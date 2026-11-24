import { apiClient } from "./apiClient.js";

const pinOptions = (pin) => ({
  headers: { "X-Evidence-Pin": pin },
  preserveSessionOnUnauthorized: true,
});
const userQuery = (userId) => `userId=${encodeURIComponent(userId)}`;

export const evidenceApi = {
  getAccess: (userId) => apiClient.get(`/evidence/access?${userQuery(userId)}`),
  createPin: (body) => apiClient.post("/evidence/pin", body),
  changePin: (body) => apiClient.put("/evidence/pin", body, {
    preserveSessionOnUnauthorized: true,
  }),
  getAll: (userId) => apiClient.get(`/evidence?${userQuery(userId)}`),
  getDetail: (userId, groupId, pin) => apiClient.get(
    `/evidence/${encodeURIComponent(groupId)}?${userQuery(userId)}`,
    pinOptions(pin),
  ),
  verifyPin: (body) => apiClient.post("/evidence/verify", body, {
    preserveSessionOnUnauthorized: true,
  }),
  download(fileUrl, pin) {
    const url = new URL(fileUrl, window.location.origin);
    const baseUrl = new URL(apiClient.baseUrl, window.location.origin);
    const path = url.origin === baseUrl.origin && url.pathname.startsWith(baseUrl.pathname)
      ? `${url.pathname.slice(baseUrl.pathname.length)}${url.search}`
      : `${url.pathname}${url.search}`;
    return apiClient.getBlob(path, pinOptions(pin));
  },
};
