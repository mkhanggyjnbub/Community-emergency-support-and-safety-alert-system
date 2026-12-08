# Tự build release WAN trên mỗi máy trong nhóm

Môi trường chuẩn cho các bản WAN mới: **Flutter 3.50.0**, framework revision
`ab2912035e160d9cad6306df307576da6128ebdb`, Dart **3.14.0**, JDK **21**.
Revision/Dart đã đọc từ SDK stable chính thức bằng `flutter --version --machine`.

Lịch sử: build 6 đã đăng nhập Google thành công với Flutter **3.41.9**. Điều đó
không xác nhận Google Sign-In trên chuẩn 3.50.0; người dùng sẽ tự kiểm thử release.
Profile mới không chấp nhận 3.41.9 hoặc Flutter 3.50.0 có framework revision khác.

## Chuẩn bị một lần trên từng máy

1. Pull cùng phiên bản source, gồm pubspec.lock và tools/wan_build_profile.json.
2. Cài Flutter **3.50.0** từ https://docs.flutter.dev/install/archive ở một thư mục
   riêng nếu máy vẫn cần Flutter mới cho dự án khác. Đưa bin của SDK này lên đầu PATH
   trong cửa sổ PowerShell dùng build. Không chạy flutter upgrade hoặc pub upgrade.
3. Cài JDK **21**, chạy `flutter config --jdk-dir` trỏ tới thư mục JDK 21 thực tế.
   Kiểm tra `flutter doctor -v`. Lệnh config này đổi lựa chọn JDK của Flutter trên máy.
4. Android SDK và giấy phép hợp lệ; ADB nếu cần cài qua USB.
5. Nhận keystore release gốc và thiết lập android/key.properties qua kênh riêng an toàn.
   Không commit key.properties, keystore hoặc mật khẩu vào Git. Không tự tạo khóa mới.

Public Web client ID đã có trong profile; không dùng Android client ID thay thế.
Package và release SHA-1 dùng chung, không đăng ký lại cho từng desktop hay điện thoại.
User release dùng SHA-1 `4D:F6:4D:F7:C9:EE:6A:75:4C:0C:6D:D2:F6:9B:E1:B7:2F:CB:37:F2`,
khớp keystore hiện có và Android OAuth client User đã được chủ dự án xác nhận.

Ví dụ cài SDK riêng trên laptop B có ổ D: (mỗi dòng là một lệnh, chỉ clone một lần
khi thư mục đích chưa tồn tại; không thay đổi SDK Flutter khác trên máy):

```powershell
git clone --branch 3.50.0 --depth 1 https://github.com/flutter/flutter.git D:\flutter-sos-3.50.0
```

Trong mỗi cửa sổ PowerShell dùng build SOS:

```powershell
$env:Path = 'D:\flutter-sos-3.50.0\bin;' + $env:Path
flutter --version
flutter --version --machine
```

Flutter cần tải cache SDK trong lần chạy đầu. Cấu hình JDK 21 bằng đường dẫn thật
đã cài trên máy B; không sao chép đường dẫn JBR của máy A nếu máy B dùng JBR 25.
Thay vì đổi PATH, có thể truyền `-FlutterPath 'D:\flutter-sos-3.50.0\bin\flutter.bat'`
vào script build để chọn SDK riêng trực tiếp. Khi không truyền `-FlutterPath`,
script tự chọn thư mục `flutter-sos-3.50.0` ở gốc ổ đĩa chứa project nếu đã cài
(ví dụ `D:\flutter-sos-3.50.0`), rồi mới dùng Flutter trong PATH. SDK được chọn
vẫn phải qua kiểm tra version/revision trước compile.

Staff WAN mặc định build trong bản sao để giữ nguyên lockfile local và các thay
đổi của người dùng, kể cả khi lockfile được tạo bởi SDK khác:

```powershell
.\tools\build_release_apk.ps1 -App staff -BuildNumber 3
```

Chế độ này làm mới bản sao source trong `build/staff-release-workspace`, chạy
`pub get` chỉ trong bản sao, rồi build với kiểm tra lockfile và chữ ký như bình
thường. APK đã xác minh được chép về `build/distribution/`; lockfile gốc giữ nguyên.
Có thể chọn rõ `-Isolated` cho User/Staff; truyền `-Isolated:$false` nếu muốn
kiểm tra lockfile gốc nghiêm ngặt và không đồng bộ dependency trong bản sao.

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

## Backend Render dùng chung

Profile `config/render.json` chứa sẵn URL REST và SignalR của Backend Render.
Để chạy debug từ `SOS.Mobile/`:

```powershell
flutter run --dart-define-from-file=config/render.json
```

Build release có kiểm tra chứng chỉ và metadata bằng script WAN hiện có:

```powershell
.\tools\build_wan_release_apk.ps1 -ApiBaseUrl 'https://sos-api-4v5z.onrender.com/api' -SignalRHubUrl 'https://sos-api-4v5z.onrender.com/hubs/safety-alerts' -BuildNumber 7
```

Chọn BuildNumber cao hơn bản đang cài; có thể thêm `-DryRun` để kiểm tra cấu hình.
Giữ nguyên toolchain và khóa ký đã thống nhất ở trên. URL Render nằm trong APK
nên đổi URL thì cần build lại. Máy chạy Backend local và ADB reverse không cần
thiết cho kết nối này; điện thoại phải có Internet và Backend Render đang hoạt động.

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

## Phạm vi DryRun và kiểm tra sau build

Chạy trong SOS.Mobile (hoặc dùng đường dẫn tuyệt đối tới script):

```powershell
.\tools\build_wan_release_apk.ps1 -FlutterPath 'C:\src\flutter\bin\flutter.bat' -ApiBaseUrl 'https://REAL_HOST/api' -SignalRHubUrl 'https://REAL_HOST/hubs/safety-alerts' -BuildNumber 7 -DryRun
```

Thay REAL_HOST bằng host HTTPS thật đang hoạt động. Bỏ -DryRun để build.
DryRun kiểm tra URL HTTPS/path, Web client ID nếu truyền override, Flutter version
+ revision, Java thực tế của Flutter, sự tồn tại/hash pubspec.lock, sự tồn tại
android/key.properties và định dạng ExpectedSigningSha1. DryRun chưa đọc/kiểm tra
mật khẩu/keystore, chưa restore dependency, chưa kiểm tra Android Build-Tools, chưa
xác minh chữ ký APK hoặc khả năng truy cập URL. Nó không tạo APK/cài app, không đổi
signing hoặc global PATH/JAVA_HOME; doctor có thể gọi mạng và Flutter có thể khởi tạo
cache SDK khi chạy lần đầu.

Lockfile hiện yêu cầu Dart >=3.13.0 <4.0.0 và Flutter >=3.47.0, được đáp ứng ở mức
phiên bản bởi Dart 3.14.0 / Flutter 3.50.0. Tương thích thực tế do restore với
--enforce-lockfile kiểm tra khi build thật; không tự sửa/xóa lockfile để vượt lỗi.

Sau build thành công, kiểm tra metadata và APK:

```powershell
Get-Item .\build\distribution\community-sos-wan-build7.apk
Get-Content .\build\distribution\community-sos-wan-build7.apk.json
Get-FileHash .\build\distribution\community-sos-wan-build7.apk -Algorithm SHA256
```

Dòng Verified release APK chỉ được in sau apksigner verify, đối chiếu SHA-1 release,
application ID và từ chối debuggable. SHA-256 tính lại phải khớp apkSha256 trong JSON.
Giữ cùng keystore cũ; không tạo key mới hoặc đổi OAuth/Firebase khi migrate SDK.

Gradle Wrapper, AGP/Kotlin và các cờ android.newDsl=false, android.builtInKotlin=false,
kotlin.incremental=false giữ nguyên. Cảnh báo KGP có thể vẫn xuất hiện: chưa migration
sang Built-in Kotlin, chưa nâng plugin Android trong thay đổi này. Build thành công
không đồng nghĩa Google Login hoặc tất cả plugin đã được kiểm chứng runtime.
