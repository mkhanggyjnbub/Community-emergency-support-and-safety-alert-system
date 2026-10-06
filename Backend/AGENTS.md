# Hướng dẫn Backend

## Kiến trúc và dependency

Backend sử dụng **N-Layer Architecture + Multi-Project Solution + Repository Pattern**.

Luồng xử lý chính:

`Client → SOS.API → SOS.BLL → SOS.DAL → Database / External Services`

Quy tắc tham chiếu:

- `SOS.API` tham chiếu `SOS.BLL` và `SOS.Shared`.
- `SOS.BLL` tham chiếu `SOS.DAL` và `SOS.Shared`.
- `SOS.DAL` tham chiếu `SOS.Shared` khi cần.
- `SOS.Shared` không tham chiếu `SOS.API`, `SOS.BLL` hoặc `SOS.DAL`.
- API được phép tham chiếu DAL để đăng ký dependency tại composition root; Controller/Hub không trực tiếp sử dụng Repository, DbContext hoặc adapter hạ tầng.
- Không tạo tham chiếu vòng hoặc tham chiếu ngược từ DAL lên BLL/API.
- Không sử dụng Clean Architecture; không tạo thêm `SOS.Domain`, `SOS.Application` hoặc `SOS.Infrastructure`.

## Trách nhiệm từng project

### `SOS.API`

- Chịu trách nhiệm HTTP: route, model binding, authentication/authorization, status code, middleware và SignalR Hub.
- Controller/Hub nhận request DTO, gọi service BLL và trả response theo convention chung.
- Không chứa business workflow, truy vấn EF Core hoặc gọi trực tiếp Repository, DbContext và external provider.
- Cấu hình JWT/API đặt trong `Configurations`.
- Đăng ký dependency qua các extension; `Program.cs` cấu hình pipeline và gọi extension.
- Ánh xạ exception/kết quả nghiệp vụ thành HTTP status code và response tại API.

### `SOS.BLL`

- Chứa use case, business rule, workflow, validation nghiệp vụ và điều phối Repository/external service.
- Interface service đặt trong `Services/Interfaces`; implementation đặt trong `Services/Implementations`.
- **DTO của từng chức năng đặt trong `DTOs`**, có thể chia theo Auth, Profile, Contacts, SosRequests và các module tương ứng.
- Validator đặt trong `Validators`; mapping Entity–DTO đặt trong `Mappings`.
- Tác vụ nền, strategy và event nghiệp vụ đặt trong `BackgroundJobs`, `Strategies`, `Events` khi cần.
- Service có thể nhận Entity từ DAL để xử lý nghiệp vụ nhưng phải ánh xạ sang DTO trước khi trả dữ liệu cho API.
- Không sử dụng `HttpContext`, `IActionResult`, `IFormFile` hoặc HTTP status code trong service. File upload được chuyển thành stream và metadata phù hợp tại API.
- Exception nghiệp vụ đặt tại BLL; exception thực sự dùng chung giữa các project có thể đặt trong Shared.

### `SOS.DAL`

- Chịu trách nhiệm persistence và infrastructure: Entity, DbContext, EF Core, Repository và tích hợp dịch vụ ngoài.
- Entity đặt trong `Entities`.
- DbContext, entity configuration, migration/script đặt trong `Database`.
- Interface Repository đặt trong `Repositories/Interfaces`; implementation đặt trong `Repositories/Implementations`.
- Adapter Redis, Firebase, Cloudinary, Map4D hoặc provider bản đồ đang sử dụng đặt trong `ExternalServices`.
- Repository đóng gói query/persistence, không chứa business workflow hoặc định dạng HTTP response.
- Repository có thể trả Entity cho BLL; không trả `DbSet` hoặc `IQueryable` ra khỏi DAL.
- Query chỉ đọc cân nhắc `AsNoTracking`.
- Thao tác async phải được `await`; truyền `CancellationToken` qua các tầng khi được hỗ trợ.
- Cấu hình provider được truyền qua DI; không hard-code credential.
- Dữ liệu khởi tạo đặt trong `SeedData`.

### `SOS.Shared`

Chứa các kiểu và tiện ích thực sự dùng chung:

- `Constants`
- `Enums`
- `Responses`: `ApiResponse`, `ApiResponse<T>`, `PagedResult<T>`
- `Exceptions` dùng chung
- `Helpers` khi có nhu cầu thực tế

Không chứa:

- DTO request/response riêng của Auth, SOS, Contact hoặc các feature khác.
- Entity, Repository, DbContext.
- Service, business workflow, Validator hoặc Mapping nghiệp vụ.
- Implementation truy cập database/external provider.

DTO của từng chức năng thuộc `SOS.BLL/DTOs`. Không định nghĩa trùng DTO ở BLL và Shared.

### `SOS.Tests`

- Unit test cho business rule và service.
- Integration test cho persistence và API.
- Architecture test kiểm tra dependency giữa các project nếu đã triển khai.

## Repository Pattern và dữ liệu

- Service phụ thuộc interface Repository, không phụ thuộc Repository implementation.
- Thiết kế query có ý nghĩa theo use case; tránh chỉ bọc từng lệnh `DbSet` mà không tạo lợi ích.
- Use case có nhiều bước ghi dữ liệu phải xác định rõ transaction và nơi commit.
- Không gọi `SaveChanges` rải rác nếu các bước cần thành công hoặc thất bại cùng nhau.
- Thay đổi schema phải có migration hoặc SQL script phù hợp với quy trình Db-First hiện tại; cập nhật Entity, configuration và sample data liên quan.
- Không ghi log credential hoặc dữ liệu nhạy cảm.
- File upload phải kiểm tra loại, kích thước, quyền truy cập và xử lý cleanup khi thất bại.

## API response và xử lý lỗi

- Duy trì response/error convention chung trong `SOS.Shared/Responses`.
- Controller/Middleware tạo `ApiResponse`; Service trả DTO hoặc kết quả nghiệp vụ, Repository trả dữ liệu.
- Phân biệt lỗi validation, unauthorized, forbidden, not found, conflict và server error.
- Không chuyển mọi lỗi thành HTTP `200` hoặc `500`.
- Khi thay đổi API contract, cập nhật Mobile/Web và các test bị ảnh hưởng.
- Endpoint có side effect cần xem xét idempotency.
- Với tạo SOS và offline retry, giữ nguyên `clientRequestId` khi gửi lại và chống trùng bằng unique `(user_id, client_request_id)`.

## Kiểm tra

Nếu solution nằm tại `Backend/Backend.sln`, chạy từ gốc repository:

```powershell
dotnet restore Backend/Backend.sln
dotnet build Backend/Backend.sln --no-restore
dotnet test Backend/Backend.sln --no-build
```

Nếu tên hoặc vị trí solution khác, sử dụng đường dẫn thực tế.

Khi sửa dependency giữa các tầng, chạy architecture test nếu đã có. Khi sửa service/repository, bổ sung hoặc cập nhật test cho business rule, validation và failure path quan trọng.