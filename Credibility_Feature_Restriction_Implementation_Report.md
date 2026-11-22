# Credibility Feature Restriction Implementation Report

Ngày thực hiện: 2026-11-21 (Asia/Saigon)

## 1. Kết luận

Trạng thái tổng thể: **PARTIALLY IMPLEMENTED**.

Backend, policy database-driven, quota atomic, moderation integration, Admin API, notification outbox, User Web và Admin Web đã được triển khai. Backend build và toàn bộ `SOS.Tests` đều thành công. Trạng thái tổng thể chưa được đánh dấu COMPLETE vì migration chưa được chạy trên PostgreSQL test, bộ Web test đầy đủ không thể khôi phục dependency trong môi trường hiện tại, và Flutter tooling bị treo trước khi trả kết quả analyze/test.

| Hạng mục | Trạng thái |
|---|---|
| Business defects (GENERAL penalty, suspension expiration) | COMPLETE |
| Database schema và migration SQL | COMPLETE, chưa execute |
| Database-driven policy và fallback | COMPLETE |
| Atomic sliding-window quota/idempotency | COMPLETE, chưa có PostgreSQL runtime test trong phiên này |
| Comment/Checkpoint/Dangerous Route/Report/Supporter/Rescue enforcement | COMPLETE |
| Admin API, validation, optimistic concurrency, audit | COMPLETE |
| Broadcast notification và offline inbox | COMPLETE |
| Admin/User Web | COMPLETE, targeted test passed; full suite BLOCKED |
| Flutter UI/client integration | IMPLEMENTED, analyze/test BLOCKED |
| Public Evidence Management | NOT IMPLEMENTED theo yêu cầu, vì hệ thống không có public evidence workflow hoàn chỉnh |

## 2. Kiến trúc áp dụng

Giữ nguyên kiến trúc hiện có `SOS.API -> SOS.BLL -> SOS.DAL`, PostgreSQL, Web JavaScript và Flutter Provider. Không tạo project/tầng mới và không tạo notification system hay authorization system thứ hai.

Luồng enforcement:

1. Authentication và role authorization hiện có.
2. Kiểm tra trạng thái/suspension theo thời gian thực.
3. Đọc credibility score và rule có hiệu lực từ database.
4. Dùng fallback matrix tương đương seed khi rule chưa có hoặc rule store tạm lỗi.
5. Với LIMIT/LIMIT_REVIEW, chiếm reservation trong transaction có PostgreSQL advisory lock.
6. Thực hiện ownership/state validation và nghiệp vụ domain.
7. Complete usage sau khi domain lưu thành công; release reservation khi domain thất bại.
8. REVIEW/LIMIT_REVIEW tạo pending/change request, không publish trực tiếp.

Emergency/safety floor được bảo vệ khỏi rule Admin: SOS, map/read/search, credibility/history/restore, notification, emergency contacts/Safety Circle và active rescue update không bị khóa do credibility.

## 3. Thành phần tái sử dụng

- `CredibilityRestrictionRule`, `CredibilityAccessPolicy`, `CredibilityAccessService`.
- `Notification`, `NotificationRecipient`, `NotificationService`, notification worker, SignalR/FCM/offline inbox.
- Map change-request/moderation workflow hiện có.
- Report moderation workflow hiện có.
- Existing role authorization, JWT login-type claim, Staff và AppUser tách biệt.
- Manual SQL migration convention và PostgreSQL `uuidv7()` hiện có.
- Redis comment anti-spam vẫn tồn tại độc lập với credibility quota.

## 4. Database

Migration: `Backend/Database/20261121_credibility_feature_restriction.sql`.

### Nâng cấp `credibility_restriction_rule`

Thêm/hợp thức hóa `access_type`, `max_usage`, `window_minutes`, `effective_from`, `created_at`, `version`; thêm CHECK cho score, access type, quota và version; thêm unique scope và effective lookup index. Seed Restricted/Critical dùng `ON CONFLICT DO NOTHING`, không ghi đè rule Admin đã có.

### Bảng mới

- `feature_usage_event`: reservation/completed event, unique `(user_id, feature_code, request_id)`, sliding-window indexes và FK AppUser.
- `credibility_restriction_rule_history`: old/new JSON, version, Staff FK và Notification FK.

Quota sử dụng sliding window. Advisory transaction lock theo user/feature ngăn request đồng thời vượt giới hạn. Request ID chống tính trùng. Reservation hết hạn hoặc domain thất bại không làm mất lượt; completed event mới được tính dài hạn. Cleanup worker giữ completed event 31 ngày và dọn reservation hết hạn.

Future-effective update dùng snapshot audit của phiên bản trước cho đến đúng `effective_from`; thay đổi quota/window không xóa usage cũ.

### Cách chạy an toàn

1. Sao lưu database và chạy trên database test có cùng schema/version PostgreSQL.
2. Chạy toàn bộ backend test trước migration.
3. Thực thi migration bằng client PostgreSQL được phê duyệt, ví dụ `psql -v ON_ERROR_STOP=1 -f Backend/Database/20261121_credibility_feature_restriction.sql`.
4. Xác minh constraint/index/seed và chạy concurrency/integration tests.
5. Chỉ lập lịch production sau khi review backup/rollback và maintenance plan.

Migration **không được chạy trong phiên này** và không được chạy trên production.

## 5. Policy đã tích hợp

Restricted (20–49): comment 5/24h; checkpoint create 2/24h + review; dangerous route create 1/24h + review; report 3/60m; update nội dung public qua review; block Supporter register/ready/rescue accept.

Critical (0–19): block comment/map writes và Supporter entry actions; report 2/24h + review. Xóa comment của chính mình và emergency safety floor không bị credibility policy khóa.

Normal (50–100): không có restriction bổ sung.

## 6. Business defects đã sửa

### GENERAL penalty

Root cause: code từ chối penalty có Support Point deduction cho non-Supporter. Guard này đã được bỏ. Customer nhận credibility deduction/suspension hợp lệ và applied support deduction bằng 0; Supporter vẫn bị trừ Support Point tối đa theo số dư thực tế. `ViolationRecord` lưu mức thực tế đã áp dụng. Có test riêng Customer và Supporter.

### Temporary suspension expiration

`AccountSuspensionState` là nguồn quyết định chung: temporary suspension hết hạn được coi active ngay cả khi background job chưa đổi status; permanent suspension không tự hết hạn. Auth flow vẫn tự normalize status khi đăng nhập. Credibility/profile/report/supporter/rescue paths dùng cùng thời gian hiệu lực.

### Map moderation invariant

Phát hiện và sửa thêm lỗi: “update private” trước đây chỉ kiểm tra visibility mới, nên nội dung public có thể bị đổi trực tiếp sang private. Service nay xác minh bản ghi hiện tại thực sự private; draft private được sửa trực tiếp, published content luôn tạo change request.

### Critical report fallback

Fallback path cũ coi `LIMIT_REVIEW` là quota chuẩn 10/phút. Đã sửa thành 2/1.440 phút theo policy và giữ trạng thái pending review.

## 7. API

- `GET /api/credibility/access`
- `GET /api/credibility/access/usage`
- `GET /api/admin/credibility-access-rules`
- `GET /api/admin/credibility-access-rules/{id}`
- `GET /api/admin/credibility-access-rules/{id}/history`
- `PUT /api/admin/credibility-access-rules/{id}`

Admin routes yêu cầu role `Administrator` và STAFF login type. Service xác minh Staff active trong database. Update nhận version, quota, effective date và notification content; stale version trả 409. 403/429 trả stable code, structured quota/reset data và `Retry-After` khi có thể.

## 8. Admin Management và Notification

Admin Web có list rule, edit form, access/quota/effective validation, before/after preview, notification title/content và queue status. Feature/credibility scope không được đổi từ form.

Rule update, history và một scheduled notification được lưu trong cùng database transaction. No-change/stale/failed update không tạo notification. Worker resolve tất cả active Customer/Supporter/Staff, bao gồm Admin tạo thay đổi, lưu recipient trước external delivery, rồi dùng realtime/push hiện có. Unique recipient indexes và trạng thái delivery hỗ trợ retry/idempotency; offline recipient đọc từ inbox sau khi đăng nhập.

Thông báo giữ nội dung Admin nhập và bổ sung feature, score range, access type, effective timestamp có cấu trúc.

## 9. Web và Flutter

### Web

- Thêm trang `Manage Credibility Access Rules` vào staff sidebar cho Administrator.
- User access status hiển thị level, access mode, used/remaining/max, rolling window, reset time và pending review.
- 403/429 credibility message dùng stable error code và reset time.
- Comment/report gửi client request ID.
- Policy notification tiếp tục dùng notification screen/action hiện có.

### Flutter

- Model nhận `maxUsage`, `windowMinutes`, `remainingUsage`, `resetAt`, `requiresReview`.
- Access screen hỗ trợ ALLOW/LIMIT/REVIEW/LIMIT_REVIEW/BLOCK, quota, reset và pending moderation.
- Comment/dangerous-route create gửi idempotency key.
- 403/429 credibility error không hiển thị success giả; 429 dùng `Retry-After` khi có.
- SOS flow không bị thay đổi.

## 10. File đã tạo

- `Backend/Database/20261121_credibility_feature_restriction.sql`
- `Backend/SOS.API/Controllers/CredibilityAccessRulesController.cs`
- `Backend/SOS.BLL/BackgroundJobs/FeatureUsageCleanupWorker.cs`
- `Backend/SOS.BLL/DTOs/Credibility/CredibilityAccessLease.cs`
- `Backend/SOS.BLL/DTOs/Credibility/CredibilityAccessRuleDtos.cs`
- `Backend/SOS.BLL/Exceptions/CredibilityQuotaExceededException.cs`
- `Backend/SOS.BLL/Policies/Credibility/AccountSuspensionState.cs`
- `Backend/SOS.BLL/Services/Implementations/CredibilityAccessRuleService.cs`
- `Backend/SOS.BLL/Services/Interfaces/ICredibilityAccessRuleService.cs`
- `Backend/SOS.DAL/Entities/CredibilityRestrictionRuleHistory.cs`
- `Backend/SOS.DAL/Entities/FeatureUsageEvent.cs`
- `Backend/SOS.DAL/Repositories/Implementations/CredibilityAccessRuleRepository.cs`
- `Backend/SOS.DAL/Repositories/Interfaces/ICredibilityAccessRuleRepository.cs`
- `Backend/SOS.DAL/Repositories/Models/CredibilityAccessRuleModels.cs`
- `Backend/SOS.Tests/Services/CredibilityAccessRuleServiceTests.cs`
- `SOS.Web/js/api/credibilityAccessRuleApi.js`
- `SOS.Web/js/pages/credibilityAccessRulesPage.js`
- `SOS.Web/js/services/credibilityAccessRuleService.js`
- `SOS.Web/pages/admin/credibility-access-rules.html`
- `SOS.Web/tests/credibility-access-rules.test.mjs`

## 11. File đã chỉnh sửa

- API: `CreateReportForm.cs`, `CommentsController.cs`, `CredibilityController.cs`, `MapController.cs`, `ReportController.cs`, `ExceptionHandlingMiddleware.cs`.
- BLL DTO/policy: `CommentContracts.cs`, `CheckpointContracts.cs`, `DangerousRouteContracts.cs`, `ReportContracts.cs`, `CredibilityAccessDecision.cs`, `CredibilityAccessErrorData.cs`, `CredibilityAccessStatusDto.cs`, `CredibilityAccessErrorCodes.cs`, `CredibilityAccessModes.cs`, `CredibilityAccessPolicy.cs`, `CredibilityFeatureCodes.cs`.
- BLL services/DI: `CredibilityAccessService.cs`, `ICredibilityAccessService.cs`, `MapService.cs`, `NotificationService.cs`, `ProfileService.cs`, `ReportService.cs`, `RescueService.cs`, `SupporterCoordinationService.cs`, `SupporterRegistrationService.cs`, `ServiceCollectionExtensions.cs`.
- DAL: `SosDbContext.cs`, `CredibilityRestrictionRule.cs`, DAL `ServiceCollectionExtensions.cs`, `PenaltyApplication.cs`.
- Backend tests: `LayerDependencyTests.cs`, `CommentRateLimitControllerTests.cs`, `ExceptionHandlingMiddlewareTests.cs`, `CredibilityAccessPolicyTests.cs`, `CredibilityAccessServiceTests.cs`, `NotificationServiceTests.cs`, `ReportPenaltyDeliveryTests.cs`, `ReportServiceTests.cs`, cùng hai Phase-1 files `SupporterCandidateQueryTests.cs` và `LayerDependencyTests.cs`.
- Web: `staff-sidebar.html`, `profile.css`, `app.js`, `profileCredibilityPage.js`, `commentService.js`, `reportService.js`, `credibilityAccessError.js`.
- Mobile: `comment_api.dart`, `map_api.dart`, `map_repository.dart`, `credibility_model.dart`, `credibility_access_screen.dart`, `comment_provider.dart`, `credibility_access_error.dart`, `credibility_access_screen_test.dart`.

## 12. Kết quả build/test

### Trước triển khai

- Backend baseline: Passed 1.049, Failed 0, Skipped 30, Total 1.079.
- Ba Phase-1 tests: 3/3 passed.

### Sau triển khai

- `dotnet build Backend/Backend.sln --no-restore --nologo`: **succeeded**, 0 warning, 0 error.
- `dotnet test Backend/SOS.Tests/SOS.Tests.csproj --no-restore --nologo`: **Passed 1.072, Failed 0, Skipped 30, Total 1.102**, 48 giây.
- Targeted policy/controller/report group: 112/112 passed.
- Targeted Admin/penalty/architecture group: 27/27 passed.
- Web credibility targeted tests: 5/5 passed.
- JavaScript syntax checks cho các module mới: passed.

Một lần build được chạy đồng thời với test đã gặp file-lock `SOS.DAL.dll`; đây là xung đột process do hai compiler cùng ghi output. Build tuần tự ngay sau đó thành công như kết quả chính ở trên.

## 13. Skipped/blocked verification

30 backend tests bị skip là các integration tests đã có sẵn cần PostgreSQL/Redis/external integration configuration (auth concurrency, comment persistence/moderation, Redis quota/reservation/reconnect). Không test nào bị thêm Skip hoặc vô hiệu hóa để đạt kết quả.

- **Database migration/runtime concurrency: BLOCKED** — không có test database được cấp cấu hình trong phiên; migration không được execute.
- **Full Web suite: BLOCKED** — workspace ban đầu không có `node_modules`; `npm ci --ignore-scripts` thất bại với npm `Exit handler never called`, Node 24.9.0 cũng thấp hơn engine mà lockfile package yêu cầu (24.15.0). Partial `node_modules` đã được xóa sau kiểm tra. Một số test cũ độc lập cũng có expectation HTML lệch, nhưng không dùng chúng để tuyên bố kết quả feature.
- **Flutter analyze/test: BLOCKED** — `flutter analyze`, `dart analyze`, `dart format` và targeted `flutter test --no-pub` đều treo không có output; các Dart child process đã được dừng sau timeout để không để process nền.
- **Git status: BLOCKED** — Git CLI không có trong PATH; không commit/push/merge nào được thực hiện.

## 14. Hướng dẫn kiểm tra thủ công

1. Chạy migration trên PostgreSQL test và khởi động API.
2. Đăng nhập Administrator STAFF, mở `/pages/admin/credibility-access-rules.html`.
3. Tăng/giảm quota với version hiện tại; kiểm tra history, một notification scheduled và recipient User/Staff sau worker.
4. Dùng Restricted/Critical Customer gọi trực tiếp Comment/Map/Report API, kể cả hai request đồng thời và retry cùng Idempotency-Key.
5. Xác minh draft private sửa trực tiếp, published map item tạo pending change request, pending item không xuất hiện public.
6. Xác minh Restricted/Critical Supporter không bật Ready/accept mission mới nhưng mission ongoing không bị tự hủy.
7. Xác minh temporary suspension hết hạn và permanent suspension.
8. Dùng Node >= 24.15.0, chạy `npm ci` rồi `npm test` trong `SOS.Web`.
9. Khôi phục Flutter SDK/tooling, chạy `flutter analyze` và `flutter test` trong `SOS.Mobile`.

## 15. Vấn đề còn tồn tại

- Chưa có kết quả chạy migration và PostgreSQL advisory-lock concurrency test thực tế trong môi trường này.
- Chưa có kết quả full Web/Flutter suite do toolchain/dependency blockers nêu trên.
- Public Evidence Management không tồn tại trong product hiện tại nên không được tạo giả chỉ để gắn policy.
- Cần review vận hành retention 31 ngày theo dung lượng production thực tế trước rollout.

## 16. Hoàn thiện enforcement Web/Mobile (2026-11-22)

- Loại `COMMENT_UPDATE` khỏi feature catalog vì sản phẩm không có nghiệp vụ sửa comment; migration mới vô hiệu hóa các rule cũ thay vì xóa lịch sử.
- Full feature access được thống nhất tại 90 điểm; các client dùng 90 làm fallback khi response cũ thiếu trường.
- Checkpoint và dangerous route private chỉ được sửa/xóa trực tiếp khi decision là `ALLOW`. Với `REVIEW`/`LIMIT_REVIEW`, backend luôn tạo change request như nội dung public.
- Web và Mobile hiển thị quota còn lại, thời điểm reset và yêu cầu moderator review trước thao tác map có điều kiện; access status được tải lại sau thao tác tiêu thụ quota.
- Khi không tải được access decision, các thao tác community/Supporter bị giữ lại với thông báo retry; safety-floor không bị khóa.
- Bổ sung controller regression tests cho hai nhánh private `REVIEW` và `ALLOW` của checkpoint/dangerous route deletion.
- Targeted backend credibility/map tests: 85/85 passed. Web credibility source/UI tests: 6/6 passed.
