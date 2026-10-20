# Kiến trúc đăng nhập và mã xác thực

## Database hiện có

Không cần thêm cột hay chạy migration cho bản cập nhật này. Dùng schema có sẵn trong
`Database/production_migration.sql`: `login_device` cho phiên dài hạn, `auth_token` cho mã
xác thực ngắn hạn. Migration `auth_session_migration.sql` của lần sửa trước đã được loại bỏ.
Database của người dùng chưa được thay đổi.

## Vai trò và thuật toán

| Dữ liệu | Nơi lưu backend | Cách bảo vệ |
| --- | --- | --- |
| Mật khẩu | app_user.password_hash / staff.password_hash | BCrypt, work factor 12 |
| OTP đăng ký | auth_token, purpose=email_verification | HMAC-SHA256 |
| OTP quên mật khẩu | auth_token, purpose=otp | HMAC-SHA256 |
| Token đặt lại mật khẩu ngẫu nhiên | auth_token, purpose=password_reset | SHA-256 |
| Refresh token | login_device.refresh_token_hash | SHA-256 |
| Access token | JWT ở client, không lưu JWT/hash vào auth_token | JWT HS256, claim sid=login_device_id |

OTP HMAC bao gồm token_id, purpose và mã; cùng một mã ở hai challenge có hash khác nhau.
Hash được biểu diễn bằng hex 64 ký tự, vừa cột token_hash/refresh_token_hash hiện có.
Backend so sánh OTP bằng CryptographicOperations.FixedTimeEquals. Không dùng BCrypt cho OTP.

## Khóa bí mật và thời hạn

Có thể cấu hình khóa OTP riêng qua environment `AuthSecurity__OtpHmacKey` hoặc user-secrets
`AuthSecurity:OtpHmacKey` (ít nhất 32 byte, dùng khóa ngẫu nhiên). Không commit khóa vào source.
Nếu chưa cấu hình khóa riêng, backend dẫn xuất một khóa OTP riêng từ Jwt:Key bằng HMAC-SHA256
với nhãn cố định SOS:OTP:HMAC-SHA256:v1. Không đưa khóa này xuống Web/Mobile.
Mọi API instance phải sử dụng cùng khóa; đổi khóa làm mã OTP đang chờ mất hiệu lực.

Access token mặc định 15 phút; cấu hình `Jwt:ExpireMinutes` từ 1 đến 120.
`Jwt:ExpireDays` cũ không còn điều khiển thời hạn JWT.
Phiên login_device có hạn tuyệt đối 90 ngày từ đăng nhập; refresh giữ nguyên ID phiên và thời hạn,
cập nhật refresh_token_hash và last_seen_at. Refresh token cũ mất hiệu lực sau rotation.

OTP có hạn 5 phút và tối đa 5 lần thử. Gửi lại phải cách ít nhất 60 giây; mã cũ bị thu hồi.
Reset token được tạo bằng 32 byte ngẫu nhiên, có hạn 15 phút và chỉ dùng một lần.
used_at được đặt khi mã dùng thành công hoặc bị thu hồi; attempt_count được ghi kể cả khi nhập sai.
Challenge đã hết hạn/thu hồi không được xác minh lại. Việc xác minh và thay đổi trạng thái tài khoản
hoặc mật khẩu nằm trong cùng transaction.

## Đăng ký và phiên đăng nhập

Đăng ký tạo app_user trạng thái pending, email_verified_at=NULL và hash mật khẩu BCrypt.
Tài khoản pending không thể đăng nhập hoặc khôi phục mật khẩu. OTP đúng chuyển sang active và
đặt email_verified_at. Đăng ký lại với email pending cập nhật mật khẩu/profile và cấp challenge mới;
challenge cũ không thể kích hoạt dữ liệu mới. Gửi lại giữ nguyên profile và yêu cầu ID challenge
hiện tại, rồi trả lại cùng ID challenge; hash OTP và thời hạn được thay mới. Không còn lưu thông tin đăng ký/OTP/reset token trong memory cache.
Tài khoản pending được giữ lại khi OTP hết hạn để có thể gửi lại; chưa có tác vụ xóa tài khoản pending.

Login nhận thêm deviceIdentifier, deviceName, platform (web/android/ios).
Web giữ deviceIdentifier ở localStorage; Mobile giữ trong secure storage. Logout giữ ID thiết bị.
Nếu client cũ thiếu metadata, backend mặc định web và tạo identifier cho lần đăng nhập đó.
Mỗi lần đăng nhập tạo một login_device riêng, kể cả trên cùng thiết bị.

Logout lấy sid từ JWT đã xác thực và đặt revoked_at của đúng phiên; không tin session ID từ body.
Body token cũ không còn cần thiết. API kiểm tra chủ sở hữu, trạng thái tài khoản, revoked_at và expires_at
của login_device sau khi kiểm tra chữ ký/issuer/audience/thời hạn JWT, bao gồm SignalR.
Đổi/reset mật khẩu thu hồi mọi login_device của tài khoản và vô hiệu OTP/reset token còn lại.
Các JWT cũ thiếu sid và refresh token cũ ở auth_token không được chấp nhận; cần đăng nhập lại.

Register/resend trả data.challengeId; verify-email và resend-registration-otp phải gửi challengeId.
Web giữ ID trong sessionStorage; Mobile giữ trong repository của luồng đăng ký. Khi Mobile restart
đang đăng ký, cần đăng ký lại hoặc lấy lại challenge qua luồng đăng ký mới.

## Transaction và giới hạn

BLL điều phối use case qua IAuthUnitOfWork; DAL quản lý transaction và PostgreSQL advisory locks.
Các thao tác cùng tài khoản được tuần tự hóa để logout/đổi mật khẩu không bị refresh ghi đè.
Các thao tác đăng ký dùng lock theo email đã chuẩn hóa. OTP, session rotation và password change
được commit nguyên tử bằng scoped DbContext. Concurrency tokens ở EF không thêm cột database.

Cooldown gửi mã và số lần thử được kiểm tra từ auth_token, tồn tại sau khi restart và giữa các instance.
Giới hạn login theo email (10/phút), limiter HTTP theo IP/endpoint (20/phút) vẫn dùng bộ nhớ từng
instance; khi triển khai nhiều instance cần limiter dùng chung. Lỗi 429 có Retry-After.

Email được gửi sau khi transaction lưu challenge thành công. Đăng ký/gửi lại đăng ký báo lỗi nếu gửi thư thất bại; challenge vẫn tồn tại và có thể gửi lại sau cooldown. Quên mật khẩu giữ phản hồi chung khi SMTP thất bại, ghi cảnh báo phía server để tránh lộ email. Chưa triển khai email outbox.
Web/Mobile refresh single-flight và thử lại protected request tối đa một lần khi bị 401.
Mobile giữ dữ liệu SOS pending khi logout/hết phiên.

## Kiểm thử persistence

Integration tests trong Backend/SOS.Tests/Integration/AuthPersistenceTests.cs chỉ chạy khi có
SOS_AUTH_TEST_DATABASE trỏ tới localhost, database có tên sos_auth_test. Test tạo schema riêng
với tên ngẫu nhiên, dùng bốn bảng auth/account từ production_migration.sql và xóa schema khi xong.
Không cấu hình biến này bằng connection string của database thật. Không có biến thì các test
integration được đánh dấu skipped; các unit test khác vẫn chạy bình thường.


## Quy tắc bổ sung

- Register/change/reset dùng chung PasswordPolicy: ít nhất 8 ký tự, hoa/thường/số/ký tự đặc biệt thuộc tập hiện có. Khoảng trắng được giữ nguyên và không thay thế ký tự đặc biệt.
- Sai mật khẩu cũ 5 lần: khóa chức năng đổi mật khẩu 5 phút theo tài khoản/loại đăng nhập. Validation mật khẩu mới không tính là lần sai.
- Quên mật khẩu: cách nhau 60 giây, tối đa 5 lượt yêu cầu gửi; từ lượt thứ 5 khóa gửi thêm 10 phút. OTP thứ 5 vẫn dùng được. Reset thành công xóa bộ đếm. Email không tồn tại cũng áp dụng cùng hạn mức nhưng không gửi thư.
- Bộ đếm bổ sung dùng IMemoryCache chung trong một API instance, không lưu OTP/password. Restart sẽ mất bộ đếm; nhiều instance cần distributed state trước khi triển khai scale-out.
- Resend đăng ký giữ challenge ID gắn với profile, chỉ thay hash OTP và thời hạn; mất response vẫn dùng ID cũ để xác minh/gửi lại. Đăng ký lại thay profile/password vẫn tạo ID mới. Email lỗi có thể gửi lại sau cooldown; lỗi đăng ký đầu tiên có thể đăng ký lại.
- Reset token hết hạn/đã dùng trả HTTP 410; Web/Mobile quay lại bước xin OTP, không xóa form vì lỗi mạng/validation khác.
- Không thêm lịch dọn hoặc tự xóa token; use case admin sẽ triển khai riêng. Mobile challenge vẫn chỉ nằm trong RAM.
