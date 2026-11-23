import { storage } from "../utils/storage.js";

export const SESSION_CACHE_TTL_MS = 30_000;
const key = "sos:verified-session:v1";
let memory = null;

export function sessionIdentity() {
  return JSON.stringify([storage.get("authSessionId"), storage.get("authUserId"), storage.get("authLoginType")]);
}

function tokenClaims() {
  try {
    const payload = storage.get("accessToken")?.split(".")[1];
    const claims = JSON.parse(atob(payload.replace(/-/g, "+").replace(/_/g, "/")));
    return claims;
  } catch { return null; }
}
const tokenExpiresAt = () => {
  const exp = tokenClaims()?.exp;
  return Number.isFinite(exp) ? exp * 1000 : 0;
};

export function invalidateSessionCache() {
  memory = null;
  try { sessionStorage.removeItem(key); } catch { /* Memory caching works without Web Storage. */ }
}

export function getCachedSession(isSupported) {
  try {
    const entry = memory ?? JSON.parse(sessionStorage.getItem(key) || "null");
    const now = Date.now();
    // Decoding only checks consistency with the token; signature/authorization remain on the server.
    const claims = tokenClaims();
    const role = claims?.role ?? claims?.["http://schemas.microsoft.com/ws/2008/06/identity/claims/role"];
    if (!entry || entry.version !== 1 || !storage.get("accessToken")
        || !storage.get("authSessionId") || entry.sessionId !== storage.get("authSessionId")
        || entry.userId !== storage.get("authUserId") || entry.loginType !== storage.get("authLoginType")
        || claims?.sub !== entry.userId || role !== entry.role || claims?.login_type !== entry.loginType
        || typeof entry.tokenId !== "string" || entry.tokenId !== claims?.jti
        || !Number.isFinite(entry.verifiedAt) || !Number.isFinite(entry.expiresAt)
        || entry.verifiedAt > now || entry.expiresAt <= now || entry.expiresAt <= entry.verifiedAt
        || entry.expiresAt > entry.verifiedAt + SESSION_CACHE_TTL_MS
        || tokenExpiresAt() <= now || entry.expiresAt > tokenExpiresAt()
        || !isSupported(entry)) {
      invalidateSessionCache();
      return null;
    }
    memory = entry;
    return { userId: entry.userId, loginType: entry.loginType, role: entry.role };
  } catch {
    invalidateSessionCache();
    return null;
  }
}

export function setCachedSession(session) {
  const verifiedAt = Date.now();
  const expiresAt = Math.min(verifiedAt + SESSION_CACHE_TTL_MS, tokenExpiresAt());
  if (expiresAt <= verifiedAt || !storage.get("authSessionId")) return;
  memory = { version: 1, sessionId: storage.get("authSessionId"),
    userId: session.userId, loginType: session.loginType, role: session.role,
    tokenId: tokenClaims()?.jti, verifiedAt, expiresAt };
  try { sessionStorage.setItem(key, JSON.stringify(memory)); } catch { /* Keep L1 when storage is unavailable. */ }
}

if (typeof window !== "undefined" && typeof window.addEventListener === "function") window.addEventListener("storage", (event) => {
  if (event.storageArea === window.localStorage && (event.key === null
      || ["accessToken", "refreshToken", "authSessionId", "authUserId", "authLoginType"].includes(event.key))) {
    invalidateSessionCache();
  }
});
