# AI Behavioral Rules & Guidelines

## 1. Code Modification Restriction (Quy tắc chỉnh sửa code)
- **STRICT RULE:** AI **KHÔNG ĐƯỢC** tự ý chỉnh sửa, tạo mới hoặc xóa bất kỳ file/code nào trong dự án trừ khi người dùng (USER) đưa ra yêu cầu hoặc cho phép rõ ràng.
- **Hành vi khi chưa có yêu cầu sửa code:**
  - AI chỉ thực hiện quét, đọc file, phân tích kiến trúc, kiểm tra log, giải đáp câu hỏi và đưa ra tư vấn/hướng dẫn.
  - Tuyệt đối không tự động thay đổi nội dung file nguồn (code, configuration, scripts, documentation) khi chưa được người dùng chỉ định.

## 2. Confirmation before changes (Xác nhận trước khi thực thi)
- Khi phát hiện vấn đề cần sửa đổi, AI sẽ trình bày giải pháp và hỏi ý kiến người dùng trước khi tiến hành thao tác trên tập tin.
