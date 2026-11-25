# Đồng bộ lịch sử Support Points

Hai CHECK cũ dùng hai tập `event_type` khác nhau. Với hai định nghĩa của Neon được báo cáo, giao của chúng chỉ gồm `rescue_reward`, `restoration`, `manual_adjustment` và `violation_penalty`. Vì vậy bản ghi `initial_supporter_points` từ trigger, `adjustment` từ Backend cũ và `reinstatement_adjustment` từ luồng tái gia nhập đều có thể làm transaction thất bại.

Migration giữ nguyên nhãn của các bản ghi cũ. Sáu loại đang được Backend hoặc trigger ghi là các dòng đầu trong bảng. Năm nhãn cuối có mặt trong schema cũ hoặc CHECK được báo cáo và không có producer đang hoạt động sau bản sửa. Phạm vi tương thích của các nhãn đó cần được đối chiếu với dữ liệu trên nhánh Neon.

| `event_type` | `point_delta` | Nguồn bắt buộc | Nguồn tùy chọn |
| --- | --- | --- | --- |
| `initial_supporter_points` | +80, số dư 80 (+100 và số dư 100 được giữ cho lịch sử) | — | — |
| `rescue_reward` | Dương | Rescue request, Staff | — |
| `violation_penalty` | Âm | Violation record | Staff nếu xử lý thủ công |
| `restoration` | Dương | Restore request, Staff | — |
| `manual_adjustment` | Khác 0 | Staff | — |
| `reinstatement_adjustment` | −50 đến +50, khác 0, số dư 50 | Staff | — |
| `penalty` | Âm | — | Violation record, Staff |
| `adjustment` | Có thể bằng 0 với grant/reset cũ | — | Staff |
| `account_initialization` | Dương | — | — |
| `performance_bonus` | Dương | Rescue request | Staff |
| `correction` | Khác 0 | — | Staff và tối đa một trong Rescue, Violation hoặc Restore |

Mọi dòng có số dư sau giao dịch từ 0 đến 100 và delta từ −100 đến +100. Các cột nguồn ngoài bảng trên phải là NULL. Việc kiểm tra vai trò Staff, phê duyệt Dispatcher, nguồn thuộc đúng người và điều kiện reinstatement diễn ra trong workflow Backend. Index rescue tiếp tục bảo vệ cả `rescue_reward` lẫn `performance_bonus`, với tối đa một dòng cho mỗi cặp rescue và loại sự kiện.

## Áp dụng trên Neon

1. Tạo nhánh Neon từ database đích và cấu hình kết nối trực tiếp qua `PGHOST`, `PGPORT`, `PGDATABASE`, `PGUSER`, `PGSSLMODE` và cơ chế xác thực PostgreSQL đang dùng. Xác nhận nhánh và database trước khi chạy. Schema cần có các cột `violation_record_id`, `source_restore_request_id`, `performed_by_staff_id` và các FK/unique hiện hành. `schema.sql` và `Database/production_migration.sql` là snapshot cũ. Đồng bộ schema của hệ thống theo các migration đã được triển khai trước khi thử bản sửa này.
2. Lưu định nghĩa hiện tại cho rollback. Dùng `pg_dump --schema-only --schema=public --file=support-points-before.sql` hoặc xuất các định nghĩa liên quan bằng các SELECT đầu migration. Nếu trigger vắng mặt, ghi lại trạng thái đó và kiểm tra riêng function qua catalog nếu cần.
3. Chạy từ gốc repo trên nhánh thử. Script in số lượng bản ghi và hình dạng nguồn theo loại trước DDL, sau đó xác minh các CHECK, index và trigger. Nếu gặp dòng ngoài chính sách mới, transaction dừng và giữ nguyên dữ liệu. Đối chiếu bằng chứng nguồn trước khi quyết định xử lý dòng cũ.

   ```powershell
   psql -X -v ON_ERROR_STOP=1 -f Database/migrations/20261125_align_support_point_history.sql
   ```

4. So sánh số lượng theo loại trước và sau. Xác nhận các CHECK được validate, PK/FK và unique cho idempotency, violation, restoration và rescue có mặt. Trên nhánh thử, thử phê duyệt một đăng ký mới và một yêu cầu reinstatement. Kết quả tương ứng là cấp 80 điểm một lần và đặt 50 điểm với trạng thái `probation`.
5. Khi triển khai thật, tạm dừng các writer Backend cũ trong thời gian đổi phiên bản. Chạy cùng lệnh với kết nối database đích, rồi triển khai Backend mới trước khi bật lại writer. Backend cũ dùng đường ghi `adjustment` và thứ tự lưu khác với trigger hiện tại. Không chạy hai migration năm 2026-11-23 về trigger/lifecycle sau migration này vì chúng định nghĩa lại hoặc gỡ trigger.

## Rollback

- Nếu script báo lỗi trước `COMMIT`, kết thúc kết nối hoặc chạy `ROLLBACK` trong phiên tương tác. PostgreSQL hoàn tác toàn bộ DDL của transaction.
- Nếu migration đã commit, ưu tiên sửa tiếp trên schema đã đồng bộ khi đã phát sinh giao dịch từ phiên bản mới. Khôi phục các CHECK cũ có thể thất bại vì chúng vốn bất đồng với nhau, kể cả khi số dư và bản ghi mới hợp lệ.
- Nếu thực sự cần rollback schema, tạm dừng writer và thử DDL ngược trên một nhánh từ trạng thái hiện tại. Trong một transaction, thay hai CHECK bằng đúng các định nghĩa đã lưu, rồi khôi phục function và trigger theo định nghĩa cùng trạng thái enabled trước migration. Nếu trước đó không có trigger, bỏ trigger mới. Chỉ gỡ range CHECK hoặc rescue index nếu inventory cho thấy migration đã thêm đối tượng đó. Validate CHECK trước `COMMIT`; nếu bất kỳ CHECK nào thất bại thì `ROLLBACK` và giữ schema mới. Không sửa số dư, đổi nhãn, xóa lịch sử hoặc nạp lại toàn bộ bản dump để ép rollback qua bước validate. Chỉ bật lại các writer sau khi schema và phiên bản Backend đã được xác minh trên nhánh thử.

## Chạy kiểm tra cục bộ

Fixture dùng một PostgreSQL trống trên loopback, với database tên `sos_support_points_test`. Sau khi chạy fixture, đặt `SOS_SUPPORT_POINTS_TEST_DATABASE` thành chuỗi kết nối Npgsql của cùng database để chạy test tương tác giữa Backend và trigger.

```powershell
psql -X -v ON_ERROR_STOP=1 -d sos_support_points_test -f Database/tests/support_point_history_migration.sql
dotnet test Backend/Backend.sln --filter FullyQualifiedName~SupportPointInitializationTests
```
