# Google Login Android qua WAN

## 1. Nguyên nhân và phạm vi

OAuth hiện có đã thực hiện Google Account → Google ID Token → POST /api/auth/google
→ GoogleJsonWebSignature.ValidateAsync → SOS access/refresh token. Mobile gửi
loginType USER; AuthProvider thiết lập SessionProvider, LocalSessionRepository lưu
token qua FlutterSecureStorage. Giữ nguyên liên kết tài khoản, USER/STAFF, role và schema.

Trước thay đổi, script release đóng gói localhost cho ADB reverse; cấu hình mặc định
release Android dùng 10.0.2.2; Android release chỉ cho HTTP tới 127.0.0.1. HTTPS override
đã có thể truyền nhưng chưa có kiểm tra build WAN hoặc chính sách WAN riêng.
Backend production redirect HTTPS nhưng chưa xử lý scheme từ reverse proxy.
Máy local hiện chưa có endpoint Internet; sửa mã nguồn không tự tạo DNS/public server.

## 2. File thay đổi

| File | Thay đổi và lý do |
|---|---|
| SOS.API/Program.cs | Đăng ký options và xử lý forwarded headers trước redirect/auth/audit |
| SOS.API/Configurations/ReverseProxyConfiguration.cs | Proxy opt-in, chỉ tin IP được cấu hình, một hop |
| SOS.API/appsettings.json | ReverseProxy mặc định tắt, danh sách proxy rỗng |
| deploy/nginx-wan.conf.example | Mẫu TLS termination và WebSocket upgrade, không log query token |
| SOS.Tests/Controllers/ReverseProxyTests.cs | Kiểm tra proxy tin cậy/không tin cậy và tránh redirect loop |
| ../SOS.Mobile/lib/config/api_config.dart | API_CONNECTION và kiểm tra hai HTTPS endpoint WAN |
| ../SOS.Mobile/lib/main.dart | Kiểm tra cấu hình trước khởi tạo dịch vụ |
| ../SOS.Mobile/lib/data/repositories/remote_auth_repository.dart | Phân loại lỗi bắt tay TLS thành lỗi kết nối, không hạ bảo mật |
| ../SOS.Mobile/android/app/build.gradle.kts | Kiểm tra WAN trước release build, chọn policy mạng theo dart-defines |
| ../SOS.Mobile/android/app/src/release/AndroidManifest.xml | Tham chiếu policy qua manifest placeholder |
| ../SOS.Mobile/android/app/src/release/res/xml/wan_network_security_config.xml | WAN cấm toàn bộ cleartext kể cả localhost |
| ../SOS.Mobile/tools/build_release_apk.ps1 | Dùng chung build/signature/package verification cho USB và WAN, USB vẫn mặc định |
| ../SOS.Mobile/tools/build_wan_release_apk.ps1 | Entry point riêng cho WAN, không cần ADB |
| ../SOS.Mobile/tools/test_wan_release.ps1 | Kiểm tra URL thiếu/sai/HTTP và dry run |
| ../SOS.Mobile/test/api_config_test.dart | Giữ test Android localhost và bổ sung USB/LAN/WAN |
| ../SOS.Mobile/test/data/repositories/remote_auth_repository_test.dart | Lỗi mạng, 401/403/500, trao đổi refresh token |

## 3. Backend và HTTPS

Local USB/LAN: từ gốc repository, lệnh cũ vẫn dùng launch profile Development:

```powershell
dotnet run --project Backend/SOS.API
```

Deploy sau Nginx cùng máy (cần cấu hình database, JWT và các dependency Backend
như trước qua biến môi trường/secret store, không chép chúng vào Mobile):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5080'
$env:ReverseProxy__Enabled = 'true'
$env:ReverseProxy__KnownProxies__0 = '127.0.0.1'
$env:HttpsRedirection__HttpsPort = '443'
$env:AllowedHosts = 'YOUR_REAL_API_HOST'
dotnet run --project Backend/SOS.API --no-launch-profile
```

`--no-launch-profile` tránh profile local ghi đè môi trường/URL. Sau publish dùng
`dotnet SOS.API.dll` với cùng biến môi trường. Kestrel vốn hỗ trợ ASPNETCORE_URLS,
--urls và Kestrel:Endpoints; không cần hardcode địa chỉ lắng nghe trong Program.cs.
HTTPS trực tiếp cần cấu hình certificate Kestrel riêng nếu không dùng proxy.

Thay host và đường dẫn certificate trong deploy/nginx-wan.conf.example. Chỉ mở
443 (80 nếu dùng redirect/ACME); chặn truy cập public trực tiếp cổng 5080 và database.
Nếu proxy ở container/máy khác, cấu hình IP nguồn thực tế của proxy và địa chỉ bind
nội bộ thích hợp. Một hop được hỗ trợ; chuỗi nhiều proxy cần thiết kế trust riêng.
Không dùng ASPNETCORE_FORWARDEDHEADERS_ENABLED=true hoặc bỏ trống trust list để
tin mọi nguồn. Proxy phải ghi đè X-Forwarded-Proto/For, không nhận nguyên header client.
KnownProxies không được cấu hình bằng IP của điện thoại.

Forwarded headers chạy trước UseHttpsRedirection nên request TLS đã terminate tại
proxy được nhận là HTTPS. JWT/authz vẫn hoạt động. Native Android không phụ thuộc
CORS; không mở CORS wildcard. CORS Web hiện vẫn chỉ là policy Development như trước;
nếu deploy Web production, cấu hình allowlist origin Web theo yêu cầu riêng.
SignalR dùng HTTPS negotiate và WebSocket WSS; mẫu proxy hỗ trợ Upgrade, timeout
và tắt buffering. Mobile giữ withAutomaticReconnect và accessTokenFactory hiện có.

## 4. Mobile USB / LAN / WAN

Chạy trong SOS.Mobile:

```powershell
# USB release: giữ nguyên ADB reverse và script hiện tại
.\run_release.ps1
.\tools\build_release_apk.ps1

# LAN debug: thay IP bằng IP nội bộ máy Backend
flutter run --dart-define=API_CONNECTION=lan --dart-define=LAN_HOST=192.168.1.10
```

LAN HTTP release vẫn bị giới hạn bởi policy release cũ; dùng debug cho LAN HTTP
hoặc HTTPS hợp lệ. Không mở cleartext tùy ý để hỗ trợ LAN.

Sau khi có host HTTPS thật, từ SOS.Mobile (thay YOUR_REAL_API_HOST):

```powershell
.\tools\build_wan_release_apk.ps1 `
  -ApiBaseUrl 'https://YOUR_REAL_API_HOST/api' `
  -SignalRHubUrl 'https://YOUR_REAL_API_HOST/hubs/safety-alerts' `
  -BuildNumber 3
```

Thêm -DryRun để kiểm tra tham số, không kết nối server hoặc build APK.
Thêm -GoogleServerClientId '<WEB_CLIENT_ID>.apps.googleusercontent.com' nếu dùng
Google project khác; đồng bộ GoogleAuth__ClientIds ở Backend. Mặc định dùng public
Web client ID trong GoogleAuthConfig. Android OAuth client ID không dùng thay Web ID.

Script WAN gọi pipeline build chung: dùng key.properties/keystore cũ, Flutter release,
apksigner verify, SHA-1 khớp chứng chỉ dự kiến, aapt2 kiểm tra application ID và
không debuggable. Output ở build/distribution/community-sos-wan-buildN.apk cùng
JSON chứa URL, application ID, build number, certificate SHA-1 và APK SHA-256.
Không uninstall, xóa local data, ADB reverse hoặc cài APK tự động. Chọn build number
lớn hơn bản đã cài để cập nhật. Keystore/password vẫn nằm local và không đưa vào Git.

Có thể build Flutter trực tiếp bằng --dart-define hoặc file JSON local:

```json
{
  "API_CONNECTION": "wan",
  "API_BASE_URL": "https://YOUR_REAL_API_HOST/api",
  "SIGNALR_HUB_URL": "https://YOUR_REAL_API_HOST/hubs/safety-alerts"
}
```

```powershell
flutter build apk --release --dart-define-from-file=C:\local\sos-wan.json
```

Hai URL phải có path đúng /api và /hubs/safety-alerts, không query/fragment/credential.
Gradle giải mã cả hai cách truyền defines, từ chối WAN thiếu URL/HTTP trước compile;
runtime cũng kiểm tra. URL HTTPS override tự kích hoạt policy WAN ngay cả khi chưa
truyền API_CONNECTION. Chế độ usb/lan không tự suy ra IP; dùng override/LAN_HOST
hoặc script cũ. Không tắt TLS verification, không trust certificate tự ký trong WAN.
Kiểm tra build là kiểm tra cú pháp; DNS/certificate/reachability phải kiểm tra thật.

## 5. Google OAuth

Đã đọc GoogleSignInService: initialize(serverClientId), authenticate, lấy idToken;
cancel trả null và không gọi Backend. Các lỗi client configuration, Play services,
UI/interrupted đã có thông báo riêng. AuthApi gửi token vào body; không log token.
GoogleIdentityVerifier dùng GoogleJsonWebSignature.ValidateAsync với audience
allowlist bắt buộc. Thư viện kiểm tra chữ ký, issuer, audience và thời hạn; không bỏ
qua xác thực. AuthService đổi InvalidJwtException thành lỗi xác thực; phát token
SOS và xử lý account domain/liên kết như trước.

Google Cloud cần kiểm tra thủ công:

- Web OAuth client mặc định: 298779364598-g8f61n45qqd3aej4p9j79c6lqd9tvsmh.apps.googleusercontent.com.
- Android package: com.example.community_emergency_sos.
- Android OAuth client cho từng SHA-1 debug/release đúng chứng chỉ thực tế.
- SHA-1 debug đọc từ keystore mặc định trên máy trong phiên này:
  27:A0:7D:D9:7E:61:A7:09:AC:B5:84:EA:60:03:A9:67:15:5A:2C:EE.
- Release SHA-1 dự kiến theo script hiện có: A9:3A:75:4A:9D:B5:D9:1D:B2:BA:54:B6:B0:DC:7B:82:26:C4:49:CB.
- Consent screen, publishing/testing status, test users và tài khoản được phép.
- Backend GoogleAuth:ClientIds chứa Web audience đúng với Mobile; không thêm Android
  client ID thay cho Web audience. Không cần Google client secret để xác thực ID token.
- Android native flow không cần thêm backend WAN URL vào JavaScript origin/redirect URI;
  cấu hình này chỉ dành cho luồng Web tương ứng.

Không có quyền truy cập Google Cloud trong phiên này nên không xác nhận các mục
đăng ký Console đã đúng. Dùng `android/gradlew.bat signingReport` để xem SHA-1 debug
thực tế của máy build; debug key có thể khác giữa các máy. Không đổi application ID/key.

## 6. Hướng dẫn chạy và chẩn đoán

Lệnh chạy Backend tại mục 3; lệnh USB/LAN và build APK WAN Windows PowerShell tại mục 4.

Trước phát hành: mở HTTPS Backend từ mạng khác, cài APK có URL thật, tháo USB,
tắt Wi-Fi và dùng 4G/5G. Đăng nhập Google, hủy chọn tài khoản, thử mất mạng, hết hạn
access token/refresh, SignalR disconnect/reconnect và kiểm tra USB/LAN trên bản phù hợp.
Không ghi ID/access/refresh token trong bằng chứng; chỉ ghi status code và request ID.

Lỗi trước khi gọi API: kiểm tra Google Play services, package + certificate SHA-1,
Web client ID/Android OAuth, consent screen. Lỗi mạng: DNS/TLS/firewall/Backend reachability.
HTTP 401: Google token/audience/issuer/expiration hoặc tài khoản bị từ chối; 403:
phân quyền/account domain; 500: cấu hình/dependency Backend, xem log server đã che dữ liệu.
HTTP 307 lặp sau proxy: kiểm tra IP trust và X-Forwarded-Proto. Realtime không lên:
kiểm tra negotiate, WebSocket upgrade, proxy timeout, token factory và reconnect.

Tham khảo: [Microsoft reverse proxy .NET 10](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0),
[Google backend ID token verification](https://developers.google.com/identity/sign-in/android/backend-auth).

## 7. Kết quả kiểm thử trong phiên

| Kiểm tra | Kết quả thực tế |
|---|---|
| dotnet restore / build Backend/Backend.sln | PASS; build 0 warning, 0 error |
| dotnet test Backend/Backend.sln | PASS 931, SKIP 8, FAIL 0; SOS.Tests/TestResults/wan-verification.trx |
| Proxy tests sau thay đổi cấu hình redirect cuối cùng | PASS 3/3 |
| API local POST /api/auth/google với not-a-jwt | PASS: HTTP 401, có forwarded proto từ loopback proxy tin cậy |
| Mobile auth/config/API client/provider/button tests | PASS 33; ../SOS.Mobile/auth-wan-verification.log |
| Config tests với HTTPS dart-defines thực tế trong test process | PASS 3; ../SOS.Mobile/wan-url-verification.log; không gửi request ra Internet |
| dart analyze + dart format cả 5 file Dart thay đổi | PASS, No issues found; 0 file cần format |
| dart format kiểm tra toàn bộ lib test | FAIL: 16 file ngoài phạm vi chưa đúng format; không sửa format các file đó |
| flutter analyze toàn project | FAIL: 2 error ở mock SosRepository thiếu markCompletedByServer, 10 lint info ngoài phạm vi |
| flutter test toàn project | FAIL: 386 pass, 10 fail; ../SOS.Mobile/full-test-wan-verification.log |
| PowerShell parser + tools/test_wan_release.ps1 | PASS; 7 cấu hình sai bị từ chối, HTTPS DryRun đúng arguments |
| tools/test_run_release.ps1 | PASS 11 trường hợp USB qua fixture, không dùng điện thoại thật |
| test/tools/run_android_test.ps1 | FAIL: fixture cần Backend cổng 5080, tự khởi động không sẵn sàng trong 30 giây |
| Gradle checkReleaseConnection với API_CONNECTION=wan, thiếu URL hoặc dùng HTTP | PASS kiểm tra âm: cả hai bị từ chối đúng API_BASE_URL trước build; gradle-wan-validation.log / gradle-wan-http-validation.log |
| Build Android USB release + xác minh APK | PASS: 155.7 MB, chữ ký hợp lệ, SHA-1 đúng chứng chỉ cũ, application ID đúng, không debuggable; build-usb-verification.log |
| Manifest release WAN với bộ URL HTTPS kiểm thử | PASS: manifest đã merge tham chiếu @xml/wan_network_security_config; không đóng gói APK WAN bằng URL ví dụ; gradle-wan-manifest-verification.log |

Hai lỗi compile full-suite ở test/map_screen_test.dart và test/sos_settings_screen_test.dart
do mock thiếu method. Các fail còn lại ở safety verification dialog, rescue details,
SOS close/provider/tracker và registration widget assertions. Không sửa các chức năng
ngoài yêu cầu. 8 Backend integration test cần SOS_AUTH_TEST_DATABASE trỏ database
localhost cô lập tên sos_auth_test, nên chưa chạy.

| ID | Tự động / local | Thiết bị + WAN thật |
|---|---|---|
| WAN-01 | PASS: HTTPS define được đọc và kiểm tra | NOT RUN |
| WAN-02 | Không thể mô phỏng 4G/5G thành bằng chứng thật | NOT RUN |
| WAN-03 | PASS: mock Google token → request → SOS token; Backend auth tests | NOT RUN: OAuth Google thật |
| WAN-04 | PASS: provider trả null không gọi API, UI/button tests | NOT RUN: native account picker |
| WAN-05 | PASS: verifier từ chối malformed token, API 401 | NOT RUN: Google token có chữ ký thật nhưng sai audience |
| WAN-06 | PASS: SocketException/timeout/ClientException/TLS phân loại network | NOT RUN |
| WAN-07 | PASS: HTTP 401/403/500 mock phân loại đúng | NOT RUN |
| WAN-08 | PASS: mất kết nối giả lập trong API call | NOT RUN |
| WAN-09 | PASS: Google login rồi refresh qua mock, Backend refresh unit tests | NOT RUN: rotation phiên thật qua WAN |
| WAN-10 | Đã đọc HTTPS hub URL, token factory, automatic reconnect và mẫu WebSocket proxy | NOT RUN |
| WAN-11 | PASS: localhost config và 11 script fixture tests | NOT RUN: USB điện thoại |
| WAN-12 | PASS: LAN config HTTP vẫn được chấp nhận cho debug | NOT RUN: điện thoại LAN |
| WAN-13 | PASS: runtime/script/Gradle từ chối HTTP hoặc thiếu URL; manifest WAN chọn policy cấm mọi cleartext | Không cần gọi server để kiểm tra này |
| WAN-14 | PASS: APK USB release đã qua apksigner verify, SHA-1 và application ID đúng | NOT RUN: cài APK điện thoại |

APK local đã xác minh: ../SOS.Mobile/build/distribution/community-sos-usb-build2.apk.
SHA-256: AC147437C161916E26F0C3D03F53E2EF5731100B5DA0371D8176E9510D8475F7.
Metadata không chứa secret ở file .apk.json bên cạnh. Đây là bản USB, không phải bản WAN.
Không tạo APK WAN chứa domain ví dụ vì chưa có host thật.

## 8. Cấu hình thủ công còn lại

Người dùng xác nhận hiện chỉ chạy Backend local, chưa có URL public. Cần cung cấp
host Internet (máy public/VPS hoặc đường HTTPS tới máy local), DNS, certificate CA hợp lệ,
reverse proxy và firewall/NAT phù hợp. Máy sau CGNAT thường không thể chỉ mở port router;
cần endpoint public hoặc phương án tunnel do người dùng chọn. Không tự cấu hình dịch vụ
ngoài repository hoặc giả định Google Cloud đã đúng. Đăng ký/đối chiếu Android OAuth
package + SHA-1, Web audience, consent/test users trước kiểm thử thật.

## 9. Kết luận

Mã nguồn đã bổ sung khả năng cấu hình WAN và chặn cấu hình release không an toàn.
Chưa thể xác nhận APK đăng nhập qua WAN sẵn sàng sử dụng: chưa có URL HTTPS thật và
chưa kiểm thử Google Account/4G/5G/SignalR trên thiết bị. APK USB dùng localhost vẫn
cần ADB reverse; không thể dùng chính APK đó để gọi WAN nếu chưa build lại URL.
