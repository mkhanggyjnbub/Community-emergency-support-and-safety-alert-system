# Community SOS Staff

The staff app opens the notification inbox after password sign-in with an existing Staff account. It uses the existing Community SOS API and its Staff SignalR group.

## Run

```powershell
flutter pub get
flutter run
```

The app uses the project's Render API by default. When testing against another HTTPS deployment, pass `--dart-define=API_BASE_URL=https://your-backend.example/api`. SignalR uses the same origin.

## System notifications

The app shows Staff notifications from SignalR while it is open. Android uses the `staff_notifications` channel with high importance and vibration. In-app viewing works without Firebase configuration.

To receive notifications while the app is in the background or closed, deploy the Backend with Staff push support and register the separate app in the Firebase project used by that Backend:

- Android app ID `com.example.community_emergency_sos_staff`. Place the matching client `google-services.json` in `android/app/`.
- iOS bundle ID `com.example.communityEmergencySosStaff`. Add the matching client `GoogleService-Info.plist` to the Runner target, enable Push Notifications in Xcode, and configure the APNs key for the Firebase iOS app.
- Open the app, sign in with a Staff account, and grant notification permission. Device settings control whether a delivered notification can appear as a banner or vibrate.

The sign-in credentials and Firebase service-account key are managed outside this project.
