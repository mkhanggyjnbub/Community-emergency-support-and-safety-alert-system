# Direct Google sign-in

Android WAN deployment, HTTPS reverse proxy and release build instructions:
[WAN_GOOGLE_LOGIN.md](WAN_GOOGLE_LOGIN.md).

Google proves identity; SOS.API continues to issue its existing access and refresh tokens.
No Firebase Authentication or new database migration is required: `app_user.google_sub`
is already unique and `password_hash` / `phone_number` are nullable.

## Configuration

1. In Google Cloud Console, configure the OAuth consent screen and create a Web OAuth client.
2. Add the frontend origins (for example `http://localhost:8080`) to Authorized JavaScript origins.
3. The shared `SOS.API/appsettings.json` includes this project's public Web and
   Desktop OAuth client IDs, so a fresh checkout accepts the same Google token
   audiences on another backend computer. No Google client secret is required
   by the API to validate ID tokens. Override for a different Google project
   using environment variables or .NET user secrets:
   `GoogleAuth:ClientIds:0` = Web client ID. Environment variable equivalent:
   `GoogleAuth__ClientIds__0`. Add further accepted audiences by index only when required.
   An empty configuration rejects Google sign-in; it does not disable audience checks.

### Current OAuth project and Render environment

The Web client ID shared by Android, SOS.Web and the API is
`298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com`.
Android passes it as `serverClientId`, so the API validates that Web audience,
not an Android debug/release client ID. Signature, issuer and expiry validation
remain enabled in `GoogleIdentityVerifier`.

Set these environment variables on the Render **Backend** service:

| Variable | Value |
| --- | --- |
| `GoogleAuth__ClientIds__0` | `298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com` |
| `Cors__AllowedOrigins__0` | `https://community-emergency-support-and-safety.onrender.com` |

Update any other `GoogleAuth__ClientIds__N` override that still contains the old
Web ID; remove duplicate old-Web entries rather than leaving that audience accepted.
The existing Desktop audience at index 1 remains
`461970230588-t5448tfcgq1g3qdgh2ousgqilmalfrdo.apps.googleusercontent.com`
to preserve Windows login. If Render already overrides `GoogleAuth__ClientIds__1`
for Windows, keep that Desktop value. Migrating Windows to the new project would
also require a Desktop OAuth client; do not substitute the new Web client for it.

On the Render **Frontend Static Site**, retain
`VITE_API_BASE_URL=https://sos-api-4v5z.onrender.com`.
No Google environment variable is required there: the static build includes the
public ID from `SOS.Web/config/apiConfig.js`. `GOOGLE_SERVER_CLIENT_ID` is a Flutter
compile-time define in `SOS.Mobile/config/render.json`, not a Render API variable.
Restart/redeploy Backend and rebuild/redeploy Frontend after updating configuration;
rebuild/reinstall Mobile to replace the ID embedded in existing APKs.

Register these Authorized JavaScript origins on the new **Web OAuth client**:

- `https://community-emergency-support-and-safety.onrender.com` (production Web).
- `http://localhost` and `http://localhost:3000` (the README's local Web server).
- If using those alternative local URLs: `http://127.0.0.1:3000`,
  `http://localhost:5500`, `http://127.0.0.1:5500`,
  `http://localhost:8080`, `http://127.0.0.1:8080`.

Origins contain no page path or trailing slash. The current Google Identity
Services integration uses a JavaScript callback, so no Authorized redirect URI
is required for this flow. The API origin is not a JavaScript origin for the
separately hosted Web client. Google setup reference:
https://developers.google.com/identity/gsi/web/guides/get-google-api-clientid.

Firebase FCM keeps its existing project/configuration; Google OAuth uses the new
project independently. No Firebase Authentication or client secret is added.

### Testing the same Android APK against another backend computer

Keep the APK installed; running Flutter on the second computer would replace it
with a build signed using that computer's signing certificate. Start the second
backend on port 5080, authorize USB debugging on that computer, and run:

```powershell
& "$env:LOCALAPPDATA\Android\sdk\platform-tools\adb.exe" reverse tcp:5080 tcp:5080
```

For an Android debug APK using localhost, API and SignalR traffic now reaches
that computer. Google account selection occurs before the API call: a canceled
Google flow does not establish a backend failure. Connection errors indicate
transport issues; an API 401 may indicate a rejected Google token or account;
an API 500 requires checking the server log (configuration, database, or another
dependency). Never paste ID tokens or credentials into logs or chat.

Local User Secrets and environment variables override the shared configuration.
If another computer has old GoogleAuth values, update those overrides as well.

### Client configuration

4. SOS.Web defaults to this project's public Web client ID in `config/apiConfig.js`.
   Fresh checkouts do not require `runtimeConfig.local.js` for Google sign-in.
   For another project, copy `SOS.Web/config/runtimeConfig.example.js` to the
   ignored `runtimeConfig.local.js` and override `googleClientId` with that Web
   client ID. Register the exact frontend origin in Google's Authorized JavaScript origins.
5. Android: create an Android OAuth client for the actual application ID and signing
   certificate SHA-1 (configure both debug and release certificates when needed).
   Run Flutter with `--dart-define=GOOGLE_SERVER_CLIENT_ID=<web-client-id>`.
   This integration does not require `google-services.json` for Google sign-in.
6. iOS: create an iOS OAuth client for the bundle ID; configure its reversed client ID
   URL scheme in Runner/Info.plist. Pass `GOOGLE_IOS_CLIENT_ID` and
   `GOOGLE_SERVER_CLIENT_ID` using `--dart-define`. The URL scheme must be configured
   before testing on a device. Native iOS builds require macOS/Xcode.

OAuth client IDs are public configuration. Never place a client secret or service-account
key in a frontend. Only basic Google identity is requested; no Google API access is needed.
The Flutter button uses native authentication on Android/iOS and the existing
Desktop OAuth flow on Windows. Windows retains its separate Desktop client and
credential configuration. Flutter Web is not supported by this button; use SOS.Web
for browser sign-in.

### Verification after the Web client migration (2026-12-02)

- Backend build: passed, zero warnings/errors. Backend tests: 1,251 passed,
  34 integration tests skipped (external test services/configuration required).
- Web build and 483 tests passed, including the check that Web, Mobile defaults,
  Render JSON, WAN release profile and Backend use the same Web audience.
  Both login pages and their modules returned HTTP 200 from the built site.
- Android release build using `--dart-define-from-file=config/render.json` passed.
  APK: `../SOS.Mobile/build/app/outputs/flutter-apk/app-release.apk`.
  The available SDK was Flutter 3.44.4 / Dart 3.12.2; the team's pinned WAN
  distribution profile remains Flutter 3.50.0 and was not changed.
  The APK retains `com.example.community_emergency_sos` and its existing local
  release key. `apksigner verify` passed; the actual certificate SHA-1 is
  `4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2`.
  Use this actual certificate when comparing the new Android Release OAuth client.
- All 525 Flutter tests passed. Full analyzer reports one warning and 14 info
  diagnostics outside this configuration change; the format check reports
  18 existing files requiring formatting. No unrelated files were reformatted.
- No Google audience overrides were found in local .NET user secrets, process,
  User/Machine environment, VS Code settings or a Web runtime config.
- `google-services.json` / `GoogleService-Info.plist` were absent locally and
  were not created or modified. Firebase FCM delivery was not tested.
- Browser host was unavailable, so visual/Console checks could not run.
  Real Google account sign-in, Cloud Console registrations and deployed Render
  environment values still require verification after redeployment.

## API and account behavior

`POST /api/auth/google` accepts `idToken`, `deviceIdentifier`, `deviceName`, `platform`
(`web`, `android`, `ios`), optional `existingPassword`, and `loginType` (`USER` by
default, or `STAFF`). Both account domains use `GoogleLoginRequest` and the shared
`GoogleLoginAsync` entry point. Password login similarly uses `POST /api/auth/login`
with `LoginRequest.LoginType`. Web supplies its page's account domain; Mobile uses
`USER`. The split `login_user`, `login_staff`, `google_user`, and `google_staff`
routes have been removed. Rebuild clients when updating Backend.
Staff Google login only links/signs in existing active Staff accounts, preserves
their stored role, and never creates a User or Staff account.
It returns the same login envelope as `/api/auth/login`.

- Look up the Google subject first, so an already linked account keeps its user ID.
- On first sign-in, a verified Gmail or Google Workspace email can link to the
  matching active SOS account directly from the Google account picker.
- For a Google Account with an email address that Google does not manage, linking
  an existing SOS account requires its current password. Enter it on the SOS login
  screen before selecting Google again.
- A different Google subject cannot replace a previously linked subject.
- Pending/disabled accounts are not activated or unlocked by Google sign-in.
- When USER sign-in finds no existing account, it creates an active Customer with
  the verified Google email, no SOS password, and the usual SOS defaults.
- Registration of an existing Google-only email returns conflict and directs the user
  to Google sign-in and password setup in Profile.
- `GET /api/profile` includes `hasPassword` and `isGoogleLinked` for the
  authenticated account. Profile shows a yellow reminder when Google is linked and no
  password exists. The profile page reuses its existing response, and the change-password form reads Profile before enabling submission. The separate auth/password-status endpoint has been removed.
- `POST /api/auth/change-password` also supports first password setup for Google users:
  submit `newPassword` and `confirmPassword`, omitting or leaving `oldPassword` empty.
  For an account with a password, the correct `oldPassword` remains mandatory. The
  database state is rechecked under the account lock, so stale clients cannot bypass it.
  Both setup and change revoke existing sessions and require signing in again.
- Password reset does not send OTP to accounts without a password.
- Existing accounts keep their profile, password, roles and history.

Test both existing and new accounts across Web/Mobile, wrong audience/expired token,
blocked accounts, registration conflicts and third-party email linking before release.

References:
- https://developers.google.com/identity/gsi/web/guides/verify-google-id-token
- https://pub.dev/packages/google_sign_in

## Account-domain access errors

A verified Google identity belonging to Staff cannot sign in through USER login,
and an existing Customer/Supporter cannot sign in through STAFF login. The API
returns HTTP 403 with `You do not have permission to access this application.`
No account is created/linked and no application session is issued for this path.
A new Google identity still registers a Customer through USER login; an unknown
identity cannot create a Staff account through STAFF login. Correct Staff login
continues to preserve the existing staff role. Clients must not persist an
opposite-domain response as a successful login.
