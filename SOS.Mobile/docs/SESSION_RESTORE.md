# Mobile session restoration

- SQLite caches the profile. SharedPreferences stores the selected local user ID; secure storage holds access/refresh tokens.
- flutter run / installing an update normally preserves app storage. A genuinely empty cache has no local profile and cannot open an authenticated offline session. This is unrelated to Neon access.
- Startup no longer grants online status by decoding a local JWT, and the old debug malformed-token bypass is removed.
- A locally owned, unexpired access token permits cached/offline mode. When access has expired, the existing offline fallback requires a matching stored access-token subject plus a retained refresh token. No offline restoration is allowed with a missing/malformed/foreign access token or no cached user.
- Online: GET /api/auth/session validates an unexpired access token against backend session/account checks. Expired/rejected access uses the existing refresh workflow. Only backend-confirmed login/session/refresh enables remote services. Invalid refresh clears the local session pointer/tokens; it does not delete pending SOS records.
- Network/backend failures retain eligible offline state, clearly labeled with Retry connection. Losing connectivity downgrades online state without deleting credentials/cache.
- Login offers Continue as guest. Guest Home has static safety information/emergency numbers and Sign in; no account navigation, profile, SOS submit or community actions. It does not create tokens or a fake user.

Manual checks: stored session + backend stopped; stored session + Wi-Fi off; expired access + valid refresh online; revoked refresh online; empty app data offline; guest entry/back to login; reconnect and Retry connection. No automatic data clearing or database reset is performed.
