# Thông số cần xác nhận

Firmware dùng sơ đồ chân từ `sketch_aug23a`. Kiểm tra lại với mạch trước khi nạp.

| Linh kiện | Cấu hình trong firmware |
| --- | --- |
| Nút nhấn | GPIO1 kéo lên nội, nhấn nối GND. |
| Motor rung | GPIO8, kích hoạt mức cao qua mạch transistor S8050. |
| Đo pin | GPIO9, chia áp bằng hai điện trở 100 kΩ. |
| LSM6DS3 | SDA GPIO4, SCL GPIO6, địa chỉ I²C 0x6A hoặc 0x6B. |
| Buzzer | Chưa gán GPIO. |

| Thành phần | Thông tin cần có |
| --- | --- |
| ESP32-S3 | Model board/module, flash, PSRAM, chân dành riêng và cổng nạp. |
| Motor rung | Điện áp/dòng, mạch điều khiển, GPIO và cực tính kích hoạt. |
| IMU | Model thực tế, bus, chân bus, địa chỉ nếu dùng I²C và thông số đo. |
| Nút nhấn | GPIO, sơ đồ kéo lên/kéo xuống, mức nhấn và thời gian chống dội thực tế. |
| Pin | Loại pin, dải điện áp, chân ADC, điện trở chia áp, hiệu chuẩn và đường cong phần trăm. |
| Buzzer | Loại chủ động/thụ động, mạch điều khiển, GPIO và mức kích hoạt hoặc tần số PWM. |
| Kết nối | Xác nhận giao thức, hợp đồng gói tin, hành vi mất kết nối và yêu cầu xác thực. |

Firmware hiện yêu cầu BLE mã hóa và bonding. Giữ nút khi cấp nguồn ít nhất 2 giây rồi thả để mở ghép đôi điện thoại mới trong 60 giây; thao tác này không kích hoạt SOS. Board không có màn hình/bàn phím nên ghép Just Works, chưa có xác minh MITM. Xem README IoT trước khi thử trên mạch.
