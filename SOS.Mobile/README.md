# Community Emergency SOS Mobile

Shared Flutter project for Community SOS User and Staff. On Android the
`user` and `staff` flavors open separate apps from `lib/main.dart`.

## Build User or Staff for Android

Build either Android app from `SOS.Mobile`.

```powershell
.\tools\build_release_apk.ps1 -App user
.\tools\build_release_apk.ps1 -App staff
```

Both commands use `config/render.json` and write verified APKs to
`build/distribution/`. User builds keep the `community-sos-wan-` filename
prefix and Staff builds use `community-sos-staff-wan-`. Pass `-BuildNumber`
with the version code for the next release. Add `-DryRun` to inspect the
configuration before building.

| Flavor | Application ID | Signing |
| --- | --- | --- |
| `user` | `com.example.community_emergency_sos` | Existing `android/key.properties` release key |
| `staff` | `com.example.community_emergency_sos_staff` | Existing Android debug key by default, or a dedicated `android/staff-key.properties` release key |

The Staff default preserves the key used by the previous standalone Staff APK
on this machine. When choosing a different registered Staff key, pass its
certificate SHA-1 with `-ExpectedSigningSha1`. Keep the same package and
certificate for updates to a previously installed app.

```powershell
flutter run --flavor user --dart-define-from-file=config/render.json
flutter run --flavor staff --dart-define-from-file=config/render.json
```

To override Google settings for Staff locally, load the Git-ignored
`config/google_auth.staff.local.json` after the Render profile. It accepts
`GOOGLE_SERVER_CLIENT_ID`. Use a Web client ID accepted by the selected Backend.

```powershell
flutter run --flavor staff --dart-define-from-file=config/render.json --dart-define-from-file=config/google_auth.staff.local.json
```

## Architecture

The application uses responsibility-based folders rather than Clean Architecture:

1. Screens observe Provider state.
2. Providers coordinate repository contracts.
3. User repositories use REST and SQLite. Its sync service processes queued offline changes when connectivity returns.
4. `lib/staff/` contains its login and inbox. Staff repositories use REST and Secure Storage, with SignalR and Firebase for notifications.

Device integrations are represented by dedicated services for GPS, Firebase Cloud Messaging, local notifications, storage, permissions, synchronization, and SignalR.

## Configuration

### Emergency push notifications

Foreground alerts work through SignalR and FCM. For background/terminated
delivery, place each Android Firebase app's `google-services.json` in
`android/app/src/user/` or `android/app/src/staff/` as appropriate. On iOS,
add `GoogleService-Info.plist` to the Runner target. Git ignores these files.
The authenticated app registers its current FCM token
with `PUT /api/notifications/push-token`.

For Android heads-up alerts, register an Android app in the same Firebase
project with package name `com.example.community_emergency_sos`, download its
`google-services.json` to `android/app/src/user/`, and rebuild the app. Sign in as a
Customer or Supporter and allow notifications when Android asks (Android 13+).
The app creates the high-importance `emergency_alerts` channel at launch.
SOS notifications are marked visible on the Android lock screen. On the phone,
allow notifications for this app and allow lock-screen notifications for the
`emergency_alerts` channel. Android retains channel settings already chosen by
the user; if a development device previously disabled this channel, re-enable
it in system settings or reinstall the app to test the default settings.
High importance can show a heads-up alert, but Android and the device's
lock-screen, Do Not Disturb and battery settings decide whether the display
wakes. A powered-off phone cannot receive FCM.
FCM messages with a notification type show a system notification while the app is open
and while it is in the background. Android users can change channel importance
in system settings; a heads-up banner depends on those settings and device
state. If the channel was previously created with lower importance, clear app
data or reinstall for development, or change its importance in Android settings.

The backend uses Firebase Admin SDK with Application Default Credentials. Set
`GOOGLE_APPLICATION_CREDENTIALS` to the service-account JSON path on the API
host and `FirebaseMessaging__ProjectId` to the project ID in
`google-services.json`. Keep the private key outside this repository and never
put it in the mobile app. For a PowerShell development session:

```powershell
$env:GOOGLE_APPLICATION_CREDENTIALS = 'C:\secure\sos-service-account.json'
$env:FirebaseMessaging__ProjectId = 'sos-notification-6d51b'
```

The Android package in the local `google-services.json` is
`com.example.community_emergency_sos`, matching `android/app/build.gradle.kts`.
Production builds must supply their own ignored Firebase client file. Enable
the Firebase Cloud Messaging API (HTTP v1) in the same Firebase project.
An accepted FCM request is dispatch acceptance, not proof of device receipt.
Use the same Firebase project ID on the backend and Android client. To verify
end to end, trigger an emergency notification for a signed-in device, then
repeat with the app in the foreground, background, and closed. Check that the
device receives a heads-up banner and that the notification appears in the tray.

For an end-to-end check, sign in on two Android devices using the same Supporter
account and verify both receive a Dispatcher emergency announcement. Then send
an SOS from another account, request additional support, and invite the
Supporter from Dispatcher. Repeat with the Supporter app open, in the
background, and normally closed. Tap each notification: the app refreshes the
server notification and SOS state before opening Rescue or the notification
inbox. Sign out on one device and confirm that it no longer receives account
pushes while the other device still does. Also verify token rotation and
switching accounts on one phone. Force-stopping the Android app in system
settings is a separate OS state and can prevent delivery until it is opened.


### Android phone over USB or LAN

From `SOS.Mobile/`, run:

```powershell
# Default debug connection: automatically forward port 5080 over ADB.
flutter run --flavor user

# Recommended: ensure the backend is running, then use USB when the selected
# phone is USB-connected, otherwise LAN.
./tools/run_android.ps1

# USB: establish adb reverse and use 127.0.0.1 for both API and SignalR.
./tools/run_android.ps1 -Connection USB

# LAN: automatically detect the computer's active LAN IPv4 address.
./tools/run_android.ps1 -Connection LAN

# Select a phone or override the backend IP when needed.
./tools/run_android.ps1 -Connection LAN -DeviceId YOUR_DEVICE_ID -LanHost 192.168.1.10
```

The script discovers ADB even when it is not on PATH. Connect and authorize the
phone first; wireless deployment requires Android Wireless debugging to be paired
separately. LAN API access also works when Flutter deploys through a USB cable.
For LAN, the phone must reach the backend computer and the firewall must allow
port 5080. If nothing is listening on port 5080, the script starts `SOS.API` and
waits for it to become ready. Pass `-NoBackendStart` to require a backend that
was started separately. USB forwarding is re-established and verified each time
the script runs; launch stops with an actionable error when forwarding fails.

Connection mode is chosen at launch. To change from USB to LAN after unplugging
the cable, stop the current Flutter run and launch again in LAN mode. This does
not change Google OAuth configuration, pending SOS records or retry policies.
Use `-DryRun` to inspect the selected device and URLs without forwarding or
launching. When multiple phones are connected, supply `-DeviceId`.

Android debug builds default to `127.0.0.1`; the debug Gradle assembly forwards
port 5080 on connected, authorized devices (including emulators). Keep the USB
connection and backend running. Reconnecting requires another `flutter run` to
restore forwarding. Offline/unauthorized devices still require authorization;
this configuration cannot bypass Android USB permissions. With multiple Flutter
targets, select Android when prompted or use `flutter run --flavor user -d DEVICE_ID`.
LAN mode remains available through the script above. Android non-debug builds
retain the previous `10.0.2.2` default; configure a reachable backend for deployment.
The default on an iOS simulator is `localhost`. Override another environment
with `--dart-define=API_BASE_URL=...` and
`--dart-define=SIGNALR_HUB_URL=...`.

## Backend on Render

`config/render.json` selects the public Render backend for both REST and SignalR:

| Setting | Value |
| --- | --- |
| `API_CONNECTION` | `wan` |
| `API_BASE_URL` | `https://sos-api-4v5z.onrender.com/api` |
| `SIGNALR_HUB_URL` | `https://sos-api-4v5z.onrender.com/hubs/safety-alerts` |
| `GOOGLE_SERVER_CLIENT_ID` | `298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com` |

Run these commands from `SOS.Mobile/`:

```powershell
# Local backend, using the existing debug USB forwarding.
flutter run --flavor user

# Render backend (select the Android device when prompted).
flutter run --flavor user --dart-define-from-file=config/render.json

# Release APK using the existing local release signing settings.
flutter build apk --release --flavor user --dart-define-from-file=config/render.json
```

The APK is written to `build/app/outputs/flutter-apk/app-user-release.apk`. Use the
team's pinned Flutter/JDK toolchain and configure `android/key.properties` as
described in [TEAM_WAN_BUILD.md](tools/TEAM_WAN_BUILD.md). For a verified distribution
build with the existing certificate check and metadata, use the existing workflow:

```powershell
.\tools\build_wan_release_apk.ps1 -ApiBaseUrl 'https://sos-api-4v5z.onrender.com/api' -SignalRHubUrl 'https://sos-api-4v5z.onrender.com/hubs/safety-alerts' -BuildNumber 7
```

Choose a build number higher than the version being replaced. Native Android
already has `android.permission.INTERNET` in the main manifest and does not need
browser CORS configuration. The WAN release uses the existing HTTPS-only network
configuration. Once installed, it needs Internet access to Render; it does not
need a local backend, USB forwarding, or deployment of the app to Render.

Keep `/api` in the REST URL and `/hubs/safety-alerts` in the hub URL. This project's
WAN validation requires **both** endpoints; passing only `API_BASE_URL` is
insufficient. The existing `ApiConfig`, REST client and SignalR service read the
profile via compile-time defines. Change the profile and rebuild when the backend
URL changes. The file contains public configuration only; do not add credentials.

Google sign-in uses the same public Web OAuth client ID for local debug builds
(`lib/config/google_auth_config.dart`), this Render profile, and the WAN release
script (`tools/wan_build_profile.json`). A `--dart-define=GOOGLE_SERVER_CLIENT_ID`
override takes precedence over the default; update old launch/build overrides
when switching projects, then rebuild. This is a Flutter compile-time setting,
not an environment variable on the Render API service. Android OAuth clients
identify the existing package and debug/release certificates; their client IDs
are not used as `GOOGLE_SERVER_CLIENT_ID`. Google OAuth is independent of the
existing Firebase FCM project; keep `google-services.json` and signing keys unchanged.

## View Map

The Map screen uses the official Mapbox Flutter SDK for the base map. Mapbox
configuration, location search and location detail follow the application
layers instead of calling HTTP from the screen:

```text
MapScreen -> MapProvider -> MapRepository -> MapApi -> SOS.API
```

The public Mapbox token is obtained from `GET /api/map/configuration`; it is not
stored in Mobile source code. Location search and detail also go through the
Backend, so the Backend's Nominatim Redis cache policy applies to Mobile.

For a physical phone, replace `192.168.1.10` with the development computer's
LAN address:

```sh
flutter run --flavor user --dart-define=API_BASE_URL=http://192.168.1.10:5080/api --dart-define=SIGNALR_HUB_URL=http://192.168.1.10:5080/hubs/safety-alerts
```

## Commands

### Windows desktop

Install Visual Studio with the Desktop development with C++ workload and a
Windows SDK, then run from `SOS.Mobile/`:

```powershell
flutter config --enable-windows-desktop
flutter pub get
flutter run -d windows
```

The Windows client uses `http://localhost:5080/api` and
`http://localhost:5080/hubs/safety-alerts` by default. Start the Backend on
port 5080 before using server features. SQLite uses the existing desktop FFI
initialization. To build an executable, run `flutter build windows`.

Windows Google Login uses the system browser and a temporary loopback listener,
with authorization code + PKCE, state and nonce validation. The existing
Google Sign-In plugin remains in use on Android/iOS. Mapbox maps, QR camera
scanning and other mobile-only device integrations still require separate
Windows support.

### Google Login configuration

The project's Web and Desktop OAuth client IDs are already configured as public
defaults. `GOOGLE_SERVER_CLIENT_ID` uses the Web client; Windows uses
`GOOGLE_DESKTOP_CLIENT_ID`. OAuth client IDs are not secrets. Do not place a Web
client secret or backend credentials in this application.

The development backend allowlist has also been configured locally through
.NET User Secrets. Configure the same allowlist separately on deployed servers.
To override the defaults or set up another environment:

1. Create an OAuth client of type **Desktop app** in the same Google Cloud project.
2. Download its OAuth JSON, then import it from `SOS.Mobile/`:

   ```powershell
   ./tools/configure_google_desktop.ps1 -OAuthJsonPath 'C:\path\to\desktop-client.json'
   ```

   This writes `GOOGLE_DESKTOP_CLIENT_ID` and `GOOGLE_DESKTOP_CLIENT_SECRET`
   into `config/google_auth.local.json`, which is ignored by Git. Do not use a
   Web OAuth JSON or commit the downloaded JSON. Google's token endpoint for
   this Desktop client requires the matching Desktop client secret even with
   PKCE. Native desktop credentials cannot be kept confidential in a compiled
   app; PKCE remains required and the secret does not replace identity checks.
3. Add the Desktop client ID to the backend `GoogleAuth:ClientIds` allowlist,
   keeping the existing Web client ID. Restart the backend after changing it.
   Desktop tokens have the Desktop client as their audience; do not disable
   audience validation to work around a missing allowlist entry.
4. Run:

```powershell
flutter run -d windows
```

Windows debug runs automatically read `config/google_auth.local.json` from the
project directory, including when launched with a working directory inside the
Windows build output. The local JSON is not bundled as an asset or tracked by
Git. Explicit `--dart-define` credentials take precedence. Release builds do not
search project files; build them with:

```powershell
flutter build windows --dart-define-from-file=config/google_auth.local.json
```

Google returns to an ephemeral `http://127.0.0.1:<port>/oauth2/callback` URL;
use the Desktop client type for this flow. Closing the browser without completing
sign-in leaves the app waiting until its three-minute timeout. Denying consent
cancels sign-in without creating an application session. The app sends the ID
token to the existing `/api/auth/google` endpoint; it does not persist Google
access or refresh tokens. The backend continues to validate Google's signature,
issuer, audience, expiry, account status and linking rules.

For Android, create an OAuth client of type **Android** using application ID
`com.example.community_emergency_sos` and the signing certificate SHA-1 of the
installed build. The current machine's debug SHA-1 is
`27:A0:7D:D9:7E:61:A7:09:AC:B5:84:EA:60:03:A9:67:15:5A:2C:EE`.
The registered Android OAuth client ID is
`461970230588-99l0bc5drpcas7u2d4tbcd06jk4sl6jt.apps.googleusercontent.com`.
It identifies the package/signing certificate in Google Cloud and is not passed
as `serverClientId` in the application.
Use the Web client ID as `GOOGLE_SERVER_CLIENT_ID`, not the Android client ID.
To build with the same registered debug certificate on another computer, copy
the shared key to `android/debug.keystore` over a private channel. Gradle uses
this file when present and otherwise uses the machine's default debug keystore.
When using a different debug certificate, register that certificate's SHA-1 in
the same Google Cloud project.

From `android/`, run `.\gradlew.bat :app:signingReport` and check `Variant: userDebug`
for the selected key and its SHA-1. Use JDK 21. On a fresh clone, run
`flutter build apk --debug --flavor user` from `SOS.Mobile/` first so Flutter creates the
local SDK paths and wrapper files.

Release APKs signed with the same release certificate share one Android OAuth
registration across devices and build computers.

To test Android against a separate Google Cloud project, put the Web client ID
and the matching debug keystore file name (relative to `android/`) in the
ignored `config/google_auth.android.local.json` file. For example:

```json
{
  "GOOGLE_SERVER_CLIENT_ID": "YOUR_WEB_CLIENT_ID.apps.googleusercontent.com",
  "ANDROID_DEBUG_KEYSTORE": "sos-oauth-debug.keystore"
}
```

Add the same Web client ID to the backend's `GoogleAuth:ClientIds` allowlist
and start SOS.API with the updated settings. Run this from `SOS.Mobile/`:

```powershell
flutter run --flavor user --dart-define-from-file=config/google_auth.android.local.json
```

### Android release signing

Create ignored `android/key.properties` locally with `storeFile`, `storePassword`,
`keyAlias`, and `keyPassword`. Use forward slashes for Windows paths. Keep the
keystore outside the repository and back it up securely. Release builds read
these settings; they no longer fall back to the debug signing key. Missing or
placeholder settings fail release signing, while debug builds remain available.
`flutter run` still uses the debug key; the release key is used by
`flutter build apk --release` or `flutter run --release`.

Supply reachable `API_BASE_URL` and `SIGNALR_HUB_URL` defines when building a
release APK. The automatic Gradle ADB forwarding hook is debug-only. Release builds allow
cleartext HTTP only to 127.0.0.1 for USB demos; other hosts require HTTPS.
Use the USB release workflow below instead of the emulator address default.
Changing from a debug certificate to release cannot update an already installed
APK with a different signing certificate. Plan installation to preserve any
unsent local SOS data; do not automatically uninstall the existing application.
For iOS, also configure the iOS OAuth client ID and required URL scheme.

If the OAuth consent screen is in testing mode, add the signing-in Google
account to the project's test users. Desktop sign-in requires Internet access
to Google and a reachable SOS backend. Device platform metadata retains the
existing backend-compatible values; Windows currently uses the existing `web`
fallback, while the desktop device identifier remains stable in secure storage.

### Run release mode on a physical Android phone over USB

Start the Backend in one terminal, from the repository root:

```powershell
cd Backend/SOS.API
dotnet run
```

The current launch profile listens on `http://0.0.0.0:5080`. Connect the phone,
accept USB debugging, then run in a second terminal from the repository root:

```powershell
cd SOS.Mobile
./run_release.ps1

# Choose explicitly when more than one authorized phone is connected.
./run_release.ps1 -DeviceId YOUR_DEVICE_ID

# Inspect the selected phone, URLs and Flutter command without launching.
powershell -ExecutionPolicy Bypass -File ./run_release.ps1 -DryRun
```

The script selects only a physical Android phone, checks the Backend TCP port,
sets up `adb reverse` and runs interactive `flutter run --release` with
`API_BASE_URL=http://127.0.0.1:5080/api` and
`SIGNALR_HUB_URL=http://127.0.0.1:5080/hubs/safety-alerts`. Press `q` to quit Flutter.
Run it again after reconnecting USB. Use `-Port` if Backend listens on another
port. DryRun requires an authorized phone but does not require a running Backend;
it does not build, install, change ADB reverse or launch Flutter.

This is a build-computer workflow: Flutter, Android SDK and the registered release
keystore configured in local `android/key.properties` are required. The release
certificate SHA-1 is `A9:3A:75:4A:9D:B5:D9:1D:B2:BA:54:B6:B0:DC:7B:82:26:C4:49:CB`.
Keep `GOOGLE_SERVER_CLIENT_ID` as the Web OAuth client ID. `flutter run --flavor user`
still uses debug mode and that computer's debug signing certificate. Emulator
defaults are unchanged; the script supplies the physical-phone URLs explicitly.

A release APK cannot update a debug APK signed with a different certificate.
Preserve all pending SOS/evidence before deciding to uninstall the debug app;
this script never uninstalls it automatically. Google still requires Internet
access, while the SOS Backend connection uses the USB cable.

To check script device selection, DryRun, forwarding failures and Flutter exit
codes using isolated mocks (no connected phone or app installation):

```powershell
powershell -ExecutionPolicy Bypass -File ./tools/test_run_release.ps1
```

### Distribute one signed release APK for USB demos

Build centrally using the existing registered release keystore. Recipients install
this APK; they do not rebuild it with Flutter and do not need a signing key.
Every copy of the same APK has the same signing certificate, regardless of the
phone or the computer running Backend. Google Cloud must register this package
and the release SHA-1 printed by the build script.

From SOS.Mobile on the build computer:

```powershell
./tools/build_release_apk.ps1 -BuildNumber 2
```

The script builds a universal release APK with API and SignalR URLs on
127.0.0.1:5080, verifies the signature against the registered release fingerprint,
and writes the APK plus a checksum/configuration manifest to build/distribution/.
Increase BuildNumber for later releases. Use -DryRun to inspect the build command.

On each demo computer, start the current Backend on port 5080, connect the phone
through USB and authorize USB debugging, then run:

```powershell
# Configure forwarding for an already installed release APK.
./tools/connect_release_usb.ps1

# Optionally install or update the release APK without deleting app data.
./tools/connect_release_usb.ps1 -ApkPath ./build/distribution/community-sos-usb-build2.apk
```

The connection script needs ADB/Android Platform-Tools, not Flutter. It never
runs flutter run or automatically uninstalls an app. With multiple phones, pass
-DeviceId. Reconnect forwarding after changing computers or reconnecting USB.
Each computer must run Backend with the shared /api/auth/login and /api/auth/google endpoints
and the project's accepted Google Web client ID. The phone still needs Internet
access for Google account selection.

A debug installation signed with a different certificate cannot be updated in
place by this release APK. Preserve any pending SOS/evidence before deciding how
to replace that debug installation; neither script deletes it. Later APK updates
using the same release key can retain the installation and its data.

This APK uses USB forwarding for Backend connectivity. It is not an Internet or
Wi-Fi deployment. For those deployments build with reachable HTTPS API and
SignalR URLs; the release network policy does not allow arbitrary HTTP hosts.

### General

```sh
flutter pub get
flutter analyze
flutter test
flutter run --flavor user
```
