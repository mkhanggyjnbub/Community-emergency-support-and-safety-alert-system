# Profile update

- Validator riêng tại SOS.BLL/Validators/UpdateProfileRequestValidator.cs; DTO BLL không phụ thuộc ASP.NET. Multipart form chứa IFormFile nằm riêng trong SOS.API/Contracts/Profile. Controller đọc claims đã xác thực, dispose stream và để middleware ánh xạ exception.
- JPG/JPEG/PNG, tối đa 5 MiB (5×1024×1024 byte), file rỗng bị từ chối. Kiểm tra extension, kích thước khai báo, kích thước thực khi đọc có giới hạn, signature và MIME; Cloudinary giải mã và chuyển đổi ảnh. Request multipart cho phép thêm overhead ngoài file.
- Kiểm tra tên/phone/giới tính/địa chỉ/ngày sinh và số điện thoại trùng trước khi upload. Race unique constraint trả 409; lỗi lưu ảnh trả thông báo 503 chung, không trả lỗi kỹ thuật cho client.
- Upload dùng public ID mới, không overwrite avatar hiện tại. Nếu upload hoặc lưu DB thất bại, cố dọn object mới; cleanup lỗi được ghi cảnh báo. Không có transaction phân tán giữa DB và Cloudinary; ảnh cũ vẫn giữ nguyên trên storage, không tự xóa các phiên bản cũ trong đợt này.
- Null/chuỗi trống chỉ có nghĩa không thay đổi. Cho phép điền trường null hoặc đè bằng giá trị mới, không hỗ trợ xóa trường. Không mở rộng cơ chế khóa/concurrency ở mục 4 theo yêu cầu.
- Web bỏ nhãn Phone Verified và Dispatch ID hard-code; giữ timezone/language tạm thời. Web/Mobile giới hạn lựa chọn ảnh theo cùng loại/kích thước; backend vẫn quyết định.
- Mobile chặn response cũ theo owner/session/request version, không notify sau dispose. Ghi cache profile xếp cùng hàng đợi thay đổi phiên, kiểm tra phiên trước/sau ghi, không để response cũ của A thay dữ liệu phiên B.
- Cloudinary trong unit test dùng adapter giả; chưa thử upload trên tài khoản Cloudinary thật.
