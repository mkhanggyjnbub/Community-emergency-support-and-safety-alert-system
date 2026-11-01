import { evidenceApi } from "../api/evidenceApi.js";

const PIN_PATTERN = /^\d{6}$/;

function dataOf(response, description) {
  if (response?.success !== true || response.data == null) {
    throw new Error(`Unexpected response while ${description}.`);
  }
  return response.data;
}

function requirePin(pin) {
  if (!PIN_PATTERN.test(pin || "")) throw new Error("The PIN must contain exactly 6 digits.");
  return pin;
}

export const evidenceService = {
  getAccess: async (userId) => dataOf(await evidenceApi.getAccess(userId), "loading Evidence access"),
  getAll: async (userId) => {
    const items = dataOf(await evidenceApi.getAll(userId), "loading Evidence");
    if (!Array.isArray(items)) throw new Error("Unexpected Evidence list response.");
    return items;
  },
  getDetail: async (userId, groupId, pin) => dataOf(
    await evidenceApi.getDetail(userId, groupId, requirePin(pin)),
    "loading Evidence details",
  ),
  verifyPin: async (userId, pin) => dataOf(
    await evidenceApi.verifyPin({ userId, pin: requirePin(pin) }),
    "verifying Evidence PIN",
  ),
  download: (fileUrl, pin) => evidenceApi.download(fileUrl, requirePin(pin)),
};
