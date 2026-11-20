# Community SOS — Dispatcher Invitations và Nearest Supporter

Ngày thực hiện: 20/11/2026.

## Nguồn đối chiếu

Đã giải nén có chọn lọc Backend2.rar, SOS.Web2.rar và SOS.Mobile2.rar vào thư mục tạm, đối chiếu các source liên quan với workspace. Các source này trùng nội dung trước khi sửa. Bản sửa nằm trong Backend, SOS.Web và SOS.Mobile của repository; không ghi đè các thay đổi merge và SOS tracking đang có.

## Nguyên nhân

1. Endpoint Dispatcher trong SOS Monitoring chỉ tạo NotificationRecipient của SOS/tăng viện. Dispatcher Requests lại đọc RescueRequest có DispatcherStaffId. Hai nguồn không thống nhất.
2. CanInvite chưa kiểm tra GPS đầy đủ, self-SOS và bán kính. Quy tắc Busy của các repository cũng khác nhau.
3. Accept của RescueService trả ngay khi tìm thấy bản ghi pending, thay vì chuyển bản ghi đó sang accepted. Accept ở SupporterCoordinationService lại không dùng đầy đủ cơ chế tăng viện của RescueService.
4. Web chưa xử lý notification support_assignment để làm mới Dispatcher Requests; Mobile panel chủ yếu chờ polling.

## Backend

Các file chính:

- Backend/SOS.BLL/Services/Implementations/DispatcherRescueService.cs
- Backend/SOS.BLL/Services/Implementations/SupporterCoordinationService.cs
- Backend/SOS.BLL/Services/Implementations/RescueService.cs
- Backend/SOS.BLL/Services/Implementations/SupporterSearchService.cs
- Backend/SOS.BLL/Services/Implementations/SupporterEligibility.cs (mới)
- Backend/SOS.DAL/Repositories/Implementations/SupporterCoordinationRepository.cs
- Backend/SOS.DAL/Repositories/Implementations/RescueRepository.cs
- Backend/SOS.DAL/Repositories/Interfaces/ISupporterCoordinationRepository.cs
- Backend/SOS.DAL/Repositories/Models/RescueCoordinationRules.cs (mới)
- Backend/SOS.BLL/DTOs/Supporters/SupporterDtos.cs
- Backend/SOS.API/appsettings.json

Giữ nguyên URL endpoint mời Dispatcher và Support Assignment. Endpoint mời gọi AssignAsync để tạo pending RescueRequest có DispatcherStaffId và AdditionalRescueRequestId khi cần. Notification loại support_assignment được lưu trong cùng giao dịch. Realtime được publish sau commit.

Accept của Support Assignment gọi chung RescueService.AcceptAsync. Bản ghi pending được cập nhật tại chỗ; không tạo thêm RescueRequest. Lời mời Dispatcher pending được ưu tiên hơn notification tự động cho cùng SOS và không xuất hiện trong Current Requests. Sau khi accepted, Current Requests lấy được nhiệm vụ ngay cả khi Supporter chưa có notification SOS tự động.

Các thao tác dùng lại IAuthUnitOfWork, advisory lock theo Supporter và FOR UPDATE trên SOS. Khi Accept tăng viện, kiểm tra lại yêu cầu còn active, chưa hết hạn và chưa đủ số lượng; AcceptedSupporterCount chỉ tăng khi Accept thành công. Pending không được cộng vào số đã nhận.

Lời mời pending của SOS đã kết thúc hoặc tăng viện hết hạn/đủ người bị loại khỏi danh sách phản hồi. Quy tắc Busy không giữ chúng ở trạng thái đang bận. Trước khi cấp assignment mới, các pending hết hiệu lực của Supporter được chuyển cancelled trong giao dịch; không xóa lịch sử.

Vòng đời: Pending → Accepted hoặc Declined. Accepted tiếp tục các trạng thái Rescue hiện có; Declined không kích hoạt SOS. Retry của cùng assignment không tạo bản ghi thứ hai.

DTO SupportAssignment bổ sung hai trường tùy chọn AdditionalRescueRequestId và RequestType; các trường cũ giữ nguyên.

## Eligibility và khoảng cách

- Supporter, tài khoản active, SupporterStatus active và Ready to Help.
- Không phải người gửi SOS; không có assignment xung đột hoặc đã từ chối/hủy SOS này.
- Tọa độ hữu hạn, latitude trong [-90,90], longitude trong [-180,180]; không coi (0,0) là sai.
- GPS không quá 6 phút và không vượt quá 30 giây trong tương lai.
- Dùng Haversine, Point.X là longitude và Point.Y là latitude.
- Eligible được xếp trước, sau đó tăng dần theo khoảng cách chưa làm tròn. Web chỉ làm tròn khi hiển thị.
- GPS thiếu/sai trả khoảng cách null và lý do không khả dụng; không dùng 0 giả.
- Bán kính manual cấu hình tại SupporterCoordination:RadiusKm, mặc định 10 km, giới hạn cấu hình tối đa 100 km. Bán kính nhỏ hơn do client chọn vẫn được giữ. Có thể override bằng SupporterCoordination__RadiusKm.
- Quy tắc được kiểm tra lại lúc ghi và lúc Accept lời mời Dispatcher.

Không sửa chu kỳ và các bước bán kính SOS Automatic Dispatch.

## Web

- SOS.Web/js/pages/sosMonitoringPage.js: giữ màn hình Choose Supporter hiện có, hiển thị khoảng cách, lý do unavailable và tải lại ứng viên sau kết quả gửi để cập nhật eligibility.
- SOS.Web/js/pages/rescueManagementPage.js: refresh Dispatcher Requests và Current Requests khi nhận support_assignment; giữ polling dự phòng và cleanup listener. Khôi phục nút phản hồi khi API lỗi. Hiển thị nhãn tăng viện khi có RequestType tương ứng.

## Mobile

- SOS.Mobile/lib/services/signalr_service.dart: subscription có thể hủy cho notification và Rescue updates.
- SOS.Mobile/lib/providers/support_assignment_provider.dart: refresh có guard khi có assignment notification, Rescue update hoặc reconnect; hủy subscription khi dispose.
- SOS.Mobile/lib/app/app.dart: nối provider vào realtime hiện có và refresh Current Requests khi nhận support_assignment.
- SOS.Mobile/lib/models/support_assignment.dart: đọc RequestType với fallback tương thích.
- SOS.Mobile/lib/presentation/screens/rescue/dispatcher_requests_panel.dart: hiển thị loại lời mời và Pending; giữ Accept/Decline, refresh/resume và load RescueProvider sau Accept.

Không thay giao diện tổng thể, Authentication, WAN build, Report Management hoặc cấu hình Firebase.

## Kiểm tra sơ bộ

- Backend: build API thành công qua lượt build/test, output vào thư mục tạm để không tranh chấp DLL của Backend đang chạy.
- Backend: 31/31 test được chọn của DispatcherRescueServiceTests, SupporterCoordinationTests và RescueServiceTests đạt. Có kiểm tra truy vấn eligibility/busy dịch được sang PostgreSQL mà không truy cập database.
- Web: 20/20 Node tests của rescue-web và rescue-mode đạt; 3/3 Vitest tests của supporterCoordination và sos-multiple-invitations đạt.
- Mobile: 4/4 tests của support_assignment_provider đạt; flutter analyze các file Mobile thay đổi không có issue.
- JavaScript syntax và git diff --check đạt.

Cập nhật fixture Backend theo cơ chế Accept dùng chung và nguồn assignment; cập nhật window stub của rescue-web để tương thích các listener session hiện có. Không sửa code Authentication để chạy tests.

## Database và giới hạn kiểm chứng

Không đổi schema, không migration và không backfill các notification cũ. Không tự suy diễn mọi notification cũ là lời mời Dispatcher. Các lời mời chỉ có notification từ phiên bản cũ cần được gửi lại qua luồng mới nếu muốn xuất hiện trong Dispatcher Requests.

Giữ unique constraint hiện có: một SOS chỉ có một primary assignment đang mở, bao gồm pending. Vì vậy khi đã có pending primary, Dispatcher cần chờ phản hồi; không mở đồng thời nhiều pending primary. Tăng viện có thể có nhiều pending, nhưng chỉ các lượt Accept còn chỗ mới thành công.

Chưa kiểm thử end-to-end trên WAN, push notification trên thiết bị thật hoặc stress test Accept đồng thời trên PostgreSQL. Unit tests và query translation không thay thế các kiểm thử đó.

Để kiểm tra thực tế: khởi động lại Backend với source mới, reload Web và build/cài Mobile mới. Gửi lời mời từ SOS Monitoring, kiểm tra Dispatcher Requests trước Accept và Current Requests sau Accept; thử Decline, GPS cũ, Ready off, self-SOS và tăng viện đủ người/hết hạn. Các bài thử này cần môi trường và tài khoản thử nghiệm.

Chưa commit hoặc push; trạng thái merge có trước nhiệm vụ được giữ nguyên.
