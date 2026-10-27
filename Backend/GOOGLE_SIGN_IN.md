# Direct Google sign-in

Google proves identity; SOS.API continues to issue its existing access and refresh tokens.
No Firebase Authentication or new database migration is required: `app_user.google_sub`
is already unique and `password_hash` / `phone_number` are nullable.

## Configuration

1. In Google Cloud Console, configure the OAuth consent screen and create a Web OAuth client.
2. Add the frontend origins (for example `http://localhost:8080`) to Authorized JavaScript origins.
3. Configure the API using environment variables or .NET user secrets:
   `GoogleAuth:ClientIds:0` = Web client ID. Environment variable equivalent:
   `GoogleAuth__ClientIds__0`. Add further accepted audiences by index only when required.
   An empty configuration rejects Google sign-in; it does not disable audience checks.
4. Copy `SOS.Web/config/runtimeConfig.example.js` to the ignored
   `runtimeConfig.local.js` and set `googleClientId` to that Web client ID.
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
The Flutter button uses native authentication on Android/iOS; Flutter Web/Windows are
not supported by this button. Use SOS.Web for browser sign-in.

## API and account behavior

`POST /api/auth/google` accepts `idToken`, `deviceIdentifier`, `deviceName`, `platform`
(`web`, `android`, `ios`), and optional `existingPassword`.
It returns the same login envelope as `/api/auth/login`.

- Look up the Google subject first, so an already linked account keeps its user ID.
- Otherwise match the normalized email to an existing active account and link it.
- For verified Gmail/Google Workspace identities, Google is authoritative for the email.
- For other email domains, first linking requires the existing app password. Enter it
  in the login password field and select Google again. The password is verified, not changed.
- A different Google subject cannot replace a previously linked subject.
- Pending/disabled accounts are not activated or unlocked by Google sign-in.
- A new Google user is a Customer, has no password and keeps the usual SOS defaults.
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
