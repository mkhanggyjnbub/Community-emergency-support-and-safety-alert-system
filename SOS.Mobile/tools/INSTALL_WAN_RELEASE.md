# Cài bản release WAN trên Windows

Không dùng `flutter run` thường để mở bản release: lệnh đó cài bản debug bằng
chứng chỉ khác và có thể gỡ app cũ khi khác chữ ký.

Trong SOS.Mobile, sau khi build bằng tools/build_wan_release_apk.ps1, chạy:

```powershell
.\tools\install_wan_release.ps1 -ApkPath .\build\distribution\community-sos-wan-build3.apk
```

Đổi tên APK theo build number thực tế. Cần Android Platform-Tools/ADB và điện thoại
đã cho phép USB debugging. Khi nhiều điện thoại được kết nối, thêm -DeviceId SERIAL
lấy từ `adb devices`. Thêm -DryRun để chỉ kiểm tra file và lệnh dự kiến.

Script yêu cầu APK và .apk.json tương ứng của pipeline build đã xác minh chữ ký,
đối chiếu loại WAN, application ID, SHA-1 release dự kiến và SHA-256 của file APK.
Metadata chỉ dùng để chống cài nhầm file local, không thay thế xác minh chữ ký Android
và không phải chứng thực file nhận từ nguồn không tin cậy.

Script dùng `adb install -r`, không uninstall, không xóa data, không cho downgrade,
không ADB reverse và không chạy Flutter. Cài thành công thì tự mở app bằng biểu tượng
trên điện thoại, có thể tháo USB và dùng Wi-Fi/4G. Giữ Backend và tunnel HTTPS hoạt động.

Nếu gặp INSTALL_FAILED_UPDATE_INCOMPATIBLE, Android không cho cập nhật cùng package
bằng chứng chỉ khác (ví dụ bản debug sang release). Script dừng. Bảo toàn/đồng bộ các
bản ghi SOS và evidence pending trước khi tự quyết định thay bản cũ; không có tùy chọn
cài đè giữ nguyên dữ liệu chung cho hai chứng chỉ không tương thích. Script không tự gỡ.

Các máy build dùng chung keystore release gốc và cùng Web Client ID; key.properties
và keystore được cấu hình riêng, không đưa vào Git. Người chỉ cài APK không cần khóa ký.
