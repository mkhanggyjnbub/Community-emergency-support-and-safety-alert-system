# Source-backed architecture notes

Revision: 36490dcf3321000d3434393e0c805e867e0779b5

Repository: https://github.com/mkhanggyjnbub/Community-emergency-support-and-safety-alert-system.git

Scope: high-level runtime architecture and the main SOS path across Backend, SOS.Mobile, SOS.Web and Database. This is an N-Layer multi-project application with Repository Pattern. The diagram does not assert production deployment or live provider availability. All arrows describe verified code paths; incomplete contracts appear only in the qualification card.

## Files

- community-emergency.html: standalone interactive viewer; select nodes for source links, use Route/Lens to explore, and Export for report assets.
- candidate.json: editable Archify architecture source with commit-pinned source ranges.
- review-2/: passing final validation and browser receipts for the delivered HTML.
- visual-check/: screenshots and capture receipt.
- candidate.before-layout-review.json: earlier layout retained as review history, not the delivered candidate.

## Project references (compile-time, not network calls)

| Project | Verified references | Evidence |
|---|---|---|
| SOS.API | BLL, Shared | Backend/SOS.API/SOS.API.csproj:10-11 |
| SOS.BLL | DAL, Shared | Backend/SOS.BLL/SOS.BLL.csproj:8-9 |
| SOS.DAL | Shared | Backend/SOS.DAL/SOS.DAL.csproj:9 |
| SOS.Shared | No project references | Backend/SOS.Shared/SOS.Shared.csproj:1-7 |
| SOS.Tests | API, BLL, DAL; MSTest and Moq | Backend/SOS.Tests/SOS.Tests.csproj:10-18 |

API's presentation registrations bind BLL realtime publisher interfaces to SignalR implementations (Backend/SOS.API/Extensions/ServiceCollectionExtensions.cs:27-32). This callback does not introduce a BLL project reference to API. BLL registration calls AddDataAccess (Backend/SOS.BLL/Extensions/ServiceCollectionExtensions.cs:20).

## SOS behavior and qualifications

1. Mobile Provider gathers the request and enqueues before syncing (SOS.Mobile/lib/providers/sos_provider.dart:308-378). SosDao inserts the local SOS and sync_queue record in one SQLite transaction (SOS.Mobile/lib/data/local/dao/sos_dao.dart:16-36). Repository verifies the current owner and marks success only after API acceptance (SOS.Mobile/lib/data/repositories/local_first_sos_repository.dart:61-81). Retryable transport/HTTP failures are retained (same file:140-173).
2. SosApi sends the stable request ID as Idempotency-Key (SOS.Mobile/lib/data/remote/sos_api.dart:24-42). The authenticated controller validates a supplied key and invokes BLL; a missing header is allowed (Backend/SOS.API/Controllers/SosRequestController.cs:44-69,124-150).
3. BLL validates, checks requester ownership on replay, and uses clientRequestId as the SOS primary key (Backend/SOS.BLL/Services/Implementations/SosRequestService.cs:81-125,155-205). The actual code uses sos_request_id, not a separate unique (user_id, client_request_id) column pair. DAL saves and handles a primary-key collision (Backend/SOS.DAL/Repositories/Implementations/SosRequestRepository.cs:44-78). SQL defines the UUID primary key and Point geometry (Database/production_migration.sql:275-291).
4. The registered worker scans active SOS every two seconds (Backend/SOS.BLL/Extensions/ServiceCollectionExtensions.cs:57-59; Backend/SOS.BLL/BackgroundJobs/SosDispatchWorker.cs:15-41). Dispatch checks audience settings and accepted rescue states, expands supporter radius, adds dispatchers after 60 seconds, persists recipients, then attempts SignalR (Backend/SOS.BLL/Services/Implementations/SosDispatchService.cs:22-108,218-228). Persistence and realtime publication are sequential, not a single atomic transaction.
5. NotificationRealtimePublisher sends to user/staff groups (Backend/SOS.API/Hubs/NotificationRealtimePublisher.cs:17-32); mobile and web have matching NotificationReceived handlers (SOS.Mobile/lib/services/signalr_service.dart:35-36; SOS.Web/js/realtime/signalrClient.js:32-34). Realtime delivery is not guaranteed device receipt.

## External-service evidence

| Integration | Implementation / caller evidence | Qualification |
|---|---|---|
| Mapbox | SOS.DAL/ExternalServices/Mapbox/MapboxDirectionsClient.cs:25-59; SOS.BLL/Services/Implementations/MapService.cs:254-289 | Token/provider configuration required. |
| Nominatim + Mapbox places | SOS.DAL/ExternalServices/Places/HybridMapPlacesClient.cs:17-43; SOS.BLL/Services/Implementations/MapService.cs:235-250 | Enabled providers queried concurrently; this is federated search, not a sequential fallback. |
| Cloudinary | SOS.DAL/ExternalServices/Cloudinary/CloudinaryEvidenceStorage.cs:32-82; SOS.BLL/Services/Implementations/EvidenceService.cs:153 | Media adapters registered in DAL. |
| Redis | SOS.DAL/ExternalServices/Caching/RedisPlaceSearchCache.cs:23-60; SOS.DAL/ExternalServices/Caching/RedisCommentRateLimitStore.cs:95-119 | Place cache and comment rate limiting, not a message broker or SOS outbox. |
| Google identity | SOS.DAL/ExternalServices/Security/GoogleIdentityVerifier.cs:12-25; SOS.BLL/Services/Implementations/AuthService.cs:39 | ID-token verification; requires allowed client audiences. |
| SMTP | SOS.DAL/ExternalServices/Implementations/SmtpEmailSender.cs:21-52; SOS.BLL/Services/Implementations/AuthService.cs:482 | OTP email; no named mail vendor inferred. |
| FCM | SOS.DAL/ExternalServices/Implementations/FirebaseNotificationPushSender.cs:30-71; SOS.BLL/Services/Implementations/NotificationService.cs:1026-1048 | Managed emergency alerts only; credentials, project and active push tokens required. SOS dispatch does not call this adapter. Mobile foreground handler: SOS.Mobile/lib/services/firebase_service.dart:20-46. |
| VNPT eKYC | SOS.DAL/ExternalServices/Ekyc/VnptEkycProvider.cs:21-69; SOS.BLL/Services/Implementations/EkycService.cs:45-51 | Provider selected in SOS.DAL/Extensions/ServiceCollectionExtensions.cs:168-177; Mock fallback, not proof of a live VNPT deployment. |

All Backend-relative paths in the preceding table begin with Backend/. External providers are grouped by responsibility in the overview, rather than expanded into every adapter class.

## Unverified interactions

- SosUpdated, RescueStatusChanged and mobile ChatMessageReceived are client subscription hooks. A search across Backend/SOS.API and Backend/SOS.BLL found no matching server publishers. They are incomplete or future contracts, not verified end-to-end interactions. There is no claim that a particular roadmap promises them.
- SOS.Web/js/api/sosApi.js:5 declares GET /sosrequest/{id}; the inspected SosRequestController has no matching GET action. GET active is implemented and audience-filtered in BLL.
- No SMS gateway, cloud queue, separate microservice deployment, or separate SOS.Domain/Application/Infrastructure projects is inferred.

## Verification and workspace

Final candidate passed validate, deliver, strict provenance check and real-browser check. Capture checks passed for light and dark themes at 1440×900 and 2048×1320. Light 1440×900 and dark 2048×1320 captures were visually inspected: labels fit, routes remain legible, and no node/label overlap was apparent. One routed line crossing remains between Web REST and mobile SignalR; there is no junction marker, and the endpoints/labels distinguish the paths. This is a readability qualification, not an additional interaction.

Application builds, tests and live external calls were not run because no application code or contracts changed. Only .archify/ was added by this task. Pre-existing untracked .agents/skills/ and skills-lock.json were preserved.

## Component source index

### Flutter Mobile

- SOS.Mobile/lib/providers/sos_provider.dart:308-378
- SOS.Mobile/lib/data/repositories/local_first_sos_repository.dart:24-81
- SOS.Mobile/lib/data/remote/sos_api.dart:24-42

### SOS.API

- Backend/SOS.API/Controllers/SosRequestController.cs:44-69
- Backend/SOS.API/Program.cs:89-97
- Backend/SOS.API/SOS.API.csproj:1-18

### SOS.BLL

- Backend/SOS.BLL/Services/Implementations/SosRequestService.cs:81-125
- Backend/SOS.BLL/Services/Implementations/SosDispatchService.cs:25-108
- Backend/SOS.BLL/Extensions/ServiceCollectionExtensions.cs:50-87

### SOS.Web

- SOS.Web/js/services/sosService.js:1-6
- SOS.Web/js/api/sosApi.js:1-6
- SOS.Web/js/realtime/signalrClient.js:18-44

### API SignalR Hub

- Backend/SOS.API/Hubs/NotificationRealtimePublisher.cs:8-33
- SOS.Mobile/lib/services/signalr_service.dart:15-36
- SOS.Web/js/realtime/signalrClient.js:23-36

### SOS.DAL

- Backend/SOS.DAL/Repositories/Implementations/SosRequestRepository.cs:44-78
- Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs:28-69
- Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs:128-177

### PostgreSQL / PostGIS

- Database/production_migration.sql:5-10
- Database/production_migration.sql:275-301
- Backend/SOS.DAL/Database/SosDbContext.cs:1401-1425

### Mapbox + Nominatim

- Backend/SOS.DAL/ExternalServices/Mapbox/MapboxDirectionsClient.cs:25-59
- Backend/SOS.DAL/ExternalServices/Places/HybridMapPlacesClient.cs:17-43
- Backend/SOS.DAL/ExternalServices/Nominatim/NominatimPlacesClient.cs:54-89

### Cloudinary

- Backend/SOS.DAL/ExternalServices/Cloudinary/CloudinaryEvidenceStorage.cs:32-82
- Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs:33-45

### Redis

- Backend/SOS.DAL/ExternalServices/Caching/RedisPlaceSearchCache.cs:23-60
- Backend/SOS.DAL/ExternalServices/Caching/RedisCommentRateLimitStore.cs:95-119

### Identity + delivery

- Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs:149-177
- Backend/SOS.BLL/Services/Implementations/NotificationService.cs:1026-1048
- Backend/SOS.DAL/ExternalServices/Security/GoogleIdentityVerifier.cs:10-26
