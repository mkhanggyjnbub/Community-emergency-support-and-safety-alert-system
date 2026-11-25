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

function requireMatchingPins(pin, confirmation) {
  const validatedPin = requirePin(pin);
  if (validatedPin !== requirePin(confirmation)) throw new Error("The PIN confirmation does not match.");
  return validatedPin;
}

export const evidenceService = {
  getAccess: async (userId) => dataOf(await evidenceApi.getAccess(userId), "loading Evidence access"),
  createPin: async (userId, pin, confirmation) => dataOf(
    await evidenceApi.createPin({
      userId,
      pin: requireMatchingPins(pin, confirmation),
      confirmPin: confirmation,
    }),
    "creating Evidence PIN",
  ),
  changePin: async (userId, currentPin, newPin, confirmation) => {
    const validatedCurrentPin = requirePin(currentPin);
    const validatedNewPin = requireMatchingPins(newPin, confirmation);
    if (validatedCurrentPin === validatedNewPin) {
      throw new Error("The new PIN must be different from the current PIN.");
    }
    return dataOf(await evidenceApi.changePin({
      userId,
      currentPin: validatedCurrentPin,
      newPin: validatedNewPin,
      confirmNewPin: confirmation,
    }), "changing Evidence PIN");
  },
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
