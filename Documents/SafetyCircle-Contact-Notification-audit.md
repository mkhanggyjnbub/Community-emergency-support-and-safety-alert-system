# Safety Circle, Contact, Notification audit

## Feature matrix before this change

| Feature | Backend | Web | Mobile | Initial status | Main gap |
| --- | --- | --- | --- | --- | --- |
| View Safety Circle member locations | Relationship and consent checks | Map overlay | Map provider | PARTIAL | Runtime with real accounts not verified |
| View Safety Circle members | Owner scoped | Overview and details | Read only screen | PARTIAL | Mobile could not manage members |
| Update member display name | Owner scoped PATCH | Editor | Missing | MISSING | Mobile action absent |
| Delete member | Owner scoped soft removal | Confirmation | Missing | MISSING | Mobile action absent |
| Scan QR | Separate invite QR endpoint | Browser camera scanner | Missing | BROKEN | Wrong platform and duplicate QR presentation |
| Add Safety Circle code | Join someone else's circle | Join page | Missing | BROKEN | Opposite direction from adding a member to own circle |
| Share live location | Authenticated API | Sharing control | GPS service | PARTIAL | Device/runtime behavior not verified end to end |
| Stop sharing | Authenticated API | Stop control | Stop service | PARTIAL | Device/runtime behavior not verified end to end |
| View contacts | Owner scoped list | List | Screen not routed/provider not registered | BROKEN | Mobile screen inaccessible |
| Contact settings | Owner scoped settings | SMS/call UI | SMS/call UI | PARTIAL | `share_location` not carried through contract |
| Auto add contact | N/A | N/A | Device contact picker only in settings | PARTIAL | No import action from Contact list |
| Add contact | Owner scoped POST | Form | Screen not routed/provider not registered | BROKEN | Mobile screen inaccessible |
| Update contact | Owner scoped PUT | Editor | Screen not routed/provider not registered | BROKEN | Mobile screen inaccessible |
| Delete contact | Owner scoped DELETE | Confirmation | Screen not routed/provider not registered | BROKEN | Mobile screen inaccessible |
| View notifications | Recipient scoped | List | Placeholder | MISSING | Mobile had no repository implementation or screen |
| View notification details | Recipient scoped/read state | Dialog | Placeholder | MISSING | Mobile detail flow absent |

## Architecture and data flow

- Safety Circle reads and mutations: Web page → `safetyCircleService` → `safetyCircleApi` → shared `apiClient` → `SafetyCircleController` → `SafetyCircleService` → `SafetyCircleRepository` → `SosDbContext` → `safety_circle` / `safety_circle_member` / `app_user`. Mobile uses Screen → Provider → Repository → Remote API before the same controller. The authenticated owner comes from JWT claims. `member-preview` and `members/by-code` resolve `app_user.connection_code`; QR scanning and typing converge before the same provider/repository/API action. Membership starts with location consent disabled.
- Live location: Web/Mobile → `SafetyCircleLiveLocationController` → `LiveLocationService` → circle repository and transient live location store. Reads filter circles by accepted membership and filter member location by consent. Stopping removes the stored state and publishes stop events. The transient store intentionally does not persist GPS samples to PostgreSQL.
- Contacts: Web page → service → API module → client; Mobile Screen → Provider → cached repository → remote API and local DAO. Both reach `ContactController` → `ContactService` / validator → `IContactRepository` → `SosDbContext` → `contact`. Repository queries and settings writes filter `owner_user_id`; the DAL boundary now receives a persistence write record instead of an API DTO. `notify_on_sos` remains derived from SMS/call flags, while `share_location` is saved separately.
- Notifications: Web/Mobile → service/provider → API module/repository → `NotificationController` → `NotificationService` → `NotificationRepository` → `notification_recipient` / `notification`. The repository filters by authenticated recipient ID and login type for list and detail; details mark that recipient as read. Staff consumers continue to use the same endpoints.
- Profile QR: `ProfileService` exposes `app_user.connection_code`. Web and Mobile Profile encode this value. Safety Circle has no separate QR endpoint, DTO, generator, storage column, or camera UI on Web. **Profile QR is the single QR identity used by Safety Circle.**

## Endpoint changes

- Reused: `GET /api/Profile`, Safety Circle overview/memberships/members/name/delete/live-location endpoints, Contact CRUD/settings, Notification list/detail.
- Added: `GET /api/SafetyCircle/member-preview?code=...`, `POST /api/SafetyCircle/members/by-code` for adding the scanned/typed Profile identity to the authenticated owner's circle.
- Changed: `GET /api/SafetyCircle/join-preview` now checks the authenticated requester and active target. Legacy join-request endpoints remain available for older clients.
- Removed: `GET /api/SafetyCircle/invite-qr`, its response DTO and dedicated SVG generator.

## Files changed

- Backend: `SOS.API/Controllers/SafetyCircleController.cs`; `SOS.BLL/Services/Implementations/{SafetyCircleService,ContactService,ContactSettingValidator}.cs`; `SOS.BLL/Services/Interfaces/ISafetyCircleService.cs`; `SOS.DAL/Repositories/{ContactSettingsWrite.cs,Interfaces/{IContactRepository,ISafetyCircleRepository}.cs,Implementations/{ContactRepository,SafetyCircleRepository}.cs}`; Contact and Safety Circle contracts; DAL QR generator registration/removal; service tests.
- Web: `pages/{profile/profile.html,safety-circle/{safety-circle,join}.html}`; `js/pages/{safetyCirclePage,safetyCircleJoinPage,contactPage,contactSettingsPage}.js`; `js/api/{apiClient,profileApi,safetyCircleApi}.js`; `js/services/{profileService,safetyCircleService,contactSettingsService}.js`; `tests/safetyCircleCode.test.mjs`.
- Mobile: `lib/app/{app,routes}.dart`; Safety Circle, Contact, Notification models/providers/repositories/remote APIs/screens; Contact local DAO; Settings navigation; Android/iOS camera permission declarations; `pubspec.yaml` and lockfile for `mobile_scanner`.
- Repository: `.gitignore` excludes the temporary Backend verification output.

## Verification and remaining limits

- Backend restore succeeded. Build with separate output path succeeded because a running API process held the default build DLLs. Backend tests: 65 passed.
- Web Node tests: 20 passed. Browser runtime inspection on localhost was denied by the browser permission gate; console/network and responsive rendering remain unverified in a browser.
- Mobile `flutter pub get` succeeded. `dart analyze lib test` succeeded before the final Safety Circle endpoint switch. Flutter tests passed (52) before the final Contact cache and Safety Circle endpoint changes. Later Flutter analyzer/test approval requests were denied, so final Mobile compilation/device behavior is unverified.
- No PostgreSQL instance or authenticated test accounts were used for an end-to-end database run. The authorization and mapping conclusions above come from code and unit tests.
- Contact `share_location` is now persisted and shown in settings. There is no Contact based location viewing endpoint in this repository; location viewing remains governed by Safety Circle membership and consent.
