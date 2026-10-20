# Hướng dẫn làm việc trong repository

## Phạm vi và thứ tự ưu tiên

- File này áp dụng cho toàn bộ repository.
- Khi làm việc trong `Backend/`, `SOS.Mobile/` hoặc `SOS.Web/`, đọc thêm các `AGENTS.md` áp dụng cho file đang sửa.
- Quy tắc ở thư mục gần mã nguồn hơn được ưu tiên khi xung đột giữa các `AGENTS.md`. Hướng dẫn trực tiếp của người dùng được ưu tiên hơn quy tắc trong file.
- Trước khi sửa, đọc các file liên quan, tìm cách triển khai tương tự đang có và kiểm tra `git status`.
- Không ghi đè hoặc hoàn tác thay đổi đang có của người dùng.

## Cấu trúc repository

- `Backend/`: ASP.NET Core Web API .NET 10, N-Layer Architecture và Repository Pattern.
  - `SOS.API`: HTTP, Controller, Hub, Middleware, authentication/authorization và DI.
  - `SOS.BLL`: Service, nghiệp vụ, DTO, Validator, Mapping và tác vụ nền.
  - `SOS.DAL`: Entity, DbContext, Repository, persistence và external service.
  - `SOS.Shared`: Constants, Enums, Responses, Exceptions và Helpers dùng chung.
  - `SOS.Tests`: kiểm thử backend.
- `SOS.Mobile/`: Flutter/Dart, Provider, Repository, remote/local data source và Service; hỗ trợ offline cho những luồng được thiết kế.
- `SOS.Web/`: HTML, CSS, JavaScript ES modules; giao tiếp backend qua REST API và SignalR.
- `Database/`: SQL script schema, thay đổi database và dữ liệu mẫu dùng chung.
- `Backend/SOS.DAL/Database/`: DbContext, EF configuration và migration nếu sử dụng.
- `Documents/`: tài liệu nghiệp vụ và kiến trúc.

Không chuyển sang kiến trúc/framework khác ngoài phạm vi yêu cầu.

## Nguyên tắc thay đổi chung

- Giữ thay đổi đúng phạm vi; không refactor phần không liên quan.
- Tái sử dụng abstraction và convention hiện có trước khi tạo cách triển khai song song.
- DTO request/response của từng feature thuộc `SOS.BLL/DTOs`; không định nghĩa trùng trong Shared.
- Không sửa API contract một phía. Khi request, response, endpoint hoặc error code thay đổi, tìm và cập nhật các consumer và test bị ảnh hưởng.
- Thay đổi schema phải đồng bộ Entity, Mapping, SQL script/migration và client nếu contract hoặc hành vi của client bị ảnh hưởng.
- Bổ sung hoặc cập nhật test phù hợp cho business rule, logic mới và lỗi hồi quy. Không bắt buộc tạo test mới cho chỉnh sửa tài liệu hoặc định dạng thuần túy.
- Xử lý lỗi rõ ràng; không nuốt exception một cách im lặng.
- Comment giải thích lý do hoặc ràng buộc không hiển nhiên; ưu tiên tên biến, hàm và type tự mô tả.
- Không sửa file sinh tự động bằng tay; cập nhật nguồn hoặc chạy lại công cụ sinh phù hợp.
- Khi cần, cập nhật `.gitignore` cho build output, cache và file local. Không ignore source, migration, test hoặc tài liệu cần chia sẻ.

## Bảo mật và dữ liệu

- Không commit hoặc ghi log secret, token, mật khẩu, khóa ký, Firebase service-account credential hay dữ liệu người dùng thật.
- Phân biệt cấu hình Firebase client với credential bí mật; không mặc định mọi file cấu hình Firebase đều là secret.
- Không đưa credential backend vào Mobile/Web.
- Giữ nguyên cơ chế phân quyền, cách ly dữ liệu theo user và bảo vệ dữ liệu nhạy cảm.
- Với SOS/offline sync, không làm mất bản ghi pending; giữ ID ổn định khi retry và chỉ xác nhận đã gửi khi backend tiếp nhận thành công.

## Git và an toàn workspace

- Thay đổi đang có trong worktree thuộc về người dùng. Không dùng reset/restore/checkout để hoàn tác hoặc xóa chúng khi chưa được yêu cầu.
- Không commit/push trực tiếp vào `main` hoặc `develop`.
- Ưu tiên nhánh feature được phân công trong cấu trúc đã chốt:
  - `feature/authentication-account`
  - `feature/safety-contact`
  - `feature/sos-rescue`
  - `feature/map-management`
  - `feature/credibility-supporter`
  - `feature/notification`
- Không tự tạo thêm nhánh; nhánh fix/hotfix bổ sung theo yêu cầu hoặc quy trình đã được thống nhất.
- Tích hợp feature qua PR vào `develop`; đưa phiên bản ổn định từ `develop` vào `main` qua PR.
- Việc review/merge tuân theo cấu hình bảo vệ nhánh và quy trình duyệt của chủ repository.
- Khi được yêu cầu commit, dùng dạng `type: message`, ví dụ:
  - `feat: add evidence upload`
  - `fix: retry pending SOS sync`
  - `test: cover evidence access`
- Không commit `bin/`, `obj/`, `build/`, `.dart_tool/`, `node_modules/`, log, file IDE cá nhân, secret hoặc cấu hình local.
- Giữ các file cấu hình dùng chung cần thiết nếu không chứa secret.
- Không tự commit, push, merge hoặc rebase khi chưa được người dùng yêu cầu.

## Kiểm tra trước khi bàn giao

Chạy các kiểm tra phù hợp với thay đổi; mở rộng khi có ảnh hưởng liên project.

- Backend, từ gốc repository:

```powershell
dotnet build Backend/Backend.sln
dotnet test Backend/Backend.sln
```

Sử dụng đường dẫn solution thực tế nếu khác.

- Mobile, trong `SOS.Mobile/`:

```powershell
dart format --output=none --set-exit-if-changed lib test
flutter analyze
flutter test
```

- Web: serve `SOS.Web/` qua HTTP; kiểm tra các trang bị ảnh hưởng, Console, Network và trạng thái UI. Không mở bằng `file://`. Chạy automated test nếu có cấu hình.
- Thay đổi API contract hoặc schema: kiểm tra mọi project thực sự bị ảnh hưởng.
- Thay đổi native Mobile: kiểm tra build, permission và cấu hình platform liên quan.
- Khi bàn giao, nêu ngắn gọn thay đổi, kết quả kiểm tra và hạn chế còn lại.
- Nếu không chạy được kiểm tra, báo rõ kiểm tra chưa chạy và lý do; không khẳng định đã pass.