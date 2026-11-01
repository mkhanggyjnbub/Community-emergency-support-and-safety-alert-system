# Map sequence diagrams

`View_Map_Sequence_Diagram.corrected.drawio` gồm 9 trang sequence diagram:

1. `ViewMap`
2. `SearchLocation`
3. `ViewLocation`
4. `View Checkpoints`
5. `View Checkpoint Detail`
6. `Create Checkpoint`
7. `Update Checkpoint`
8. `Delete Checkpoint`
9. `Approve Checkpoint`

Mỗi trang có file PlantUML nguồn (`01-...puml` đến `09-...puml`) và bản preview PNG/SVG tương ứng. Các sơ đồ tuân theo `SEQUENCE_DIAGRAM_GUIDE.md` và được đối chiếu với code Map/Checkpoint trong working tree hiện tại.

Các điểm nghiệp vụ chính:

- `Create Checkpoint` mô tả luồng người dùng Mobile tạo checkpoint `pending`, kèm vị trí hiện tại, ảnh bắt buộc và `Idempotency-Key`.
- `Update Checkpoint` và `Delete Checkpoint` tách nhánh chủ checkpoint (tạo yêu cầu chờ duyệt, `202 Accepted`) với Map Manager (thực hiện trực tiếp).
- `Approve Checkpoint` mô tả Map Manager duyệt checkpoint mới đang `pending` qua `PUT /api/Map/checkpoints/{id}`. Duyệt yêu cầu sửa/xóa là nghiệp vụ khác và dùng endpoint `checkpoint-change-requests/{id}/review`.

Sau khi render lại các file SVG từ PlantUML, chạy lệnh sau để đóng gói đủ 9 trang vào Draw.io:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Documents\SequenceDiagrams\build-corrected-drawio.ps1
```

Script tự tạo tài liệu Draw.io mới từ các SVG và PlantUML nguồn trong thư mục này; không còn phụ thuộc vào file Draw.io nằm ngoài repository.
