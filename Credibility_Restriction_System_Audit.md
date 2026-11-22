# Credibility-Based Feature Restriction & Management — System Audit

**Phạm vi audit:** mã nguồn hiện có của Community Emergency Support and Safety Alert System  
**Ngày audit:** 2026-11-21  
**Tính chất:** phân tích hiện trạng và đề xuất; không triển khai code, migration hay thay đổi dữ liệu  
**Quy ước đánh giá:** **Implemented** = đã có và được nối vào runtime; **Partial** = có một phần nhưng chưa đáp ứng trọn vẹn; **Missing** = chưa có luồng vận hành thực tế.

## 1. Executive summary

Hệ thống **đã có nền móng credibility tương đối hoàn chỉnh**, gồm điểm hiện tại trên `app_user`, lịch sử thay đổi, level tập trung, penalty/violation, suspension, policy quyết định quyền truy cập, endpoint xem trạng thái và enforcement ở nhiều luồng quan trọng. Tuy nhiên, cơ chế hiện tại là **policy hard-code trong BLL**, không phải policy do Administrator cấu hình từ cơ sở dữ liệu.

Kết luận tổng thể cho yêu cầu “Credibility-Based Feature Restriction & Management”:

| Hạng mục | Trạng thái | Kết luận ngắn |
|---|---|---|
| Điểm, level và lịch sử credibility | **Implemented** | Điểm 0–100, 5 level, history và idempotency đã có. |
| Enforcement theo credibility | **Partial** | Có ở comment, map, report, supporter registration/ready/accept; chưa bao phủ Public Evidence và CRUD comment đầy đủ. |
| Rule động do Administrator quản lý | **Missing** | Policy đang hard-code; bảng gần giống rule tồn tại nhưng không được đọc/ghi bởi service nào. |
| Quota/usage counter tổng quát | **Missing** | Comment và report có limiter riêng; chưa có counter dùng chung, atomic, theo rule. |
| REVIEW/LIMIT_REVIEW tổng quát | **Partial** | Map/report có workflow review riêng; chưa có engine chung ánh xạ access rule sang trạng thái moderation. |
| Trang/API quản trị access rule | **Missing** | Chưa có API, BLL/DAL hoặc UI quản lý rule theo feature và level. |
| Notification khi rule đổi | **Partial** | Hạ tầng inbox/SignalR/FCM/schedule tốt; chưa có event rule-change vì chức năng quản lý rule chưa tồn tại. |
| Audit và optimistic concurrency cho rule | **Missing** | Có activity log chung nhưng không lưu old/new policy; chưa có concurrency contract cho rule. |

**Khuyến nghị kiến trúc:** giữ `CredibilityAccessService` làm cổng quyết định duy nhất, thay policy hard-code bằng provider đọc rule đã chuẩn hóa từ DB và cache có version; bổ sung bộ đếm quota atomic có idempotency; kết nối REVIEW vào workflow của từng aggregate; quản trị rule chỉ dành cho Administrator; lưu audit old/new và phát notification bằng transactional outbox.

**Lỗi cần ưu tiên sửa độc lập với feature mới:** penalty có phạm vi `GENERAL` hiện có thể chọn Customer, nhưng nếu penalty cấu hình trừ Support Point thì `PenaltyApplication` ném lỗi với Customer, làm hỏng toàn bộ enforcement thay vì vẫn áp dụng phần credibility/suspension. Bằng chứng ở `ViolationEnforcementRepository.cs:97-117`, `PenaltyApplication.cs:17-18` và cấu hình SQL tại `Database/20261112_rebalance_supporter_point_penalties.sql:99-110`.

## 2. Kiến trúc và điểm tích hợp phù hợp

### 2.1 Backend

Backend dùng .NET theo mô hình phân lớp:

```text
Client
  -> SOS.API (controller, auth, middleware, SignalR)
  -> SOS.BLL (service, policy, DTO, validator)
  -> SOS.DAL (EF Core entity/repository, PostgreSQL, external services)
  -> Database / Redis / FCM / storage
```

- `SOS.API` đăng ký controller, SignalR, JWT và BLL tại `Backend/SOS.API/Extensions/ServiceCollectionExtensions.cs:19-83`.
- JWT kiểm tra claim `sub`/`NameIdentifier`, `login_type` và active session tại `Backend/SOS.API/Extensions/ServiceCollectionExtensions.cs:54-113`.
- BLL đăng ký `CredibilityAccessPolicy`, `CredibilityAccessService`, notification và worker tại `Backend/SOS.BLL/Extensions/ServiceCollectionExtensions.cs:73-104`.
- DAL đăng ký repository tại `Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs:174-218`.

Vị trí tích hợp đúng cho feature mới:

1. Controller chỉ xác thực actor, nhận idempotency/concurrency token và gọi BLL.
2. `CredibilityAccessService` là facade duy nhất để resolve rule, kiểm tra account/score, reserve quota và trả decision.
3. DAL chịu trách nhiệm query rule version, counter/event và locking atomic.
4. Domain service của từng feature chịu trách nhiệm chuyển decision `REVIEW` thành trạng thái pending thích hợp; không nên nhét logic aggregate-specific vào policy engine.

### 2.2 Web và Mobile

- Web theo luồng page → service → feature API → `apiClient`; có staff sidebar và các trang quản lý penalty/violation nhưng chưa có trang access-rule. Sidebar chỉ hiện chức năng quản trị tương ứng cho Administrator tại `SOS.Web/components/layout/staff-sidebar.html:10-11` và `SOS.Web/js/components/sidebar.js:15`.
- Mobile dùng Flutter/Provider/repository/remote-local; restriction phải được enforce ở server. Client chỉ nên dùng endpoint access-status để ẩn/disable UI và hiển thị lý do, không được coi đó là security boundary.

## 3. User, Staff, role và authorization

### 3.1 Mô hình actor

`AppUser` và `Staff` là hai aggregate độc lập, không có quan hệ kế thừa hoặc FK giữa hai bảng:

| Actor | PK | Phân loại/quyền | Bằng chứng |
|---|---|---|---|
| App user | UUID `app_user_id` | `UserType`: Customer hoặc Supporter; có `CredibilityScore`, status và suspension | `Backend/SOS.DAL/Entities/AppUser.cs:7-71`; mapping `Backend/SOS.DAL/SosDbContext.cs:205-304` |
| Staff | UUID `staff_id` | `Position`: Administrator, Dispatcher, MapModerator; có status | `Backend/SOS.DAL/Entities/Staff.cs:6-38`; mapping `Backend/SOS.DAL/SosDbContext.cs:1653-1715` |

Không tìm thấy bảng `role`, `permission` hay bảng join user-role. Authorization dùng role claim và `[Authorize(Roles = "...")]`. Vì vậy FK `updated_by_staff_id` của access rule có thể tham chiếu trực tiếp `staff.staff_id`, nhưng service vẫn phải kiểm tra `Position == Administrator` và `Status == active`.

### 3.2 Phạm vi policy

Credibility hiện chỉ thuộc `AppUser`. Không nên áp restriction theo credibility cho Staff trừ khi nghiệp vụ bổ sung một thước đo riêng. Staff authorization phải tiếp tục dựa trên position/status. Endpoint Administrator xem quyền của một user đã có trong `Backend/SOS.API/Controllers/CredibilityController.cs`.

**Khuyến nghị quyền quản trị rule:** chỉ Administrator được create/update/activate/deactivate rule. Dispatcher và MapModerator chỉ thực hiện review theo phạm vi nghiệp vụ. Cách phân quyền này nhất quán với endpoint cập nhật credibility và các catalog penalty/violation hiện có.

## 4. Credibility, violation, penalty và suspension

### 4.1 Score và level

- `app_user.credibility_score` là điểm hiện tại; DB có CHECK 0–100 tại `Backend/SOS.DAL/SosDbContext.cs:205-304`.
- Level tập trung tại `Backend/SOS.BLL/Policies/Credibility/CredibilityLevels.cs:3-36`:

| Level | Score |
|---|---:|
| Excellent | 90–100 |
| Good | 80–89 |
| Warning | 50–79 |
| Restricted | 20–49 |
| Critical | 0–19 |

- `credibility_history` lưu delta, balance sau thay đổi, rule/violation, reason và unique idempotency key: `Backend/SOS.DAL/Entities/CredibilityHistory.cs:6-32`, mapping `Backend/SOS.DAL/SosDbContext.cs:539-575`.
- Khi score đổi level, `CredibilityLevelChangeService` phát thông báo tại `Backend/SOS.BLL/Services/Implementations/CredibilityLevelChangeService.cs:9-56`.

### 4.2 Cập nhật và khôi phục điểm

- Administrator cập nhật thủ công qua `CredibilityService.UpdateCredibilityPointAsync`: `Backend/SOS.BLL/Services/Implementations/CredibilityService.cs:152-236`.
- Repository clamp score về 0–100 và tạo history: `Backend/SOS.DAL/Repositories/Implementations/CredibilityRepository.cs:273-346`.
- Restore request chỉ khôi phục deduction hợp lệ, dùng conditional state transition và transaction: `CredibilityService.cs:239-...`, `CredibilityRepository.cs:191-270`.
- Enforcement penalty lock user, cập nhật điểm, support point, suspension và revoke device/session tại `Backend/SOS.BLL/Services/Implementations/PenaltyApplication.cs:8-138`.

Rủi ro concurrency: đường cập nhật credibility thủ công đọc user trước transaction/không thể hiện `FOR UPDATE` hoặc row-version. Unique idempotency bảo vệ retry trùng key nhưng không ngăn lost update giữa hai request khác key. Nên đưa lock/conditional update vào cùng transaction.

### 4.3 Policy hiện tại

`CredibilityFeatureCodes.cs:3-136` định nghĩa feature code. `CredibilityAccessPolicy.cs:6-183` hard-code hành vi:

- score ≥ 50: allow toàn bộ feature áp dụng;
- score < 50: block comment, checkpoint, dangerous route, register supporter, ready và accept rescue;
- report: Restricted dùng rate limit; Critical yêu cầu review nhưng vẫn cho gửi;
- public evidence: dưới 50 yêu cầu review; Critical không được update;
- safety circle: Critical chỉ đọc;
- inactive/suspended override mọi rule.

`CredibilityAccessService.cs:10-105` đọc điểm hiện tại từ repository mỗi lần kiểm tra và áp policy. Vì vậy sau khi điểm phục hồi, quyền tự phục hồi ngay theo score, **trừ trường hợp account vẫn bị đánh dấu suspended/inactive**.

Có một inconsistency trong catalog: `PublicEvidenceCreate/Update` có trong `All` và policy nhưng không nằm trong danh sách `RestrictionAware` trả về cho user (`CredibilityFeatureCodes.cs:69-87`). Test hiện còn xác nhận chúng không xuất hiện (`CredibilityAccessServiceTests.cs:131-153`). UI vì thế không thể biết trước restriction Public Evidence qua access-status.

### 4.4 Suspension

- Penalty đặt `SuspensionIsPermanent`, `SuspendedUntil`, status và revoke active devices: `PenaltyApplication.cs:103-135`.
- Access service coi suspended khi permanent, `SuspendedUntil > now`, **hoặc status vẫn là `suspended`**: `CredibilityAccessService.cs:102-105`.
- JWT validation kiểm tra active session, nên revoke có hiệu lực với token hiện tại.

Không tìm thấy job rõ ràng tự chuyển `app_user.status` từ `suspended` về `active` sau khi `SuspendedUntil` hết hạn. Nếu status không được reset bởi một luồng khác, tài khoản vẫn bị deny vô thời hạn. Cần chốt một invariant duy nhất: hoặc status được job chuyển lại active, hoặc access/auth tính suspension hữu hạn chỉ từ `SuspendedUntil`.

### 4.5 Lỗi GENERAL penalty với Customer

`ViolationEnforcementRepository.cs:97-117` cho phép actor `GENERAL` là mọi `AppUser`. Tuy nhiên `PenaltyApplication.cs:17-18` ném lỗi nếu penalty có support-point deduction mà actor không phải Supporter. Migration `Database/20261112_rebalance_supporter_point_penalties.sql:99-110` lại cấu hình một số penalty `GENERAL` có support deduction và chú thích chỉ trừ support point khi actor thực sự là Supporter.

Hậu quả: với Customer, transaction có thể thất bại toàn bộ, bỏ luôn credibility deduction/suspension. Hành vi đúng nên là:

- luôn áp dụng thành phần credibility/suspension phù hợp cho Customer;
- chỉ áp support-point component khi actor là Supporter;
- validate cấu hình để penalty scope và component không mâu thuẫn;
- thêm test Customer + GENERAL + mixed penalty.

## 5. Ma trận API/chức năng cần restriction

### 5.1 Tổng hợp

| Chức năng | API/entry point | Enforcement hiện tại | Review/quota | Trạng thái |
|---|---|---|---|---|
| Create Comment | `POST /api/comments` | Controller gọi `COMMENT_CREATE` | Redis quota + AI moderation | **Implemented**, nhưng hard-code |
| Update Comment | Không có | Không có | Không có | **Missing** |
| Delete Comment | `DELETE /api/comments/{id}` | Ownership/moderator; không credibility check | Soft delete | **Partial** |
| Create/Update/Delete Checkpoint | `/api/Map/checkpoints...` | `CHECKPOINT_WRITE` cho user | Public pending/change request; private trực tiếp | **Implemented**, hard-code |
| Create/Update/Delete Dangerous Route | `/api/Map/dangerous-routes...` | `DANGEROUS_ROUTE_WRITE` | Public pending/change request; private trực tiếp | **Implemented**, hard-code |
| Create Report | `POST /api/Report`, `/submit` | `REPORT_CREATE` | Restricted quota; reports pending | **Partial**: quota không atomic/generic |
| Publish Public Evidence | Không có public-publish aggregate | Policy code có nhưng runtime không gọi | Không có workflow | **Missing** |
| Update/Delete Public Evidence | Chỉ có private evidence CRUD | Không gọi credibility policy | Không có public review | **Missing** |
| Register Supporter | `POST /api/supporter-registrations` | `SUPPORTER_REGISTER` | Dispatcher review | **Implemented**, hard-code |
| Ready/availability | `PUT /api/profile/support-availability` | Check khi bật ready | Không cần review | **Implemented**, hard-code |
| Accept Rescue | `POST /api/Rescue/{sosRequestId}/accept`; assignment respond | Check trong service | Transaction/eligibility checks | **Implemented**, hard-code |

### 5.2 Comment

- Create được bảo vệ tại `Backend/SOS.API/Controllers/CommentsController.cs:68-87`.
- `CommentService.cs:91-210` có duplicate detection, reservation/rate limit bằng Redis và Gemini moderation; chỉ nội dung được phép mới publish.
- Delete kiểm tra owner hoặc MapModerator, yêu cầu moderator reason và soft-delete tại `CommentService.cs:309-350`.
- Không có update endpoint/service.

Khoảng trống so với rule động: quota comment là limiter riêng, không lấy `max_usage/window_minutes` từ access rule. Nếu yêu cầu restriction áp cả delete hoặc future update, cần feature code riêng (`COMMENT_UPDATE`, `COMMENT_DELETE`) hoặc định nghĩa rõ `COMMENT_WRITE` bao phủ ba operation.

### 5.3 Checkpoint và Dangerous Route

`MapController` đã gọi credibility policy cho user create/update/delete checkpoint (`Backend/SOS.API/Controllers/MapController.cs:313-358`, `462-518`, `561-581`) và dangerous route (`653-665`, `745-761`, `849-863`).

`MapService` tạo private contribution ở trạng thái approved, public contribution ở pending (`Backend/SOS.BLL/Services/Implementations/MapService.cs:423-426`, `935-937`). Public query chỉ trả approved/public/unexpired. Update/delete public dùng change request; implementation tái sử dụng bảng `report` và proposed JSON thay vì aggregate change-request chuyên biệt (`Backend/SOS.DAL/Repositories/Implementations/CheckpointRepository.cs:160-...`). MapModerator có endpoint list/review.

Đánh giá: workflow REVIEW thực tế đã có cho map, nhưng policy engine chỉ trả allow/deny và chưa điều khiển linh hoạt “level X phải review”. Khi DB rule có `REVIEW`, service phải buộc public/private contribution tương ứng vào pending mà không bypass bằng nhánh private auto-approved.

### 5.4 Report

- User submit qua `ReportController.cs:59-126`.
- `ReportService.cs:237-345` kiểm tra actor, ownership/target rồi enforce credibility.
- `ReportService.cs:410-450` cho serious SOS/critical severity bypass quota; Restricted giới hạn theo cửa sổ 1 giờ; Critical trả require-review và dùng giới hạn chuẩn theo phút.
- Admin/Dispatcher/MapModerator review theo loại target; transition pending → reviewing → valid/invalid tại `ReportService.cs:166-182`.

Khoảng trống: quy trình “count rồi insert” không chứng minh được atomic trong cùng lock, nên hai request đồng thời có thể cùng thấy dưới hạn mức. Đây cũng không phải counter dùng chung. Critical `RequireReview` không tạo khác biệt đáng kể vì report vốn mặc định pending; cần ghi rõ semantics trong rule để tránh “review” chỉ là nhãn.

### 5.5 Public Evidence

Entity `Evidence` chỉ có owner, SOS, version, title/description và deleted/hidden timestamp; không có public visibility, moderation status hoặc reviewer (`Backend/SOS.DAL/Entities/Evidence.cs:6-34`). API hiện tại là evidence riêng tư có PIN/owner validation và versioning:

- create/update/delete tại `EvidenceController.cs:285-347`;
- owner claim phải trùng requested user tại `EvidenceController.cs:349-354`;
- service có owner scope, version, limiter và soft-delete tại `EvidenceService.cs:210-269`.

Không tìm thấy lời gọi `PublicEvidenceCreate`/`PublicEvidenceUpdate` ngoài policy/tests. Do đó “Publish/Update/Delete Public Evidence” là **Missing**, không nên coi private SOS evidence hiện tại là đã đáp ứng. Cần quyết định rõ liệu public evidence là projection của Evidence, một trạng thái visibility mới, hay aggregate riêng; đồng thời bổ sung moderation, consent/privacy và redaction trước khi expose công khai.

### 5.6 Register Supporter, Ready và Accept Rescue

- Registration: Customer submit tại `SupporterRegistrationController.cs:24-30`; Dispatcher approve/reject tại `:36-56`. Service enforce khi submit và recheck khi approve (`SupporterRegistrationService.cs:37-46`, `90-105`), tránh approve một applicant vừa tụt điểm.
- Ready: Supporter gọi `ProfileController.cs:47-55`; service chỉ enforce khi chuyển sang available và tiếp tục kiểm tra user/supporter active (`ProfileService.cs:61-92`). Việc tắt ready luôn cho phép là hợp lý.
- Accept rescue: `RescueController.cs:59-72`; enforcement đặt trong core service (`RescueService.cs:220-225`), nên cả accept trực tiếp và assignment response không dễ bypass. Các eligibility/status/concurrency check còn lại nằm trong cùng luồng accept.

## 6. Moderation workflow

| Aggregate | Trạng thái/flow hiện có | Moderator | Nhận xét |
|---|---|---|---|
| Comment | AI quyết định publish/hidden; report comment đi workflow report | Admin cho report comment | Không có queue manual review cho comment create theo credibility. |
| Checkpoint | private approved; public pending; update/delete public thành change request | MapModerator | Có thể tái dùng cho `REVIEW`, cần bỏ private auto-approve khi rule yêu cầu. |
| Dangerous route | tương tự checkpoint | MapModerator | Có nền tảng tốt. |
| Report | pending → reviewing → valid/invalid | Admin/Dispatcher/MapModerator theo target | Có optimistic transition ở repository, phù hợp để mở rộng. |
| Evidence | version/hidden/deleted, không có moderation workflow | Không có | Không đáp ứng Public Evidence. |
| Supporter registration | pending → approved/rejected | Dispatcher | Credibility được recheck tại approve. |

Không nên xây một bảng moderation duy nhất thay thế toàn bộ domain state. Policy engine nên trả decision chuẩn hóa; từng domain service tạo pending entity/change request phù hợp. Cần một work-item projection chung nếu UI muốn một inbox moderation thống nhất.

Các yêu cầu bắt buộc cho REVIEW/LIMIT_REVIEW:

- response phải nói rõ `accepted_for_review`, không trả success như đã publish;
- nội dung pending không xuất hiện trong public query;
- moderator action có reason, actor, timestamp, expected version;
- rule version dùng lúc submit được lưu cùng item để audit;
- nếu rule đổi trong lúc pending, quy định rõ dùng snapshot cũ hay re-evaluate; khuyến nghị dùng snapshot lúc submit và vẫn kiểm tra safety/account state khi approve.

## 7. Notification và broadcast khi rule thay đổi

### 7.1 Năng lực hiện có

- `Notification` hỗ trợ creator user/staff, type, target, audience, scope, schedule, processing/retry và lifecycle: `Backend/SOS.DAL/Entities/Notification.cs:6-56`.
- `NotificationRecipient` lưu từng user/staff, delivery/read/hidden/error; mapping có unique theo notification + recipient: `Backend/SOS.DAL/SosDbContext.cs:1030-1125`.
- API inbox/read và managed notification dành cho Administrator/Dispatcher: `Backend/SOS.API/Controllers/NotificationController.cs:10-163`.
- Service tạo snapshot recipient, persist trước rồi phát SignalR và FCM: `NotificationService.cs:187-220`, `1485-1548`.
- SignalR dùng group riêng user/staff: `NotificationRealtimePublisher.cs:8-33`.
- Worker schedule chạy định kỳ, repository claim bằng PostgreSQL `FOR UPDATE SKIP LOCKED`: `ScheduledNotificationWorker.cs:8-33`, `NotificationRepository.cs:268-327`.
- Resolve audience có thể chọn active Customer, Supporter và Staff; creator bị loại khỏi recipients (`NotificationRepository.cs:226-265`).

Offline user vẫn đọc notification từ DB inbox khi quay lại. Staff có inbox/SignalR; FCM hiện thiên về app user vì push-token endpoint là user-only.

### 7.2 Khả năng tái sử dụng và khoảng trống

Hạ tầng đủ tốt để tái sử dụng cho broadcast “credibility access policy changed”. Constant `credibility_access_changed` đã có trong `NotificationConstants.cs:30`. Tuy nhiên chưa có policy-save event nên chưa có broadcast tự động.

Điểm cần bổ sung:

- transaction lưu rule + audit + outbox event trong một commit;
- worker consume event, resolve affected audience và tạo notification;
- payload chỉ chứa tóm tắt an toàn: feature, level bị ảnh hưởng, effective time, link xem quyền; không phát dữ liệu nhạy cảm;
- dedupe theo policy version/event id;
- nếu “toàn bộ User và Staff” phải bao gồm chính Administrator cập nhật, cần bỏ quy tắc exclude creator riêng cho loại broadcast này;
- retry các recipient delivery thất bại. Luồng immediate hiện persist recipient nhưng không thể hiện background retry tổng quát cho failed recipient.

`NotificationService` có bắt `DbUpdateConcurrencyException` khi sửa scheduled notification (`:290-321`), nhưng entity không thể hiện concurrency token/row-version, nên thực tế dễ thành last-write-wins. Đây là cảnh báo trực tiếp cho thiết kế access-rule: phải có token thật, không chỉ catch exception.

## 8. Admin UI/API, audit trail và concurrency

### 8.1 Hiện trạng

- Có trang/API quản lý violation behavior và penalty.
- Không tìm thấy menu, page, controller, service hay repository “Manage Credibility Access Rules”.
- `credibility_management.html` là trang profile/xem credibility, không phải policy administration.
- `SystemActivityLog` lưu actor user/staff, action, entity, result, request id, IP và metadata JSON (`SystemActivityLog.cs:7-33`, mapping `SosDbContext.cs:1812-1855`).
- Middleware audit hiện chỉ bao phủ mutation trong SOS/Rescue/Comments/Map (`SystemActivityMiddleware.cs:6-51`), nên một controller policy mới sẽ không tự được audit nếu không mở rộng.
- System log endpoint chỉ dành cho Administrator (`SystemLogController.cs:7-15`).

### 8.2 API đề xuất

Không phải implementation, nhưng contract nên theo dạng:

- `GET /api/admin/credibility-access-rules?featureCode=&level=&active=`
- `GET /api/admin/credibility-access-rules/{id}`
- `POST /api/admin/credibility-access-rules`
- `PUT /api/admin/credibility-access-rules/{id}` với `If-Match`/version
- `POST /api/admin/credibility-access-rules/{id}/activate|deactivate`
- `GET /api/admin/credibility-access-rules/{id}/history`
- `POST /api/admin/credibility-access-rules/preview` để Administrator thấy decision/audience trước khi publish.

Không nên hard-delete rule từng được dùng. Deactivate hoặc tạo version mới sẽ bảo toàn audit.

### 8.3 Audit bắt buộc

Mỗi mutation cần lưu:

- rule id/version, old JSON, new JSON;
- Administrator id;
- timestamp UTC, request/correlation id, reason;
- effective time;
- kết quả và event/broadcast id.

Activity log chung có thể được mở rộng, nhưng một bảng history chuyên biệt dễ query và khôi phục hơn. Payload API và log không được chứa token, PIN, evidence private hoặc secret.

### 8.4 Optimistic concurrency

Rule update cần `version bigint` tăng dần hoặc PostgreSQL `xmin`/concurrency token. Client gửi expected version; update dùng `WHERE id = ... AND version = ...`; 0 row phải trả HTTP 409 kèm bản mới nhất. Cache invalidation và notification chỉ chạy sau commit thành công.

## 9. Đánh giá hai bảng dữ liệu đề xuất

### 9.1 `credibility_access_rule`

DB hiện đã có bảng gần tên là `credibility_restriction_rule`:

- entity: `Backend/SOS.DAL/Entities/CredibilityRestrictionRule.cs:6-26`;
- mapping: `Backend/SOS.DAL/SosDbContext.cs:600-630`;
- DDL: `Backend/Database/production_migration.sql:566-577`.

Bảng này có score range, `action_code`, active và `updated_by_staff_id`, nhưng **không có feature code, access type, quota window, effective time hay version**. Search không thấy repository/service/controller nào sử dụng nó. Vì vậy trạng thái là **schema artifact chưa được nối runtime**, không phải implementation của dynamic access rule.

Không nên tạo thêm bảng mới trùng nghĩa mà không có quyết định migration. Hai hướng khả thi:

1. đổi/extend `credibility_restriction_rule` thành schema mới và migrate dữ liệu; hoặc
2. tạo `credibility_access_rule` mới, deprecate bảng cũ có kế hoạch rõ ràng.

Schema logic tối thiểu đề xuất:

| Cột | Ghi chú |
|---|---|
| `rule_id uuid PK` | Đồng nhất UUID hiện tại. |
| `credibility_level` hoặc `min_score/max_score` | Chọn một source of truth; nếu dùng cả hai phải có constraint nhất quán. |
| `feature_code` | FK tới catalog hoặc CHECK/validated catalog; không nhận typo. |
| `access_type` | CHECK `ALLOW`, `LIMIT`, `REVIEW`, `BLOCK`; nếu cần đồng thời quota+review, thêm `LIMIT_REVIEW` hoặc hai dimension riêng. |
| `max_usage`, `window_minutes` | Cùng null hoặc cùng có giá trị; > 0; chỉ hợp lệ với LIMIT/LIMIT_REVIEW. |
| `is_active` | Không hard-delete. |
| `effective_from`, `effective_to` | Hỗ trợ publish có lịch và rollback. |
| `version` | Optimistic concurrency/cache version. |
| `created_by_staff_id`, `updated_by_staff_id` | FK `staff.staff_id`; service kiểm tra Administrator. |
| `created_at`, `updated_at` | UTC. |

Constraint/index:

- không cho score range overlap cho cùng feature trong cùng effective interval, hoặc unique `(feature_code, credibility_level, active_version)`;
- index active lookup `(feature_code, is_active, effective_from, effective_to)`;
- CHECK score 0–100, `min_score <= max_score`;
- FK staff nên `ON DELETE RESTRICT`/`NO ACTION` để giữ audit.

Nếu feature/level cố định và số rule nhỏ, cache toàn bộ active policy theo version. Khi cache miss hoặc version đổi, load snapshot mới; fail-closed/fail-open phải được quy định theo feature. Với emergency-critical feature như SOS trigger, nên có immutable safety floor không thể bị Administrator block nhầm.

### 9.2 `feature_usage_counter`

Không tìm thấy bảng tương đương. Comment có Redis limiter; report query lịch sử trực tiếp. Một row counter đơn thuần chỉ phù hợp **fixed/tumbling window**, không biểu diễn chính xác rolling 60 phút/24 giờ.

Nếu dùng fixed window, schema tối thiểu:

| Cột | Ghi chú |
|---|---|
| `user_id uuid FK app_user` | Actor bị quota. |
| `feature_code` | Cùng catalog với rule. |
| `window_start`, `window_end` | UTC, boundary rõ ràng. |
| `usage_count` | CHECK ≥ 0. |
| `rule_version` | Giải thích counter được tính theo rule nào. |
| `updated_at` | Quan sát/cleanup. |

Unique `(user_id, feature_code, window_start, window_end)` và index cleanup theo `window_end` là bắt buộc. Increment dùng atomic UPSERT có điều kiện `usage_count < max_usage`; không được `SELECT count` rồi `UPDATE` rời rạc.

Nếu yêu cầu rolling window chính xác, khuyến nghị một trong hai:

- append-only `feature_usage_event(user_id, feature_code, occurred_at, idempotency_key, rule_version)` + index; trong transaction lấy PostgreSQL advisory lock theo user/feature, count event trong window rồi insert;
- Redis sorted set + Lua script atomic reserve/cleanup/count, kèm durable event/audit nếu quota có giá trị nghiệp vụ quan trọng.

### 9.3 Idempotency và concurrent request

Client retry không được tốn quota lần hai. Mỗi mutation bị LIMIT cần `Idempotency-Key`; DB/Redis lưu key theo `(user, feature, key)` và trả lại kết quả ban đầu. Quy trình đúng:

1. resolve policy snapshot/version;
2. acquire lock/reserve quota atomic;
3. nếu key đã tồn tại, trả outcome cũ;
4. thực hiện domain mutation trong transaction phù hợp;
5. commit usage/domain outcome hoặc release reservation khi thất bại có kiểm soát.

Cần định nghĩa quota được tiêu thụ khi request “attempted”, “accepted for review” hay “published”. Khuyến nghị tính khi domain request được chấp nhận/persist, kể cả pending review; validation/auth failure không tính.

## 10. Tương thích migration và data access

Project dùng PostgreSQL/Npgsql và các file SQL migration thủ công trong `Backend/Database`; không thấy EF Migrations được dùng làm nguồn migration chính. `SosDbContext` có đặc trưng database-first/scaffolded. Do đó khi triển khai sau audit:

- viết migration SQL forward-only theo convention hiện có;
- cập nhật entity + DbContext mapping đồng bộ;
- seed rule phải idempotent và có rollback/compatibility plan;
- deploy theo thứ tự expand → backfill/seed → code đọc rule → UI write rule → retire hard-code;
- trong giai đoạn chuyển tiếp, policy provider nên có feature flag và so sánh shadow decision giữa hard-code với DB rule trước khi cutover.

Không nên xóa policy hard-code ngay. Giữ một immutable emergency baseline và fallback snapshot last-known-good để lỗi DB/cache không vô tình khóa SOS hoặc mở chức năng nhạy cảm.

## 11. Testing hiện có và kết quả chạy

### 11.1 Bộ test liên quan

Project dùng MSTest + Moq. Đã có test cho:

- boundary và decision của hard-coded policy: `Backend/SOS.Tests/Policies/CredibilityAccessPolicyTests.cs:12-159`;
- access service đọc score mới mỗi lần, suspension, actor applicability: `Backend/SOS.Tests/Services/CredibilityAccessServiceTests.cs:14-190`;
- credibility service/history/level-change;
- violation enforcement và penalty;
- report, map, notification;
- controller authorization và architecture boundaries.

Các test hiện còn “đóng đinh” behavior thiếu Public Evidence khỏi status response (`CredibilityAccessServiceTests.cs:131-153`), nên phải sửa khi catalog được hoàn thiện.

### 11.2 Kết quả chạy audit

Lệnh read-only/build-test đã chạy:

```text
dotnet test Backend\SOS.Tests\SOS.Tests.csproj --no-restore --nologo
```

Kết quả: **1,079 total; 1,046 passed; 30 skipped; 3 failed; ~47 giây**.

Ba lỗi hiện hữu:

1. `SupporterCandidateQueryTests.CandidatesExcludePendingAndOngoingAssignmentsInDatabaseQuery` — assertion kỳ vọng substring/order SQL.
2. `LayerDependencyTests.ViolationBehaviorController_SeparatesViewerAndAdministratorRoles` — actual viewer roles có Dispatcher/MapModerator ngoài expectation.
3. `LayerDependencyTests.PenaltyController_SeparatesViewerAndAdministratorRoles` — cùng dạng mismatch role expectation.

30 test bị skip chủ yếu là integration cần DB/Redis/config môi trường. Vì vậy kết quả không chứng minh transaction/locking ngoài đời thực.

### 11.3 Test bắt buộc cần bổ sung

- matrix mọi feature × level × account state × actor type;
- DB rule validation, overlapping range, unknown feature, invalid LIMIT window;
- cache version/invalidation và last-known-good fallback;
- optimistic concurrency: hai Administrator update cùng version, đúng một thành công;
- atomic quota với nhiều request song song; boundary và clock skew;
- retry cùng idempotency key không tăng counter;
- REVIEW/LIMIT_REVIEW tạo pending và không public trước approve;
- rule đổi trong khi item pending;
- policy mutation + audit + outbox atomic; notification dedupe/retry/offline inbox;
- Public Evidence privacy/moderation/ownership;
- Customer + `GENERAL` mixed penalty vẫn nhận credibility/suspension và bỏ qua support deduction;
- suspension hữu hạn tự hết hạn đúng invariant;
- security test chứng minh client bỏ qua UI vẫn bị server chặn.

## 12. Security, safety và vận hành

- Server-side enforcement là bắt buộc ở BLL ngay trước mutation; endpoint “check access” chỉ phục vụ UX.
- Emergency floor: SOS trigger, xem map an toàn và các thao tác cứu hộ đang hoạt động không nên bị admin rule block ngoài ý muốn. Policy hiện có nhóm always-available; nên mã hóa bằng invariant/test, không chỉ seed data.
- Rule mutation cần step-up auth/MFA nếu hệ thống hỗ trợ, rate limit admin endpoint và alert khi thay đổi diện rộng.
- Không cache decision theo user quá lâu; score/suspension thay đổi phải có hiệu lực nhanh. Cache policy snapshot, không cache quyền cuối cùng lâu dài.
- Dùng UTC cho window/effective time; clock server là nguồn tin cậy.
- Có metrics theo feature/decision/rule version: allow, block, quota exceeded, pending review, cache age, notification failure; không gắn PII vào metric label.
- Có kill switch/rollback về last-known-good policy và preview tác động audience trước publish.

## 13. Danh sách file dự kiến thay đổi khi triển khai

Đây chỉ là impact analysis; audit này **không sửa các file dưới đây**.

### Backend — dự kiến

- `Backend/SOS.DAL/Entities/` — access rule, usage event/counter, policy history/outbox; hoặc mở rộng entity restriction hiện có.
- `Backend/SOS.DAL/SosDbContext.cs` — mapping, constraint, concurrency token, index/FK.
- `Backend/SOS.DAL/Repositories/Interfaces/` và `Implementations/` — rule snapshot, atomic quota, audit/outbox.
- `Backend/SOS.BLL/Policies/Credibility/CredibilityAccessPolicy.cs` — chuyển từ hard-code sang evaluator nhận snapshot, giữ safety invariant.
- `Backend/SOS.BLL/Policies/Credibility/CredibilityFeatureCodes.cs` — hoàn thiện catalog/operation codes/Public Evidence.
- `Backend/SOS.BLL/Services/Implementations/CredibilityAccessService.cs` — resolve rule, reserve quota, version/cache.
- Domain services của Comments, Map, Report, Evidence, SupporterRegistration, Profile, Rescue — consume decision thống nhất và REVIEW semantics.
- Controller/DTO/validator mới cho Administrator rule management.
- Notification service/worker hoặc outbox worker — rule-change broadcast.
- `Backend/SOS.API/Middleware/SystemActivityMiddleware.cs` — audit scope nếu vẫn dùng log chung.
- `Backend/SOS.BLL/Extensions/ServiceCollectionExtensions.cs` và `Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs` — DI.
- `Backend/Database/*.sql` — migration/seed idempotent.
- `Backend/SOS.Tests/` — unit, concurrency và integration tests nêu trên.

### Web/Mobile — dự kiến

- Staff sidebar/router và trang Administrator quản lý rule, preview, history, conflict handling.
- User profile/access-status display để hiện quyền, quota còn lại, lý do và effective time.
- Feature UI xử lý 403 restriction, 409 concurrency, 429 quota và 202 pending review nhất quán.
- Public Evidence UI chỉ sau khi domain/publication/privacy model được quyết định.

## 14. Lộ trình khuyến nghị

### P0 — sửa invariant/rủi ro hiện hữu

1. Sửa mixed `GENERAL` penalty đối với Customer và thêm regression test.
2. Chốt cơ chế hết hạn suspension; tránh status `suspended` khóa vĩnh viễn ngoài ý muốn.
3. Chốt semantics Public Evidence và REVIEW/LIMIT_REVIEW trước khi thiết kế schema.
4. Xác nhận/fix ba test fail hiện hữu để có baseline xanh.

### P1 — nền tảng policy động

1. Quyết định migrate bảng `credibility_restriction_rule` hay tạo bảng mới; tránh hai source of truth.
2. Tạo rule version/history/concurrency và seed tương đương policy hard-code.
3. Tạo DB policy provider + cache snapshot/version; chạy shadow comparison.
4. Chuyển `CredibilityAccessService` thành enforcement facade duy nhất.

### P2 — quota và moderation

1. Chọn fixed hay exact rolling window.
2. Xây atomic reservation + idempotency và tích hợp comment/report trước.
3. Nối REVIEW vào map/report; xây Public Evidence workflow sau khi privacy model được duyệt.
4. Chuẩn hóa HTTP response/error contract và client UX.

### P3 — quản trị, audit, broadcast

1. API/UI Administrator với preview và optimistic concurrency.
2. Policy history + transactional outbox.
3. Broadcast tới audience bị ảnh hưởng qua notification hiện có; retry/dedupe.
4. Metrics, alert, rollback last-known-good và integration/load/security tests.

## 15. Kết luận cuối

Hệ thống **không bắt đầu từ số 0**: điểm, level, penalty, history, suspension, notification, moderation và nhiều enforcement point đã có chất lượng khá tốt. Khoảng cách chính không phải “thêm vài `if` theo điểm”, mà là biến policy hard-code thành một **control plane có version, audit, concurrency, quota atomic và workflow review rõ ràng**.

Điểm quyết định trước khi code:

1. `credibility_restriction_rule` hiện tại sẽ được migrate hay thay thế;
2. LIMIT dùng fixed hay exact rolling window;
3. `REVIEW` và `LIMIT_REVIEW` là một enum kết hợp hay hai dimension độc lập;
4. Public Evidence là mở rộng của Evidence hiện tại hay aggregate riêng;
5. safety floor nào Administrator tuyệt đối không được block.

Sau khi năm quyết định này được chốt, lộ trình P0→P3 ở trên có thể triển khai tăng dần mà không phá các luồng đang vận hành.
