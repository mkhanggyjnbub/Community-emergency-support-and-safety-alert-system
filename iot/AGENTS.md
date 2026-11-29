# Hướng dẫn làm việc trong IoT

## Phạm vi và công nghệ

- Áp dụng quy tắc trong AGENTS.md gốc. Đọc mã và kiểm tra Git trước khi sửa.
- Firmware dùng ESP32-S3, C++, Arduino Framework và PlatformIO. VS Code có thể mở trực tiếp thư mục firmware.
- Giữ thay đổi trong iot/ khi có thể. Khi đổi giao thức, xác nhận hợp đồng và phối hợp cập nhật consumer liên quan theo quy tắc repository.

## Kiến trúc

- Application (main.cpp) khởi tạo các module và gọi vòng lặp điều phối.
- Drivers chứa truy cập phần cứng. Motor và Buzzer điều khiển đầu ra, Button chống dội, Battery đọc ADC và IMU sẽ phụ trách cảm biến đã xác nhận.
- Services quản lý hành vi thiết bị. DeviceService điều phối cập nhật, AlertService điều khiển phản hồi rung và âm thanh.
- Network quản lý kết nối, kết nối lại và trao đổi dữ liệu. Xác nhận giao thức và hợp đồng trước khi triển khai.
- Configuration (config.h) tập trung GPIO, cực tính, thời gian và ngưỡng. Chỉ đưa cấu hình phần cứng đã xác nhận vào đây.

## Quy ước phát triển

- Dùng tên tiếng Anh, PascalCase cho class, camelCase cho hàm và biến, UPPER_SNAKE_CASE cho hằng cấu hình. Thụt bốn dấu cách. Dùng .h cho khai báo và .cpp cho định nghĩa.
- Mỗi module có một trách nhiệm. Ưu tiên hàm ngắn và composition. Giữ setup() và loop() đơn giản.
- Dùng millis() với phép trừ unsigned để tính thời gian qua điểm tràn. Tránh delay dài, chờ vô hạn và kết nối lại kiểu blocking. Đặt timeout cho I/O khi cần.
- Chỉ thêm state machine hoặc FreeRTOS task khi có nhu cầu rõ ràng. Giữ thiết kế đơn giản, tránh DI container, event bus, phân lớp dư thừa và kế thừa phức tạp.

## Phần cứng, kết nối và dữ liệu

- Xác nhận board, chân, linh kiện và sơ đồ trước khi kích hoạt driver. Đưa motor và còi về mức tắt an toàn và xử lý được lỗi khởi tạo.
- Kiểm tra tính hợp lệ của dữ liệu. Chỉ ước tính phần trăm pin sau khi xác nhận loại pin, mạch chia áp và hiệu chuẩn. Mất kết nối không được chặn thao tác cục bộ.
- Xác thực lệnh nhận theo hợp đồng tích hợp. Giữ Wi-Fi password, API key và token trong cấu hình local được ignore. Ví dụ cấu hình chỉ dùng giá trị mẫu.

## Kiểm tra và bàn giao

- Build bằng PlatformIO khi có môi trường. Kiểm tra từng driver và luồng kết nối theo checklist trong firmware/test/.
- Ghi rõ kết quả build, test phần mềm và thử phần cứng riêng. Báo thông số còn thiếu và lỗi chưa giải quyết.
- Cập nhật README khi thay đổi hướng dẫn cài đặt, build, nạp firmware, sơ đồ chân, giao thức hoặc hành vi.
- Giữ nguyên các thay đổi đang có. Chỉ commit hoặc push khi được yêu cầu.
