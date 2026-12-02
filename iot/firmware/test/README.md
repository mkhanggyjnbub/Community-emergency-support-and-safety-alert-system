# Kiểm tra firmware

- Build tham chiếu bằng `pio run -d iot/firmware` từ gốc repository.
- Giữ SOS khi bật nguồn: xác nhận log `Pairing: GPIO1=LOW (pressed)` và `PAIRING OPEN`. Khởi động không giữ nút: xác nhận `HIGH (released)` và `PAIRING CLOSED`. Thử kết nối điện thoại mới trong/ngoài cửa sổ 60 giây; ghi lại `BLE authentication`, `BLE rejected` và mã `reason` nếu bị ngắt.
- Log `Serial` dùng USB CDC tích hợp của ESP32-S3 (`ARDUINO_USB_CDC_ON_BOOT=1`). Sau khi nạp, mở cổng USB của board ở 115200 baud, nhấn Reset và kiểm tra log khởi động/BLE. Đóng Serial Monitor trước khi nạp lại.
- PlatformIO cố định pioarduino `55.03.313` (Arduino-ESP32 3.3.13, ESP-IDF 5.5) cho NimBLE 2.5.2. Kiểm tra khởi động không còn `LoadProhibited` ở Bluetooth controller, cảnh báo GPIO motor hoặc lỗi cấu hình ADC. Khi tháo IMU, nút, motor và BLE vẫn phải hoạt động; thử lại I²C với cảm biến thật sau khi xác nhận dây SDA/SCL và nguồn.
- Cấu hình PlatformIO dùng flash 4 MB và bảng phân vùng `default.csv`. Trên board 4 MB, nạp bằng `pio run -d iot/firmware -t upload` để ghi cả bảng phân vùng, sau đó kiểm tra Serial Monitor không còn báo `Failed to verify partition table`.
- Kiểm tra motor tắt lúc khởi động. Nút hoặc lệnh Serial `TRIGGER` tạo ba nhịp rung 100 ms, cách nhau 1 giây, sau đó BLE gửi đúng một `ACTIVE`.
- Kiểm tra mỗi lần nhấn SOS hợp lệ chỉ in một dòng `SOS button pressed (GPIO1)` với thao tác `ACTIVATE`, `CANCEL` khi đang rung hoặc `RESET` khi SOS đã kích hoạt. Giữ nút khi khởi động để ghép đôi không in dòng này; thả nút rồi nhấn lại để thử SOS.
- Nhấn nút lần nữa trong lúc rung hoặc gửi `RESET` để kiểm tra motor dừng và không phát `ACTIVE` sau khi hủy. Kiểm tra chống dội và cả lúc bộ đếm millis() tràn.
- Thử LSM6DS3 và mô hình với thiết bị thật. Khi phát hiện té ngã, kiểm tra đủ 10 nhịp rung 100 ms, nghỉ 1 giây giữa các nhịp (tổng 10 giây), sau đó BLE gửi đúng một `ACTIVE`. Phát hiện té ngã tiếp trong khi đang rung không được khởi động lại chuỗi; nhấn nút hoặc gửi `RESET` trong chuỗi 10 nhịp phải dừng motor và không phát `ACTIVE`. Sau khi reset, nút/lệnh `TRIGGER` vẫn chỉ tạo 3 nhịp. Kiểm tra nút và BLE vẫn chạy khi IMU không khởi tạo được.
- Đối chiếu điện áp đo với đồng hồ. Dùng BLE client kiểm tra giá trị 0–100 trên Battery Level `0x2A19` và việc cập nhật trong khi kết nối.
- Ngắt và kết nối lại BLE. Kiểm tra Mobile vẫn nhận `ACTIVE/RESET` bằng UUID hiện tại.
- Phát ACTIVE khi chưa kết nối, kết nối lại và kiểm tra app nhận đúng một yêu cầu SOS. Notification mới phải được ưu tiên hơn kết quả đọc cũ.
- Hủy countdown hoặc dừng SOS trực tiếp trên app, rồi nhấn thiết bị lần nữa: phải kích hoạt mới. Từ chối xác nhận RESET: app giữ SOS và thiết bị trở lại ACTIVE.
- Giữ nút khi khởi động, thả và ghép điện thoại mới trong 60 giây: không phát SOS từ thao tác giữ lúc boot. Ngoài cửa sổ, điện thoại chưa bond phải bị ngắt; điện thoại đã bond phải kết nối lại được.
- Giả lập lỗi esp_timer_create/start: vẫn phát ACTIVE, motor tắt. Kiểm tra SYNC_ACTIVE/SYNC_RESET không phát notification hoặc rung.
