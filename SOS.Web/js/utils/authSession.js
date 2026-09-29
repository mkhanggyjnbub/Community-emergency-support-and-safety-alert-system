import { storage } from "./storage.js";

const SESSION_KEY = "authSession";
const ROLE_CLAIM = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

function decodeJwtPayload(token) {
  try {
    const encoded = token.split(".")[1];
    if (!encoded) return {};
    const normalized = encoded.replace(/-/g, "+").replace(/_/g, "/");
    const padded = normalized.padEnd(Math.ceil(normalized.length / 4) * 4, "=");
    const bytes = Uint8Array.from(window.atob(padded), (character) => character.charCodeAt(0));
    return JSON.parse(new TextDecoder().decode(bytes));
  } catch {
    return {};
  }
}

function removeSession() {
  storage.remove("accessToken");
  storage.remove(SESSION_KEY);
}

export const authSession = {
  save(loginResult) {
    const claims = decodeJwtPayload(loginResult.token);
    const session = {
      userId: loginResult.userId,
      fullName: loginResult.fullName,
      loginType: loginResult.loginType,
      expiresAt: loginResult.expiresAt,
      mustChangePassword: Boolean(loginResult.mustChangePassword),
      role: claims.role ?? claims[ROLE_CLAIM] ?? "",
    };
    storage.set("accessToken", loginResult.token);
    storage.set(SESSION_KEY, JSON.stringify(session));
    return session;
  },

  get() {
    const token = storage.get("accessToken");
    const rawSession = storage.get(SESSION_KEY);
    if (!token || !rawSession) return null;

    try {
      const session = JSON.parse(rawSession);
      if (!session.expiresAt || new Date(session.expiresAt).getTime() <= Date.now()) {
        removeSession();
        return null;
      }
      if (!session.role) {
        const claims = decodeJwtPayload(token);
        session.role = claims.role ?? claims[ROLE_CLAIM] ?? "";
      }
      return session;
    } catch {
      removeSession();
      return null;
    }
  },

  clear: removeSession,

  markPasswordChanged() {
    const session = this.get();
    if (!session) return;
    session.mustChangePassword = false;
    storage.set(SESSION_KEY, JSON.stringify(session));
  },

  isAdministrator() {
    const session = this.get();
    return session?.loginType?.toUpperCase() === "STAFF"
      && session?.role === "Administrator";
  },
};
