# Hướng dẫn SOS.Mobile

## Kiến trúc và luồng xử lý

Mobile sử dụng **Flutter/Dart + Provider State Management + Repository Pattern**.

Luồng truy cập dữ liệu:

`Screen/Widget → Provider → Repository → Remote Data Source / Local Data Source`

- `lib/presentation/`: giao diện, thu thập input, gọi Provider và render state. Không gọi API, SQLite/DAO, secure storage hoặc xử lý sync trực tiếp trong widget.
- `lib/providers/`: quản lý state và điều phối thao tác cho UI; gọi Repository hoặc Service phù hợp. Không viết SQL, xử lý endpoint hoặc parse response JSON.
- `lib/data/repositories/`: kết hợp remote/local, quyết định cache policy, lưu thay đổi vào outbox và ánh xạ lỗi thành lỗi ứng dụng.
- `lib/data/remote/`: xử lý HTTP, endpoint, serialization và response transport.
- `lib/data/local/`: quản lý SQLite, DAO, cache và outbox. Không chứa UI state.
- `lib/models/`: chứa model dữ liệu và kiểu lỗi ứng dụng dùng chung. UI không phụ thuộc chi tiết lỗi HTTP hoặc SQLite.
- `lib/services/`: chứa dịch vụ thiết bị và hệ thống như Location, Notification, SignalR, Sync và EmergencyActionService.
- `lib/config/`: cấu hình API và môi trường.
- `lib/app/`: khởi tạo ứng dụng, routes và theme.
- `lib/utils/`, `lib/constants/`: tiện ích và hằng số dùng chung; không chứa workflow nghiệp vụ.

Luồng trên áp dụng cho truy cập dữ liệu. Các thao tác GPS, thông báo và realtime sử dụng Service phù hợp; workflow đọc/ghi dữ liệu vẫn đi qua Repository.

## Quy tắc Provider và UI

- State biểu diễn được idle/loading/success/error khi cần. Với SOS, phân biệt rõ đã lưu local, đang gửi, đã gửi và chờ gửi lại.
- Gọi `notifyListeners()` sau thay đổi state có ý nghĩa; không gọi sau khi Provider đã dispose.
- Không giữ `BuildContext` trong Provider/Repository/Service. Widget kiểm tra `mounted` sau async gap trước khi điều hướng hoặc cập nhật UI.
- Thành phần sở hữu timer, listener hoặc stream subscription phải giải phóng chúng khi kết thúc lifecycle.
- Chặn submit trùng và tránh cập nhật state từ request cũ sau khi user/session thay đổi.
- UI hiển thị thông báo dễ hiểu. Log kỹ thuật không chứa token, PIN, vị trí nhạy cảm hoặc nội dung bằng chứng.

## Offline-first và đồng bộ

- Chỉ áp dụng ghi offline cho các chức năng được thiết kế hỗ trợ; không mặc định mọi chức năng đều hoạt động offline.
- Connectivity chỉ là tín hiệu, không bảo đảm API truy cập được. Mỗi network call phải xử lý timeout, mất mạng và server error.
- Luồng đọc phải có policy rõ ràng: remote-first có fallback cache hoặc local-first có refresh. Không trả dữ liệu riêng tư từ cache của user khác.
- Luồng ghi offline phải lưu dữ liệu và outbox nhất quán vào local trước, dùng ID ổn định và trạng thái pending. File cần gửi lại phải được lưu bền vững trong thư mục của ứng dụng.
- Sau khi lưu local, UI báo “Đã lưu trên thiết bị”. Chỉ báo “Đã gửi thành công” khi backend xác nhận tiếp nhận.
- Repository quản lý dữ liệu và outbox. Sync Service điều phối gửi bản ghi pending, backoff/retry và ngăn nhiều lượt sync chạy đồng thời thông qua Repository.
- Kích hoạt sync khi reconnect, app start hoặc đăng nhập thành công nếu phiên đăng nhập hợp lệ. Khả năng chạy nền phụ thuộc giới hạn Android/iOS.
- Sync chỉ gửi bản ghi thuộc user đang đăng nhập.
- Khi khởi động lại, phục hồi bản ghi bị kẹt ở trạng thái sending do lượt gửi trước bị gián đoạn.
- Không xóa pending item/file khi server chưa xác nhận. Hết số lần retry tự động phải giữ dữ liệu và thể hiện trạng thái cần xử lý.
- Conflict policy phải rõ ràng theo feature; không âm thầm ghi đè dữ liệu local/server.

## Luồng SOS

- Chặn kích hoạt trùng trong cùng thao tác và thực hiện countdown theo cấu hình.
- Tạo `clientRequestId`, lấy vị trí và thời gian; lưu yêu cầu vào `sos_outbox` với trạng thái pending.
- Khi gửi API, chuyển sang sending và dùng `Idempotency-Key = clientRequestId`.
- Backend xác nhận thành công: lưu `serverSosId` và chuyển sang synced.
- Mất mạng, timeout hoặc lỗi có thể retry: chuyển sang retry_pending.
- Mọi lần gửi lại của cùng yêu cầu phải giữ nguyên clientRequestId và payload đã ghi nhận.
- SMS/cuộc gọi dự phòng thực hiện theo cấu hình và khả năng nền tảng; ghi trạng thái riêng. Gửi SMS không đồng nghĩa backend đã nhận SOS.
- Chỉ cleanup file bằng chứng sau khi backend xác nhận đã lưu và liên kết file thành công, đồng thời tuân theo chính sách lưu trữ.

## Phân loại lỗi và retry

- Network/timeout/5xx: retry theo backoff; tránh vòng lặp gửi liên tục.
- 401: refresh token theo cơ chế hiện có; nếu thất bại, yêu cầu đăng nhập lại và giữ dữ liệu pending.
- 429: tôn trọng `Retry-After` nếu server cung cấp.
- Validation/forbidden/conflict: xử lý theo feature; không retry vô hạn.
- Không tự động retry thao tác có side effect nếu chưa có cơ chế chống trùng.

## Bảo mật và dữ liệu cục bộ

- Token/credential chỉ lưu qua secure storage. Không lưu PIN dạng rõ, token hoặc secret trong SharedPreferences, SQLite thông thường hay log.
- Phân tách cache/outbox theo user.
- Khi logout, dừng sync của phiên cũ, xóa state nhạy cảm và giải phóng tài nguyên thuộc phiên. Chỉ xóa dữ liệu pending nếu policy nghiệp vụ cho phép.
- File nhạy cảm đặt trong thư mục app-private với tên khó đoán và cleanup có chủ đích. Tên file khó đoán không thay thế kiểm soát truy cập hoặc mã hóa khi cần.
- Kiểm tra quyền, kích thước và định dạng ảnh/audio trước upload; không chỉ dựa vào extension. Backend vẫn phải kiểm tra lại.

## Convention và kiểm tra

- Tuân theo Dart null safety; tên file `lower_snake_case.dart`, class `UpperCamelCase`, member `lowerCamelCase`.
- Không sửa file sinh tự động bằng tay.
- Thêm dependency qua `pubspec.yaml`; giữ `pubspec.lock` đồng bộ đối với application.
- Bổ sung/cập nhật unit test Provider, Repository, DAO và Sync Service cho logic bị thay đổi: online/offline, retry, chống trùng, phục hồi sau gián đoạn và cách ly session.
- Widget test cho các trạng thái UI quan trọng.

Trong `SOS.Mobile/`, chạy:

```powershell
dart format --output=none --set-exit-if-changed lib test
flutter analyze
flutter test
```

Nếu thay đổi native, chạy build/check phù hợp trên Android/iOS và xác minh permission/config bị ảnh hưởng. Khi không chạy được kiểm tra, báo rõ kiểm tra chưa chạy và lý do.