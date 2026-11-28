# Báo cáo đồng bộ logo Community SOS

## Phạm vi

99 file source/tài nguyên trong Web/Mobile được thêm hoặc cập nhật (gồm 2 PNG nguồn người dùng đã đặt sẵn). Danh sách bên dưới gồm cả các file có thay đổi người dùng từ đầu phiên; không hoàn tác các thay đổi đó. Không sửa Backend, API, auth workflow, signing, package hoặc permissions. Không thay community_safety_hero.png và icon chức năng.

## Web

Navbar/footer, Home orbit/closing/help dialog, auth Login/Register/Forgot/Reset/OTP, Safety Circle dùng PNG mới. Staff Login có một logo phía trên form. Tất cả 44 HTML document có favicon PNG; deep links dùng đường dẫn tương đối. Profile dùng avatar placeholder trung tính, giữ avatar thật và initials fallback của user-detail.js. SVG cũ giữ lại làm tài nguyên lịch sử, không còn tham chiếu runtime; NOTICE vẫn ghi nguồn cũ.

## Flutter/native

CommunityLogo dùng PNG alpha; Login 76px, Register/OTP 60px, Home 48px. Assets images đã khai báo nên không thêm trùng pubspec. Android legacy launcher 48/72/96/144/192px; adaptive foreground chứa toàn ảnh ở vùng giữa 60% để tránh clipping. Android dưới 12 dùng bitmap splash theo density; Android 12+ dùng windowSplashScreenAnimatedIcon tĩnh và nền nhẹ, hệ điều hành quyết định mask/kích thước/thời gian splash. iOS sinh đúng 19 catalog entries, opaque cho app icon, splash logo 144pt scaleAspectFit. Windows ICO 7 size 16–256; PWA regular 192/512, maskable 65% safe area. JPG thật có nền tương thích vì JPEG không hỗ trợ alpha.

## Kiểm tra thực tế

- PASS: 44 HTML document có favicon, 55 tham chiếu logo/favicon trả HTTP 200 từ HTTP server kiểm thử.
- PASS: aapt2 compile toàn bộ Android main/res. Đây là resource compile, KHÔNG phải APK build thành công.
- PASS: 5 launcher Android đúng density; 19 mục iOS đúng kích thước và corner opaque; 2 JPG là định dạng JPEG thật; PNG nguồn 1254x1254 RGBA, alpha góc 0.
- PASS: đã xem preview logo 24,32,36,48,56,64,128px; không kéo giãn/cắt.
- PASS: dart format 6 file Dart liên quan. Có warning không resolve flutter_lints do chưa restore được dependency.
- FAIL/BLOCKED: flutter pub get, flutter analyze, flutter test và flutter build apk --debug đều bị dependency resolution: material_ui ^1.1.0 yêu cầu Dart >=3.12, SDK hiện có Dart 3.11.5 / Flutter 3.41.9. Không đổi dependency hoặc SDK của người dùng. Widget test đã thêm nhưng chưa thực thi. Log ở SOS.Mobile/brand-*.log.
- FAIL: Web node --test hiện có 115 tests, 64 pass/51 fail; có ReferenceError document is not defined và lỗi ngoài phần branding. Không khẳng định các fail này đã được baseline trước thay đổi; không sửa nghiệp vụ để vượt test. Log web-brand-tests.log.
- NOT RUN: kiểm tra browser Console/Network và desktop/mobile trực quan: công cụ local browser của phiên không khả dụng. HTTP/static check không thay cho browser QA.
- NOT RUN: Android launcher/splash trên thiết bị thật, iOS build/launcher/splash (không có macOS/Xcode), Windows native build.

Chưa xác nhận toàn bộ tiêu chí runtime hoàn tất do các giới hạn trên. Cần SDK tương thích dependency hiện tại và kiểm tra trên browser/thiết bị trước phát hành.

## Danh sách file cụ thể

| File | Nội dung thay đổi |
|---|---|
| `SOS.Mobile/android/app/src/main/res/drawable-mdpi/brand_splash.png` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/drawable-nodpi/ic_launcher_foreground.png` | Đồng bộ tài nguyên thương hiệu. |
| `SOS.Mobile/android/app/src/main/res/drawable-v21/launch_background.xml` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/drawable-xhdpi/brand_splash.png` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/drawable-xxxhdpi/brand_splash.png` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/drawable/launch_background.xml` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/mipmap-anydpi-v26/ic_launcher.xml` | Launcher Android đúng density hoặc adaptive icon có vùng an toàn. |
| `SOS.Mobile/android/app/src/main/res/mipmap-hdpi/ic_launcher.png` | Launcher Android đúng density hoặc adaptive icon có vùng an toàn. |
| `SOS.Mobile/android/app/src/main/res/mipmap-mdpi/ic_launcher.png` | Launcher Android đúng density hoặc adaptive icon có vùng an toàn. |
| `SOS.Mobile/android/app/src/main/res/mipmap-xhdpi/ic_launcher.png` | Launcher Android đúng density hoặc adaptive icon có vùng an toàn. |
| `SOS.Mobile/android/app/src/main/res/mipmap-xxhdpi/ic_launcher.png` | Launcher Android đúng density hoặc adaptive icon có vùng an toàn. |
| `SOS.Mobile/android/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png` | Launcher Android đúng density hoặc adaptive icon có vùng an toàn. |
| `SOS.Mobile/android/app/src/main/res/values-night-v31/styles.xml` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/values-v31/styles.xml` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/android/app/src/main/res/values/brand_colors.xml` | Logo splash giữa màn hình; Android 12+ dùng API splash với foreground có padding. |
| `SOS.Mobile/assets/images/SOS_Community.jpg` | JPEG thật chuyển từ PNG, nền tương thích màu splash. |
| `SOS.Mobile/assets/images/SOS_Community.png` | Logo PNG do người dùng cung cấp; dùng nguyên ảnh, không đổi màu/chi tiết. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-1024x1024@1x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-20x20@1x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-20x20@2x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-20x20@3x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-29x29@1x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-29x29@2x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-29x29@3x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-40x40@1x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-40x40@2x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-40x40@3x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-60x60@2x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-60x60@3x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-76x76@1x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-76x76@2x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/AppIcon.appiconset/Icon-App-83.5x83.5@2x.png` | Icon iOS đúng Contents.json, nền opaque, giữ nguyên tên/size. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/LaunchImage.imageset/LaunchImage.png` | Logo splash iOS 1x/2x/3x, constraint 144pt, aspect fit. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/LaunchImage.imageset/LaunchImage@2x.png` | Logo splash iOS 1x/2x/3x, constraint 144pt, aspect fit. |
| `SOS.Mobile/ios/Runner/Assets.xcassets/LaunchImage.imageset/LaunchImage@3x.png` | Logo splash iOS 1x/2x/3x, constraint 144pt, aspect fit. |
| `SOS.Mobile/ios/Runner/Base.lproj/LaunchScreen.storyboard` | Logo splash iOS 1x/2x/3x, constraint 144pt, aspect fit. |
| `SOS.Mobile/lib/presentation/components/community_logo.dart` | Widget dùng Image.asset, semantics, kích thước tùy chọn và BoxFit.contain. |
| `SOS.Mobile/lib/presentation/screens/auth/login_screen.dart` | Thay logo dựng bằng Icon/Container/Text bằng CommunityLogo; giữ workflow. |
| `SOS.Mobile/lib/presentation/screens/auth/register_screen.dart` | Thay logo dựng bằng Icon/Container/Text bằng CommunityLogo; giữ workflow. |
| `SOS.Mobile/lib/presentation/screens/auth/verify_otp_screen.dart` | Thay logo dựng bằng Icon/Container/Text bằng CommunityLogo; giữ workflow. |
| `SOS.Mobile/lib/presentation/screens/home/home_screen.dart` | Thay logo dựng bằng Icon/Container/Text bằng CommunityLogo; giữ workflow. |
| `SOS.Mobile/test/community_logo_test.dart` | Widget test asset/tỷ lệ/semantics cho các size yêu cầu (chưa chạy do SDK). |
| `SOS.Mobile/tools/generate_brand_assets.ps1` | Nguồn script sinh lại tài nguyên ảnh bằng resize/chuyển định dạng, không vẽ lại logo. |
| `SOS.Mobile/web/favicon.png` | Icon Flutter Web/PWA/Windows từ logo mới; maskable có safe zone; ICO nhiều size. |
| `SOS.Mobile/web/icons/Icon-192.png` | Icon Flutter Web/PWA/Windows từ logo mới; maskable có safe zone; ICO nhiều size. |
| `SOS.Mobile/web/icons/Icon-512.png` | Icon Flutter Web/PWA/Windows từ logo mới; maskable có safe zone; ICO nhiều size. |
| `SOS.Mobile/web/icons/Icon-maskable-192.png` | Icon Flutter Web/PWA/Windows từ logo mới; maskable có safe zone; ICO nhiều size. |
| `SOS.Mobile/web/icons/Icon-maskable-512.png` | Icon Flutter Web/PWA/Windows từ logo mới; maskable có safe zone; ICO nhiều size. |
| `SOS.Mobile/web/index.html` | Đồng bộ tên Community SOS, description và màu nền nhận diện. |
| `SOS.Mobile/web/manifest.json` | Đồng bộ tên Community SOS, description và màu nền nhận diện. |
| `SOS.Mobile/windows/runner/resources/app_icon.ico` | Icon Flutter Web/PWA/Windows từ logo mới; maskable có safe zone; ICO nhiều size. |
| `SOS.Web/assets/images/SOS_Community.jpg` | JPEG thật chuyển từ PNG, nền tương thích màu splash. |
| `SOS.Web/assets/images/SOS_Community.png` | Logo PNG do người dùng cung cấp; dùng nguyên ảnh, không đổi màu/chi tiết. |
| `SOS.Web/components/layout/footer.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/components/layout/navbar.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/css/style.css` | object-fit contain, aspect-ratio 1 và không nền phụ cho ảnh logo. |
| `SOS.Web/index.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/admin/credibility_admin.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/admin/penalties.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/admin/violation-behaviors.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/change_password.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/forgot-password.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/register.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/staff_forgot_password.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/staff_login.html` | Bổ sung một logo trên form và favicon; giữ các thay đổi giao diện có sẵn của người dùng. |
| `SOS.Web/pages/auth/staff_reset_password.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/user_forgot_password.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/user_login.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/user_reset_password.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/auth/verify_otp.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/contact/contacts.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/dashboard/credibility.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/dashboard/credibility_history.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/dashboard/dashboard.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/ekyc/identity-verification.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/evidence/evidence.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/map/checkpoint-moderation.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/map/dangerous-route-moderation.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/map/map.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/notification/notification.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/profile/credibility_management.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/profile/profile.html` | Favicon mới; avatar placeholder trung tính, giữ logic avatar thật/initials. |
| `SOS.Web/pages/profile/support_point_management.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/report/report-management.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/rescue/rescue-detail.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/rescue/rescue-management.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/safety-circle/safety-circle.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/settings/contact-settings.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/settings/settings.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/sos/sos-detail.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/sos/sos-monitoring.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/statistics/statistics-detail.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/statistics/statistics.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/supporter-registration/registration-management.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/supporters/supporters.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/system-log/system-log.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/user/user-create.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/user/user-detail.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
| `SOS.Web/pages/user/user-management.html` | Favicon PNG đúng đường dẫn tương đối; thay logo cũ bằng PNG ở nơi có logo. |
