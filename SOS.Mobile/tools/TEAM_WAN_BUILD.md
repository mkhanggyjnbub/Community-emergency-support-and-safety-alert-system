# Tự build release WAN trên mỗi máy trong nhóm

Mục tiêu: mọi máy tự build và cài nhiều điện thoại, dùng cùng cấu hình đã kiểm thử
thành công với build 6. Đây là bước kiểm soát khác biệt build, chưa phải bằng chứng
Flutter 3.50 là nguyên nhân duy nhất của lỗi Google canceled.

## Chuẩn bị một lần trên từng máy

1. Pull cùng phiên bản source, gồm pubspec.lock và tools/wan_build_profile.json.
2. Cài Flutter **3.41.9** từ https://docs.flutter.dev/install/archive ở một thư mục
   riêng nếu máy vẫn cần Flutter mới cho dự án khác. Đưa bin của SDK này lên đầu PATH
   trong cửa sổ PowerShell dùng build. Không chạy flutter upgrade hoặc pub upgrade.
3. Cài JDK **21**, chạy `flutter config --jdk-dir` trỏ tới thư mục JDK 21 thực tế.
   Kiểm tra `flutter doctor -v`. Lệnh config này đổi lựa chọn JDK của Flutter trên máy.
4. Android SDK và giấy phép hợp lệ; ADB nếu cần cài qua USB.
5. Nhận keystore release gốc và thiết lập android/key.properties qua kênh riêng an toàn.
   Không commit key.properties, keystore hoặc mật khẩu vào Git. Không tự tạo khóa mới.

Public Web client ID đã có trong profile; không dùng Android client ID thay thế.
Package và release SHA-1 dùng chung, không đăng ký lại cho từng desktop hay điện thoại.

Ví dụ cài SDK riêng trên laptop B có ổ D: (mỗi dòng là một lệnh, chỉ clone một lần
khi thư mục đích chưa tồn tại; không thay đổi SDK Flutter khác trên máy):

```powershell
git clone --branch 3.41.9 --depth 1 https://github.com/flutter/flutter.git D:\flutter-sos-3.41.9
```

Trong mỗi cửa sổ PowerShell dùng build SOS:

```powershell
$env:Path = 'D:\flutter-sos-3.41.9\bin;' + $env:Path
flutter --version
```

Flutter cần tải cache SDK trong lần chạy đầu. Cấu hình JDK 21 bằng đường dẫn thật
đã cài trên máy B; không sao chép đường dẫn JBR của máy A nếu máy B dùng JBR 25.
Thay vì đổi PATH, có thể truyền `-FlutterPath 'D:\flutter-sos-3.41.9\bin\flutter.bat'`
vào script build để chọn SDK riêng trực tiếp. SDK sai sẽ bị chặn trước compile.

## Build từ bất kỳ thư mục PowerShell nào

Dùng đường dẫn tuyệt đối tới build_wan_release_apk.ps1 trên máy mình. Ví dụ laptop B,
trên MỘT DÒNG (thay REAL_HOST bằng host HTTPS đang hoạt động, không dùng URL cũ đã tắt):

```powershell
& 'D:\doantotnghiep\Feacher_Safety_contact\SOS.Mobile\tools\build_wan_release_apk.ps1' -ApiBaseUrl 'https://REAL_HOST/api' -SignalRHubUrl 'https://REAL_HOST/hubs/safety-alerts' -BuildNumber 7
```

Thêm `-DryRun` để kiểm tra Flutter/JDK/lockfile và tham số; không compile, install,
hoặc thay cấu hình global. Doctor có thể kiểm tra tài nguyên mạng trong bước này.
Script dừng trước build nếu Flutter version/revision hoặc JDK không khớp profile.
Restore dùng `flutter pub get --enforce-lockfile`, build dùng `--no-pub` để không
tự cập nhật dependency giữa chừng. Không xóa pubspec.lock để vượt kiểm tra.

Metadata .apk.json bổ sung Flutter/Dart/engine revision, Java thực tế, hash lockfile
và Web client ID được truyền tường minh. Các đường dẫn SDK trong metadata chỉ là
thông tin chẩn đoán; không cần giống nhau giữa các máy. Java 21 có thể khác bản vá/vendor.
Script dùng Java do Flutter chọn để kiểm tra chữ ký, không tự ưu tiên JBR 25 của
Android Studio khi Flutter đang dùng JDK 21 khác. Không đổi global JAVA_HOME/PATH.

## Cài lên nhiều điện thoại

```powershell
& 'D:\doantotnghiep\Feacher_Safety_contact\SOS.Mobile\tools\install_wan_release.ps1' -ApkPath 'D:\doantotnghiep\Feacher_Safety_contact\SOS.Mobile\build\distribution\community-sos-wan-build7.apk'
```

Một điện thoại được tự chọn; nhiều điện thoại thì dùng -DeviceId từ adb devices.
Người chỉ cài APK không cần khóa ký hoặc đăng ký OAuth riêng. Giữ Backend/tunnel chạy;
điện thoại có thể dùng bất kỳ Wi-Fi/4G/5G có Internet. Build lại khi Quick Tunnel đổi URL.
Không chạy flutter run thường sau khi cài release. Script không tự gỡ app khác chữ ký
hoặc xóa pending SOS/evidence. Tăng build number khi cập nhật; không cần gỡ các bản
release đã cùng chứng chỉ. USB/LAN và script USB cũ giữ nguyên cách hoạt động.

Nếu máy B build đúng profile vẫn canceled, kiểm tra cùng APK vừa cài trên cùng
điện thoại/tài khoản và lấy log Google của lượt đó. Không coi toolchain check PASS
là bằng chứng Google Login trên máy B đã PASS. Không tạo OAuth client mới khi package,
SHA-1 và Web Client ID thực tế vẫn đúng.
