# Community Emergency Support and Safety Alert System

Hệ thống hỗ trợ khẩn cấp cộng đồng và cảnh báo an toàn, được tổ chức theo mô hình monorepo. Repository chứa Backend API, Web client, Flutter mobile client, tài liệu và tài nguyên cơ sở dữ liệu trong cùng một nơi.

## Cấu trúc repository

```text
Community-Emergency-SOS-System/
├── Backend/       ASP.NET Core Web API theo N-Layer Architecture
├── SOS.Web/       Web client HTML, CSS và JavaScript ES6+
├── SOS.Mobile/    Project Flutter chung cho User và Staff trên Android
├── Database/      Script, sơ đồ và tài liệu cơ sở dữ liệu
├── Documents/     Tài liệu dự án và mô tả kiến trúc
├── .gitignore
└── README.md
```

## Kiến trúc

### Backend

Backend sử dụng ASP.NET Core Web API `.NET 10`, Traditional N-Layer Architecture, Repository Pattern và SignalR.

```text
Client → SOS.API → SOS.BLL → SOS.DAL → Database / External Services
```

Solution gồm:

- `SOS.API`: Presentation Layer, REST controllers, middleware, authentication/authorization và SignalR Hub.
- `SOS.BLL`: Business Logic Layer, services, DTOs, validators và workflows.
- `SOS.DAL`: Data Access Layer, repositories và external service integrations.
- `SOS.Shared`: Thành phần dùng chung.
- `SOS.Tests`: Unit, integration và system tests.

Backend hiện là architecture skeleton; database entities, `DbContext`, migrations và business logic chưa được triển khai.

### Web

`SOS.Web` là một frontend project sử dụng HTML5, CSS3 và JavaScript ES6 modules theo hướng Client-Side Rendering và API-driven Architecture.

```text
HTML Page → JavaScript Service → API Client → SOS.API
```

Web hiện có cấu trúc page, reusable component, REST client và SignalR client skeleton. Chưa tự động kết nối API thật.

### Mobile

`SOS.Mobile` là project Flutter dùng chung cho hai APK Android `user` và `staff`.
Hai app dùng Provider, Repository Pattern, REST, SignalR và Firebase Cloud Messaging.
User dùng thêm SQLite, đồng bộ ngoại tuyến và GPS. Staff quản lý phiên và hộp thư thông báo trong `lib/staff/`.

```text
Screen → Provider → Repository → REST API / SQLite → Sync Service → SOS.API
```

Xem [cấu hình build Mobile](SOS.Mobile/README.md#build-user-or-staff-for-android) cho các flavor và cách ký APK.

## Yêu cầu môi trường

- .NET 10 SDK
- Flutter SDK và Dart SDK tương thích với `SOS.Mobile/pubspec.yaml`
- Một static HTTP server để chạy `SOS.Web`
- Git

## Khởi chạy

### Backend

```sh
cd Backend
dotnet restore Backend.sln
dotnet run --project SOS.API
```

### Web

Serve thư mục `SOS.Web` bằng một static HTTP server. Không nên mở trực tiếp bằng giao thức `file://` vì ứng dụng sử dụng ES modules và tải HTML component.

### Mobile

```sh
cd SOS.Mobile
flutter pub get
flutter analyze
flutter test
flutter run --flavor user --dart-define-from-file=config/render.json
flutter run --flavor staff --dart-define-from-file=config/render.json
```

## Quy trình Git

Repository sử dụng Simplified Git Flow:

- `main`: phiên bản ổn định, có thể phát hành.
- `develop`: nhánh tích hợp trong quá trình phát triển.
- `feature/<ten-chuc-nang>`: phát triển chức năng mới từ `develop`.
- `fix/<ten-loi>`: sửa lỗi trong quá trình phát triển từ `develop`.
- `hotfix/<ten-loi>`: sửa lỗi khẩn cấp từ `main`, sau đó merge lại cả `main` và `develop`.

Luồng thông thường:

```text
feature/* → Pull Request → develop → Testing → main
```

Không phát triển trực tiếp trên `main`.

## Quy ước commit

Sử dụng định dạng:

```text
type: message
```

Ví dụ:

```text
feat: add SOS request API
fix: resolve login token issue
db: update notification table
docs: update backend architecture document
refactor: restructure repository layer
```

## Trạng thái hiện tại

Repository đang ở giai đoạn khởi tạo kiến trúc. Các project và integration boundary đã được tạo, nhưng chưa có business logic hoặc kết nối production.
