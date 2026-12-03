# Community SOS Staff

The staff app opens the notification inbox after sign-in with an existing Staff account. It uses the Community SOS API and its Staff SignalR group.

## Run

```powershell
flutter pub get
flutter run
```

The app uses the project's Render API by default. When testing against another HTTPS deployment, pass `--dart-define=API_BASE_URL=https://your-backend.example/api`. SignalR uses the same origin.

## Google sign-in

Staff Mobile can reuse the Web OAuth client ID and API URL from the Mobile Render profile:

```powershell
flutter run --dart-define-from-file=../SOS.Mobile/config/render.json
```

Run this from `SOS.Staff.Mobile`. Google sign-in sends the Google ID token to `POST /api/auth/google` with `loginType: STAFF`. The email must belong to an existing Staff account.

- Android uses package `com.example.community_emergency_sos_staff`. Register an Android OAuth client in the same Google Cloud project as the Web client, with this package and the certificate SHA-1 of the signed build. Run `./android/gradlew.bat -p android :app:signingReport` to inspect the signing configuration.
- iOS uses bundle ID `com.example.communityEmergencySosStaff`. Register its iOS OAuth client, add its reversed client ID as a Runner URL scheme, and configure the client using `GIDClientID` or `--dart-define=GOOGLE_IOS_CLIENT_ID=...`.

## System notifications

The app shows Staff notifications from SignalR while it is open. Android uses the `staff_notifications` channel with high importance and vibration. In-app viewing works without Firebase configuration.

To receive notifications while the app is in the background or closed, deploy the Backend with Staff push support and register the separate app in the Firebase project used by that Backend:

- Android app ID `com.example.community_emergency_sos_staff`. Place the matching client `google-services.json` in `android/app/`.
- iOS bundle ID `com.example.communityEmergencySosStaff`. Add the matching client `GoogleService-Info.plist` to the Runner target, enable Push Notifications in Xcode, and configure the APNs key for the Firebase iOS app.
- Open the app, sign in with a Staff account, and grant notification permission. Device settings control whether a delivered notification can appear as a banner or vibrate.

The sign-in credentials and Firebase service-account key are managed outside this project.
