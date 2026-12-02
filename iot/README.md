# Firmware IoT ESP32-S3

Firmware ESP32-S3 được chuyển từ sketch Arduino `sketch_aug23a`. Bản chuyển giữ luồng BLE SOS, đo pin, nút nhấn, motor rung và mô hình Edge Impulse phát hiện té ngã.

| Thành phần | Vị trí và trách nhiệm |
| --- | --- |
| Application | `firmware/src/main.cpp` ghép các module và gọi DeviceService trong vòng lặp. |
| Drivers | `firmware/src/drivers/` chứa Motor, Button, Battery và driver LSM6DS3. Buzzer chưa được kết nối. |
| Services | `firmware/src/services/` điều phối SOS, nhịp rung và mô hình phát hiện té ngã. |
| Network | `firmware/src/network/Connection.*` xử lý BLE và đọc lệnh SOS. |
| Configuration | `firmware/src/config.h` tập trung GPIO, UUID và tham số thời gian. |

Thiết bị rung 10 nhịp khi phát hiện té ngã bằng cảm biến, hoặc 3 nhịp khi nhấn nút hay nhận lệnh `TRIGGER`, trước khi gửi `ACTIVE`. Mỗi nhịp rung kéo dài 100 ms, nghỉ 1 giây giữa các nhịp; tổng thời gian rung và nghỉ là 10 giây cho té ngã và 2,3 giây cho nút/lệnh. Nhấn nút lần nữa hoặc gửi `RESET` hủy rung đang chờ và gửi `RESET`. Nhịp rung chạy trên timer ESP32 để giữ thời gian khi mô hình đang suy luận. Sau khi ngắt kết nối, thiết bị quảng bá lại dưới tên `ESP32-SUPER-MINI`.

## Build

Mở `iot/firmware` trong VS Code với PlatformIO IDE hoặc chạy từ gốc repository. Cấu hình tham chiếu dùng ESP32-S3 DevKitC-1, pioarduino cho Arduino-ESP32 3.x và NimBLE-Arduino 2.5.2. Firmware cần thư viện mô hình Edge Impulse `khangkieuhoang-project-1_inferencing` phiên bản 1.0.2 tại `firmware/lib/`. Đây là thư viện được xuất từ Edge Impulse, không được Git theo dõi.

Nếu clone repository có đầy đủ lịch sử Git, khôi phục đúng bản thư viện đã dùng trước khi chạy build:

```powershell
git restore --source=286f29947d90f8083433cc08fe78a24e8bbeba4e --worktree -- iot/firmware/lib/khangkieuhoang-project-1_inferencing
```

Với shallow clone, tải bản xuất Arduino library 1.0.2 của dự án Edge Impulse `khangkieuhoang-project-1`, rồi giải nén vào `iot/firmware/lib/khangkieuhoang-project-1_inferencing/` sao cho thư mục có `library.properties` và `src/khangkieuhoang-project-1_inferencing.h`.

```powershell
pio run -d iot/firmware
```

Có thể build cùng mã nguồn bằng Arduino CLI với ESP32 board core và thư viện NimBLE-Arduino 2.5.2 đã được cài trong sketchbook.

```powershell
arduino-cli compile --fqbn esp32:esp32:esp32s3 --library iot/firmware/lib/khangkieuhoang-project-1_inferencing iot/firmware
```

`firmware.ino` là điểm vào cho Arduino CLI. `setup()` và `loop()` nằm trong `src/main.cpp`. Xác nhận board, flash/PSRAM và cổng nạp trước khi upload.

## Tích hợp

BLE SOS giữ UUID `4fafc201-1fb5-459e-8fcc-c5c9c331914b` và characteristic `4fafc202-1fb5-459e-8fcc-c5c9c331914b`. Pin được gửi dưới dạng một byte phần trăm qua service `0x180F` và characteristic `0x2A19`. Có thể thử lệnh `TRIGGER` hoặc `RESET` qua Serial Monitor ở 115200 baud, kết thúc bằng newline.

Xem [thông số phần cứng](hardware/components.md) và [checklist kiểm tra](firmware/test/README.md).

## Ghép đôi và đồng bộ SOS

Với điện thoại mới, giữ nút khi cấp nguồn qua thời gian khởi động (ít nhất 2 giây), sau đó thả nút và kết nối trong 60 giây. Chấp nhận ghép đôi Bluetooth trên Android. Nút đang giữ lúc khởi động không kích hoạt SOS; lần nhấn mới sau khi thả vẫn hoạt động bình thường. Điện thoại đã bond dùng lại khóa đã lưu, không cần mở cửa sổ ghép đôi. Nếu xóa bond ở điện thoại, mở cửa sổ này để ghép đôi lại.

Đọc/ghi SOS yêu cầu mã hóa; firmware chỉ nhận lệnh từ kết nối đã mã hóa và bond. Board không có màn hình/bàn phím nên dùng Just Works, không có xác minh MITM. Cửa sổ mở bằng thao tác vật lý giới hạn việc thêm điện thoại mới; mọi điện thoại được ghép trong cửa sổ đều được cấp quyền, chưa có cơ chế thu hồi từng bond trong UI.

Android đăng ký notification rồi đọc lại SOS để khôi phục `ACTIVE` phát khi mất BLE; `RESET` trong lần đọc ban đầu không tự dừng SOS trên điện thoại. Lệnh `SYNC_ACTIVE`/`SYNC_RESET` đồng bộ trạng thái từ quy trình SOS của app về thiết bị, không rung và không phát notification ngược lại. Hủy countdown hoặc dừng SOS trên app đặt lại thiết bị; từ chối dừng SOS khôi phục ACTIVE. I/O GATT được tuần tự hóa và có timeout.

Nếu timer rung không khởi tạo/chạy được, firmware ghi lỗi và phát ACTIVE ngay. Trạng thái SOS hiện vẫn ở RAM: khởi động lại ESP32 làm mất trạng thái; chưa có hàng đợi sự kiện bền vững hoặc xác nhận backend ở firmware. Dùng cả firmware và Mobile mới vì bản cũ chưa hỗ trợ các lệnh đồng bộ.
