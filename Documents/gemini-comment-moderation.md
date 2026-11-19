# Kiểm duyệt bình luận bằng Gemini

## Luồng xử lý

`POST /api/comments` giữ nguyên route, quyền Customer/Supporter và request hiện tại.
`CommentService` kiểm tra nội dung, đối tượng approved, parent, trùng lặp và rate limit;
sau đó gọi `ICommentModerationClient`. Adapter DAL gửi nội dung và tên/mô tả đối tượng
tới Gemini bằng HttpClientFactory, kèm system instruction và JSON schema cho đúng bảy
nhóm vi phạm. Không gửi ID người dùng, hồ sơ, tọa độ, email tài khoản hoặc số điện thoại
từ hồ sơ. Email, số điện thoại, JWT và credential dạng phổ biến nằm trong văn bản được
che trước khi gửi; đây không phải bộ nhận diện mọi dạng dữ liệu cá nhân.

Backend kiểm tra lại trường bắt buộc, kiểu dữ liệu, nhãn, confidence trong [0,1], lý do,
trường thừa/trùng, finishReason và tính nhất quán giữa action/flags. ALLOW phải không có
nhãn; HIDE phải có nhãn. Comment và AiAnalysisResult được thêm trong cùng SaveChanges
(transaction EF Core). Không mở transaction trong lúc chờ Gemini.

- ALLOW → `published` (Visible theo contract hiện có).
- HIDE → `hidden`; vẫn giữ trong PostgreSQL, không phát CommentCreated công khai.
- Xóa mềm hiện có → `deleted`; không thay đổi cơ chế xóa/kiểm duyệt trước đây.
- List công khai và tìm comment công khai chỉ lấy `published`.

Response tạo comment bổ sung `status: published|hidden`. Web/Mobile đọc status để báo
comment bị ẩn và không chèn nó vào danh sách công khai. Nội dung lỗi provider và API key
không được trả cho client; log chỉ ghi loại lỗi an toàn.

Nội dung trống/trắng hoặc dài quá 1000 ký tự trả HTTP 400 `INVALID_INPUT`, không gọi AI.
Gemini lỗi, timeout, thiếu cấu hình hoặc kết quả không hợp lệ trả HTTP 503
`COMMENT_MODERATION_UNAVAILABLE`, `Retry-After: 5`. Không ghi comment/analysis và giải
phóng reservation Redis để người dùng gửi lại. Schema có `pending` nhưng chưa có luồng
xử lý hàng đợi kiểm duyệt comment; tính năng này không tạo pending record.
Chống trùng hiện có cũng xét comment hidden trong cửa sổ duplicate; không thêm cơ chế
idempotency mới cho trường hợp client mất kết nối sau khi database đã commit.

## Cấu hình backend

Thiết lập secret qua biến môi trường hoặc secret manager của môi trường triển khai:

```text
GeminiCommentModeration__ApiKey=<key từ Google AI Studio>
GeminiCommentModeration__Model=gemini-3.5-flash-lite
GeminiCommentModeration__RequestTimeoutSeconds=10
```

Hoặc dùng .NET user secrets cho development từ thư mục SOS.API (nếu dự án chưa có
UserSecretsId, chạy `dotnet user-secrets init` trước). Không ghi key vào appsettings,
Git, Web hoặc Mobile. Không có cờ bypass: thiếu key sẽ trả 503 khi tạo comment;
chức năng khác vẫn khởi động bình thường. Cấu hình kiểm duyệt bản đồ
`GeminiMapModeration` độc lập với cấu hình này.

Endpoint cố định `https://generativelanguage.googleapis.com/v1beta/`, key gửi qua header
`x-goog-api-key` được redact trong HTTP logging. Timeout cho phép 1–60 giây; mặc định
10 giây để có dư thời gian so với timeout 15 giây hiện tại của Web/Mobile. Khi tăng,
cần đồng bộ timeout client/proxy để không làm client hết thời gian trước backend.

Model mặc định được xác minh từ [trang model chính thức của Google](https://ai.google.dev/gemini-api/docs/models/gemini-3.5-flash-lite)
(model ID hợp lệ và hỗ trợ structured outputs). Xem thêm [GenerateContent](https://ai.google.dev/api/generate-content)
và [structured outputs](https://ai.google.dev/gemini-api/docs/structured-output).
Có thể đổi model qua configuration; model thay thế phải hỗ trợ JSON schema.
Khả năng truy cập model/quota/key của deployment cần kiểm tra bằng tài khoản thực.

## Database và kiểm thử

Không cần migration: tái sử dụng `comment.status` và `ai_analysis_result`:
`comment_id`, `analysis_type=content_moderation`, `result_payload` (action, violation_flags,
confidence, reason), `confidence_score`, `model_version`, `created_at` (thời điểm phân tích).
`review_status=unreviewed` giữ nguyên ý nghĩa review của nhân viên, không dùng để biểu diễn action AI.

```powershell
dotnet build Backend/Backend.sln -m:1
dotnet test Backend/Backend.sln --no-build -m:1
```

Unit tests mock HTTP Gemini kiểm tra đủ bảy nhóm, nhiều nhãn, không dấu/tiếng lóng,
schema sai, output bị chặn/cắt ngắn, timeout, cancellation và redaction.
Service tests kiểm tra lỗi không ghi dữ liệu, giải phóng reservation, retry và không
phát realtime cho Hidden. Integration tests chạy API HTTP thật qua BLL/DAL/PostgreSQL
với Gemini mock: đủ ba loại đối tượng, audit, lọc hidden/deleted, 400, 503, retry,
duplicate và rollback khi ghi audit thất bại.

Integration tests dùng `SOS_COMMENT_TEST_DATABASE` trỏ tới localhost database riêng
`sos_comment_test` đã cài PostGIS; có thể dùng lại `SOS_AUTH_TEST_DATABASE` trỏ tới
`sos_auth_test`. Mỗi test tạo/xóa schema `comment_test_<uuid>` độc lập; không dùng DB
production. Không có biến này thì test báo skipped/inconclusive.

Test dùng mock chỉ xác minh tích hợp và chính sách xử lý kết quả, không chứng minh
độ chính xác phân loại thực tế. Trước production cần đánh giá Gemini bằng tập bình
luận tiếng Việt đã ẩn dữ liệu cá nhân, đặc biệt các trường hợp dễ gắn nhầm: nhắc vùng
miền trung tính, thuật lại/lên án bạo lực, phản ánh chính quyền về an toàn, context
thiếu, emoji có nghĩa và prompt injection trong comment.

## Danh sách file thay đổi

File mới:

- `Backend/SOS.DAL/ExternalServices/Gemini/GeminiCommentModerationClient.cs`
- `Backend/SOS.DAL/ExternalServices/Interfaces/ICommentModerationClient.cs`
- `Backend/SOS.DAL/ExternalServices/Models/CommentModerationModels.cs`
- `Backend/SOS.DAL/ExternalServices/Options/GeminiCommentModerationOptions.cs`
- `Backend/SOS.BLL/Exceptions/CommentModerationUnavailableException.cs`
- `Backend/SOS.BLL/Exceptions/InvalidCommentInputException.cs`
- `Backend/SOS.Tests/ExternalServices/GeminiCommentModerationClientTests.cs`
- `Backend/SOS.Tests/Integration/CommentModerationIntegrationTests.cs`
- `SOS.Web/tests/comment-moderation.test.mjs`
- `Documents/gemini-comment-moderation.md`

File chỉnh sửa:

- `.gitignore` (cho phép theo dõi tài liệu cấu hình này)
- `Backend/SOS.API/Controllers/CommentsController.cs`
- `Backend/SOS.API/appsettings.json`
- `Backend/SOS.BLL/DTOs/Comments/CommentContracts.cs`
- `Backend/SOS.BLL/Services/Implementations/CommentService.cs`
- `Backend/SOS.DAL/Extensions/ServiceCollectionExtensions.cs`
- `Backend/SOS.DAL/Repositories/Implementations/CommentRepository.cs`
- `Backend/SOS.DAL/Repositories/Interfaces/ICommentRepository.cs`
- `Backend/SOS.DAL/Repositories/Models/CommentPersistenceModels.cs`
- `Backend/SOS.Tests/Services/CommentRateLimitServiceTests.cs`
- `SOS.Web/js/components/mapComments.js`
- `SOS.Web/tests/comment-rate-limit.test.mjs`
- `SOS.Mobile/lib/models/comment_model.dart`
- `SOS.Mobile/lib/providers/comment_provider.dart`
- `SOS.Mobile/lib/presentation/widgets/map_comment_section.dart`
- `SOS.Mobile/test/providers/comment_provider_rate_limit_test.dart`

Các thay đổi có sẵn khác trong worktree không thuộc tính năng này.

## Kết quả xác minh tại workspace

- Backend build: thành công, 0 warning, 0 error.
- Backend test tổng: 971 passed, 17 failed; 16 lỗi khởi tạo PostgreSQL test tại
  `127.0.0.1:55432` (connection refused), một assertion dùng ThrowsExactly với
  JsonException trong khi parser ném JsonReaderException. Assertion đã đổi sang
  ThrowsAsync để chấp nhận subtype và build lại thành công. Quyền chạy lại test đã
  bị từ chối, nên chưa xác nhận lại bộ test sau chỉnh sửa assertion.
- Web: 3 test transport Node và 11 test Vitest (moderation + report workflow) passed.
  Nhóm comment-report-permissions có lỗi cấu hình local đã tồn tại: Vite không resolve
  `config/runtimeConfig.local.js`. Kiểm tra UI qua trình duyệt HTTP bị từ chối quyền;
  chưa xác minh trực quan/Console/Network trên trang bản đồ thực tế.
- Mobile: flutter analyze báo 109 issues, gồm mock test thiếu
  `SosRepository.markCompletedByServer`; flutter test có 388 passed, 11 failed ở các
  luồng SOS/eKYC/widget khác. Format toàn lib/test phát hiện 18 file chưa đúng format;
  lệnh dùng output=none nên không sửa những file đó. Bốn file Mobile thuộc thay đổi
  này đã được formatter xử lý. Quyền chạy lại riêng test comment bị từ chối.
- Chưa gọi Gemini thật bằng API key: chưa kiểm chứng quota, quyền truy cập model và
  độ chính xác phân loại tiếng Việt thực tế.
