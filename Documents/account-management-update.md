# Account management

- Luồng: Web Page → accountService → accountApi → apiClient → AccountController → AccountService → GenericRepository → PostgreSQL.
- Tái sử dụng CRUD base IGenericRepository/GenericRepository: AddAsync, FirstOrDefaultAsync, ExistsAsync, Update; bổ sung GetPageAsync vào cùng base, không xây bộ CRUD song song. Xóa là soft delete bằng trạng thái để giữ quan hệ dữ liệu SOS.
- API bắt buộc JWT hợp lệ, login_type=STAFF và role Administrator/Dispatcher/MapModerator. Chỉ POST tạo tài khoản yêu cầu Administrator; các role Staff còn lại xem/sửa/khóa/xóa mềm/khôi phục cả User và Staff. Chưa thêm phân quyền chuyên sâu.
- GET /api/account?type=user&role=Customer&status=active&search=...&ekyc=false&page=1&pageSize=20 trả ApiResponse.data={items,totalCount,page,pageSize}. PageSize 1–100, mặc định 20. Mặc định ẩn deleted. Search là chuỗi literal không ghép OData, không phân biệt hoa/thường; tên/email/mã được hỗ trợ. Query được thực thi, đếm và phân trang ở DAL; không đưa IQueryable ra khỏi DAL.
- Chỉ Staff được admin cấp mới dùng mật khẩu thử nghiệm tối thiểu 6 ký tự. User được tạo mới vẫn dùng PasswordPolicy ít nhất 8 ký tự, có hoa/thường/số/ký tự đặc biệt và cho phép khoảng trắng. Password luôn BCrypt; không tự trim.
- BLL validators kiểm tra loại/role/status, độ dài, email/phone, ngày sinh và điểm uy tín 0–100. Email lowercase/trim, phone bỏ khoảng trắng; trùng email/phone trả 409, kể cả race unique constraint. Không trả lỗi database chi tiết.
- Khóa/xóa/non-active thu hồi login_device và OTP/reset/email-verification token cùng transaction. Khôi phục active không mở lại các phiên đã revoke. Cùng advisory lock theo owner như AuthService để tránh refresh chạy đua.
- Sửa email xóa mốc xác minh email cũ và thu hồi phiên/token; không tự khẳng định email mới đã xác minh, không bổ sung UC gửi mail xác minh mới trong đợt này.
- UI dùng textContent cho dữ liệu tài khoản, mã hóa link, không inline onclick từ dữ liệu. Hủy request cũ/kèm sequence để đổi tab/filter không bị response cũ ghi đè; giữ tab sau tạo; có phân trang và chặn thao tác lặp.
- Đã đồng nhất eKYC approved giữa list/detail và giới hạn link hồ sơ vào HTTP/HTTPS.
- Không thay đổi schema, không commit/push tự động.

## Giao diện đồng bộ My Profile

- account-management.css chứa các style dùng chung, giới hạn trong body.account-page. Không sửa My Profile hoặc navbar/sidebar chung.
- Create: thẻ xem trước bên trái cập nhật bằng textContent, thông tin và bảo mật bên phải; giữ nguyên ID/contract form, thêm Show/Hide mật khẩu.
- Detail: identity card bên trái, các card thông tin bên phải; dialog sửa hỗ trợ Escape, focus trap và trả focus khi đóng.
- List: card tìm kiếm/lọc, bảng trạng thái badge, action chữ View/Delete/Restore và phân trang; đã bỏ inline display:none làm ẩn eKYC User.
- Hiệu ứng ngắn cho card, input, nút, hàng bảng và modal; tắt chuyển động theo prefers-reduced-motion. Responsive xếp một cột khi màn hình hẹp.

## Điều hướng với server clean URL

Server localhost:3000 trả 301 từ .html sang URL không đuôi và bỏ query string. Các link nội bộ Account dùng fragment (#id=...&type=..., #type=staff, #tab=staff) để giữ tham số qua redirect mà vẫn hoạt động trên static host cần .html. Hàm đọc tham số vẫn hỗ trợ URL query cũ khi host giữ query. Trang chi tiết thiếu mã hiển thị thông báo inline và link về danh sách, không đọc lựa chọn cũ trong sessionStorage hoặc để spinner chạy mãi. Edit/delete dùng API trực tiếp và giữ code/type của tài khoản đã chọn; không đi qua redirect trang.
