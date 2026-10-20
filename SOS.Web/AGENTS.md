# Hướng dẫn SOS.Web

## Kiến trúc và luồng gọi

Web sử dụng **HTML, CSS, JavaScript ES modules + Client-Side Rendering + API-driven Architecture**.

Luồng gọi REST API:

`HTML Page → JavaScript Service → Feature API module → apiClient → SOS.API`

- `pages/` và `index.html`: markup và entry point. Page handler đọc input, gọi service và render kết quả.
- `js/app.js`: khởi tạo các thành phần chung của ứng dụng.
- `js/services/`: điều phối use case phía frontend và biến đổi dữ liệu cho UI. Không trực tiếp gọi REST API bằng `fetch`.
- `js/api/*Api.js`: khai báo endpoint và dữ liệu request/response của từng feature; mọi lời gọi REST API đến backend đi qua `js/api/apiClient.js`.
- `js/api/apiClient.js`: xử lý HTTP dùng chung, base URL, auth header, serialization, timeout và chuẩn hóa lỗi transport.
- `components/`: markup/template giao diện tái sử dụng như layout, modal, table, notification và map.
- `js/components/`: logic JavaScript và tương tác của component; không chứa endpoint hoặc workflow nghiệp vụ.
- `js/realtime/`: quản lý SignalR lifecycle, reconnect và event transport. Chuyển event đến service/page phù hợp để xử lý.
- `js/utils/`: helper, formatter, validation và storage wrapper dùng chung; không chứa workflow nghiệp vụ.
- `config/apiConfig.js`: cấu hình API URL và môi trường không nhạy cảm; không hard-code URL rải rác.
- `assets/`: hình ảnh, icon, font và tài nguyên tĩnh.

Logic service đặt tại `js/services/`. Không tạo implementation song song ở thư mục khác. Nếu có đường dẫn import cũ, cập nhật hoặc duy trì re-export tạm thời khi cần bảo đảm tương thích.

## Quy tắc Page, Service và API Client

- Page gọi Service; không gọi trực tiếp feature API hoặc apiClient.
- Service điều phối dữ liệu và thao tác theo use case; việc render và thao tác DOM thuộc page/component.
- Feature API module không hiển thị modal, redirect, thao tác DOM hoặc lưu UI state.
- Mọi lời gọi REST API đến `SOS.API` phải đi qua apiClient.
- Việc tải tài nguyên tĩnh/template có thể dùng cơ chế riêng; không gửi token đến URL tài nguyên không đáng tin cậy.
- SignalR được quản lý trong `js/realtime/`, không bắt buộc đi qua apiClient.
- Xử lý auth header, timeout/abort và lỗi transport dùng chung tại apiClient.
- Không tự động retry request có side effect khi chưa có cơ chế idempotency.
- Xử lý rõ response `204`, non-JSON, validation error, unauthorized, forbidden, not found, conflict và server error.
- Nếu có refresh token, ngăn nhiều request refresh chạy đồng thời và tránh vòng lặp retry vô hạn.
- Event listener/subscription phải có lifecycle rõ ràng; không đăng ký lặp khi khởi tạo lại page/component.
- Bỏ qua hoặc hủy request cũ khi user/session thay đổi để tránh hiển thị dữ liệu của phiên trước.

## Bảo mật và trải nghiệm

- Không đưa dữ liệu không đáng tin cậy vào `innerHTML`. Ưu tiên `textContent`; nếu cần render HTML, sử dụng cơ chế sanitize phù hợp.
- Không lưu secret, private key hoặc credential backend trong source/config frontend. Mọi dữ liệu gửi xuống browser đều có thể được người dùng xem.
- Tuân theo cơ chế lưu token hiện có; không tự đổi sang Web Storage hoặc cookie mà chưa xem xét ảnh hưởng bảo mật và backend.
- Không log token hoặc payload nhạy cảm.
- Validation client hỗ trợ phản hồi sớm; backend vẫn quyết định validation và authorization.
- Ẩn nút theo role chỉ phục vụ giao diện, không thay thế kiểm tra quyền tại backend.
- Có loading, empty, error và retry state phù hợp; chặn submit trùng khi request đang chạy.
- Bảo đảm thao tác bàn phím, label cho control và focus hợp lý khi modal/error xuất hiện.
- Khi logout, xóa state nhạy cảm và đóng kết nối/subscription thuộc phiên đăng nhập.

## CSS và tái sử dụng

- `css/pages/`: style riêng từng trang.
- `css/components/`: style của component tái sử dụng.
- `css/layout/`: bố cục chung như sidebar, navbar và vùng nội dung.
- `css/responsive/`: điều chỉnh giao diện theo kích thước màn hình.
- Tái sử dụng component hiện có trước khi copy markup, CSS hoặc JavaScript.
- Giữ ES modules và đường dẫn import có `.js`.
- Không thêm framework/bundler khi yêu cầu không cần; không đổi cấu trúc ngoài phạm vi công việc.

## Kiểm tra

Sau thay đổi:

1. Serve `SOS.Web/` qua HTTP, không mở bằng `file://`.
2. Mở các page bị ảnh hưởng và kiểm tra desktop/mobile viewport.
3. Kiểm tra Console không có import/runtime error.
4. Kiểm tra Network: URL, method, header, payload, status và cách xử lý lỗi.
5. Kiểm tra loading, empty, error, submit trùng và quyền theo role khi liên quan.
6. Nếu thay đổi API contract, đối chiếu với Backend và cập nhật Mobile/Web consumer bị ảnh hưởng.
7. Chạy automated test nếu repository đã có cấu hình. Nếu không chạy được kiểm tra, báo rõ lý do.

Có thể serve từ gốc repository bằng:

```powershell
python -m http.server 8080 --directory SOS.Web
```

Lệnh này chỉ serve frontend; backend phải chạy riêng và API URL/CORS phải được cấu hình phù hợp.