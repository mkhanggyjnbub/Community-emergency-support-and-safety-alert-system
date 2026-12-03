# Community SOS Staff

The staff app opens the notification inbox after sign-in with an existing Staff account. It uses the Community SOS API and its Staff SignalR group.

## Architecture

Staff Mobile is a separate Flutter project that follows the Provider and Repository structure of `SOS.Mobile`. `lib/app/app.dart` assembles the dependencies with `MultiProvider`.

- `presentation/screens/` contains the Staff login and notification inbox.
- `providers/` owns sign-in, session restoration and refresh, and inbox state.
- `data/repositories/` maps API responses into models and persists sessions in Secure Storage. `data/remote/` handles REST requests to the Backend.
- `services/` integrates the Google SDK, SignalR, Firebase Messaging, and local system notifications.
- `config/` contains API, SignalR, and Google OAuth settings.

The inbox reads from the Backend through REST. SignalR and Firebase Messaging trigger inbox refreshes and use the local notification service for foreground alerts. Secure Storage keeps the Staff tokens and installation ID across app launches.

## Run

Run from `SOS.Staff.Mobile` with its Render profile.

```powershell
flutter pub get
flutter run --dart-define-from-file=config/render.json
```

The app uses the project's Render API by default. When testing against another HTTPS deployment, pass `--dart-define=API_BASE_URL=https://your-backend.example/api`. SignalR defaults to the same origin and supports a separate `SIGNALR_HUB_URL` in the deployment profile.

## Google sign-in

`config/render.json` uses the same Render API, SignalR hub, and Google Web OAuth client ID as the User Mobile profile. Google sign-in sends the Google ID token to `POST /api/auth/google` with `loginType: STAFF`. The email must belong to an existing Staff account.

For local OAuth overrides, create `config/google_auth.local.json` with a `GOOGLE_SERVER_CLIENT_ID` and an optional `GOOGLE_IOS_CLIENT_ID` for the Staff bundle. Git ignores this file. Load it after the Render profile to give the local Google settings precedence.

```powershell
flutter run --dart-define-from-file=config/render.json --dart-define-from-file=config/google_auth.local.json
```

- Android uses package `com.example.community_emergency_sos_staff`. Register an Android OAuth client in the same Google Cloud project as the Web client, with this package and the certificate SHA-1 of the signed build. Run `./android/gradlew.bat -p android :app:signingReport` to inspect the signing configuration.
- iOS uses bundle ID `com.example.communityEmergencySosStaff`. Register its iOS OAuth client, add its reversed client ID as a Runner URL scheme, and configure the client using `GIDClientID` or `--dart-define=GOOGLE_IOS_CLIENT_ID=...`.

## System notifications

The app shows Staff notifications from SignalR while it is open. Android uses the `staff_notifications` channel with high importance and vibration. In-app viewing works without Firebase configuration.

To receive notifications while the app is in the background or closed, deploy the Backend with Staff push support and register the separate app in the Firebase project used by that Backend:

- Android app ID `com.example.community_emergency_sos_staff`. Place the matching client `google-services.json` in `android/app/`.
- iOS bundle ID `com.example.communityEmergencySosStaff`. Add the matching client `GoogleService-Info.plist` to the Runner target, enable Push Notifications in Xcode, and configure the APNs key for the Firebase iOS app.
- Open the app, sign in with a Staff account, and grant notification permission. Device settings control whether a delivered notification can appear as a banner or vibrate.

The sign-in credentials and Firebase service-account key are managed outside this project.
