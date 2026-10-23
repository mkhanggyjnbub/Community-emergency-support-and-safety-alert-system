# Quy chuẩn xây dựng Sequence Diagram

Tài liệu này đúc kết các yêu cầu và kinh nghiệm đã thống nhất khi xây dựng sequence diagram cho dự án. Mục tiêu của sơ đồ là trả lời rõ ba câu hỏi:

1. Ai gọi ai?
2. Các lời gọi diễn ra theo thứ tự nào?
3. Bên gọi nhận lại giá trị hoặc kết quả quan trọng gì?

Sơ đồ không nhằm mô tả từng dòng lệnh bên trong một phương thức.

## 1. Nguyên tắc nguồn sự thật

- Đọc mã nguồn thực tế từ UI đến điểm kết thúc trước khi vẽ.
- Tên lớp, phương thức, DTO, entity, repository, database và thứ tự gọi phải khớp mã nguồn.
- Không tự thêm bước chỉ vì kiến trúc thông thường có bước đó.
- Không bỏ bước đang có trong code chỉ vì bước đó thuộc nhánh phụ, chạy nền hoặc không phải trọng tâm chính.
- Nếu code kiểm tra một điều kiện làm thay đổi luồng thì phải thể hiện bằng `alt`, `opt` hoặc `break` phù hợp.
- Phân biệt đúng phạm vi nghiệp vụ. Ví dụ: normal SOS trigger, SOS shortcut, cancel countdown, stop active SOS và evidence là các phạm vi khác nhau.
- Khi một API contract thay đổi, phải kiểm tra cả phía gọi và phía nhận trước khi cập nhật sơ đồ.

## 2. Mức độ chi tiết cần giữ

### Giữ lại

- Lời gọi giữa các participant.
- Thứ tự của các lời gọi.
- Giá trị trả về có ảnh hưởng đến nhánh xử lý tiếp theo, như `bool`, ID, DTO, `null`, response hoặc error.
- Kết quả HTTP quan trọng, như `200 OK`, `201 Created`, `400 Bad Request`, `401 Unauthorized`, `404 Not Found`, `409 Conflict` hoặc `5xx`.
- Việc tạo entity/model/result nếu đối tượng đó là một bước có ý nghĩa trong luồng.
- Việc lưu hoặc cập nhật trạng thái nghiệp vụ quan trọng.
- Giao dịch database có ý nghĩa, ví dụ lưu SOS và queue item trong cùng transaction.
- Hành vi bất đồng bộ hoặc chạy nền nếu nó tạo ra một nhánh xử lý thực tế.

### Lược bỏ

- Phép gán biến nội bộ thông thường.
- Tăng biến đếm, clamp giá trị, `_notify()` và các thao tác triển khai nhỏ không làm thay đổi cách các participant tương tác.
- Các dòng như `future = ...`, `flag = true` hoặc `object.id = ...` nếu chỉ giải thích cách viết hàm.
- Chi tiết thuật toán bên trong một phương thức khi không có lời gọi sang participant khác.
- Ghi chú dài giải thích lại code.
- Return không có ý nghĩa đối với luồng, trừ khi cần để đóng activation bar hoặc làm rõ điểm quay về.

Quy tắc ngắn gọn: chỉ giữ phần cần thiết để hiểu **ai gọi ai, theo thứ tự nào và nhận lại gì**.

## 3. Participant và stereotype

Mỗi participant phải ghi rõ vai trò ở dòng trên và tên lớp/đối tượng ở dòng dưới. Không để stereotype trống.

Các stereotype thường dùng:

| Thành phần | Stereotype gợi ý | Ví dụ |
| --- | --- | --- |
| Màn hình/UI | `<<boundary>>` | `:SosScreen` |
| Provider/điều phối state | `<<provider>>` | `:SosProvider` |
| Controller API | `<<controller>>` | `:SosRequestController` |
| Service nghiệp vụ | `<<service>>` | `:SosRequestService` |
| Service triển khai interface | `<<service implements ...>>` | `:DeviceEmergencyContactDispatcher` |
| Repository | `<<repository>>` | `:LocalFirstSosRepository` |
| DAO | `<<DAO>>` | `:SosDao` |
| Remote data source/API wrapper | `<<remote>>` | `:SosApi` |
| DTO | `<<DTO>>` | `:CreateSosRequest` |
| Entity | `<<entity>>` | `:SosRequest` |
| Model phía client | `<<model>>` | `:SosModel` |
| Đối tượng kết quả | `<<result>>` | `:EmergencyContactDispatchResult` |
| Validator | `<<validator>>` | `:SosRequestValidator` |
| Database | `<<database>>` | `:SQLite`, `:PostgreSQL` |
| Plugin/framework/client | `<<Flutter plugin>>`, `<<HTTP client>>` | `:Geolocator`, `:ApiClient` |
| Module hoặc browser API | `<<module>>`, `<<browser API>>` | `:signalrClient`, `:document` |

Phải dùng đúng loại lưu trữ thực tế: Mobile dùng SQLite; Backend dùng PostgreSQL. Không thay database bằng tên chung nếu công nghệ cụ thể có ý nghĩa trong luồng.

## 4. Message và return

### Lời gọi thông thường

- Dùng mũi tên nét liền cho lời gọi.
- Nhãn nên là tên phương thức thực tế cùng các tham số quan trọng.
- Không ghi toàn bộ giá trị tham số nếu chúng không giúp hiểu luồng.

```mermaid
sequenceDiagram
    participant A as Caller
    participant B as Service
    A->>+B: 1.1 execute(request)
```

### Return

- Dùng mũi tên nét đứt cho return.
- Return nội bộ mặc định ghi ngắn gọn là `Return result` đối với thao tác hoặc `Return value` đối với truy vấn.
- Khi có khả năng thất bại, dùng `Return result or error` hoặc `Return value or error`.
- Không ghi tên class/type cụ thể như `Return UserModel`, `Return LocationPermission` hoặc `Return EmergencyContactDispatchResult` nếu type đó không quyết định nhánh sau.
- Giá trị nào quyết định nhánh sau thì phải giữ cụ thể, ví dụ `Return true or false`, `Return value or null`, `Return serverSosId`, `Return affected-row count` hoặc `Return successCount`.
- Self-call bất đồng bộ không được chờ có thể giữ `Return Future<void>` vì đây là thông tin quan trọng về cách luồng tiếp tục.
- HTTP success dùng dạng `Return success response (200 OK)` hoặc `Return success response (201 Created)`.
- HTTP failure dùng dạng `Return error response (400 Bad Request)`, `Return error response (401 Unauthorized)` hoặc status thực tế tương ứng.
- HTTP response phải được trả từ API/controller về HTTP client trước; sau đó kết quả được truyền lần lượt qua các lớp gọi.
- Actor không nhận return kỹ thuật trực tiếp từ API. UI nhận kết quả qua chuỗi gọi rồi hiển thị trạng thái cho actor.
- Không để return dừng ở Screen nếu người dùng cần biết kết quả cuối cùng; thêm thông điệp UI hiển thị thành công, thất bại hoặc trạng thái tương ứng cho actor.

```mermaid
sequenceDiagram
    actor User
    participant UI as Screen
    participant API as Controller
    UI->>+API: 1.1 POST request
    alt Request succeeds
        API-->>UI: 1.1.1 Return success response (200 OK or 201 Created)
        UI-->>User: 1.1.2 Show success state
    else Request fails
        API-->>UI: 1.1.1 Return error response
        UI-->>User: 1.1.2 Show failure message
    end
```

Trong sơ đồ đầy đủ có repository/service/client nằm giữa UI và API thì return phải đi ngược qua đúng từng caller, không được vẽ API trả thẳng tới UI.

## 5. Self-call

Self-call là một đối tượng gọi phương thức khác của chính nó. Phải dùng ký hiệu chữ U, không dùng một mũi tên thẳng hoặc một nét cong đứt không rõ điểm quay về.

Mẫu Mermaid thống nhất:

```mermaid
sequenceDiagram
    participant SP as SosProvider
    SP->>+SP: 1.1 _syncSavedRequest(sos.id)
    SP-->>-SP: 1.1.1 Return Future<void>
```

Quy tắc:

- Mũi tên gọi self-call là nét liền.
- Mũi tên return của self-call là nét đứt.
- Self-call tạo một activation bar lồng bên trong activation bar hiện tại.
- Return của helper quay về activation bên ngoài của cùng participant.
- Sau đó phương thức bên ngoài vẫn phải return về caller như Service, Repository, Provider hoặc UI nếu luồng còn tiếp tục.
- Không dùng self-call để biểu diễn phép gán biến như `set canRead = false`.
- Chỉ dùng self-call khi code thực sự gọi một phương thức trên chính đối tượng đó.

## 6. Activation bar và lifeline

- Participant bắt đầu xử lý khi nhận lời gọi và kết thúc activation khi trả về caller.
- Dùng `->>+` để bắt đầu activation và `-->>-` để return đồng thời đóng activation.
- Lời gọi lồng nhau tạo activation bar lồng nhau; đây không phải là ba lifeline khác nhau.
- Mỗi activation lồng phải có lời gọi tạo ra nó và return đóng nó.
- Không để activation bar kéo dài qua một đoạn mà participant đã return.
- Không tự tạo nhiều activation bar song song trên cùng participant nếu code không có lời gọi lồng hoặc luồng bất đồng bộ tương ứng.
- Với lời gọi chạy nền không được `await`, thể hiện lời gọi và phạm vi tham chiếu của luồng nền, nhưng không giả vờ rằng caller chờ toàn bộ luồng nền hoàn tất.

## 7. Combined fragment

### `alt`

Dùng cho `if/else`, nhiều kết quả loại trừ lẫn nhau hoặc các nhánh success/failure.

```mermaid
alt SOS exists
    A->>B: process()
else SOS is missing
    B-->>A: Return null
end
```

### `opt`

Dùng cho một nhánh tùy chọn chỉ chạy khi điều kiện đúng và không cần nhánh `else`.

```mermaid
opt Device-contact actions are enabled
    A->>B: dispatch(...)
end
```

### `break`

Dùng khi điều kiện làm kết thúc sớm luồng hiện tại, ví dụ thiếu user, không có vị trí hợp lệ hoặc đang xử lý SOS khác.

### `par`

Dùng khi các tác vụ thực sự được bắt đầu song song hoặc độc lập theo code. Không dùng `par` chỉ để làm sơ đồ ngắn hơn.

### `loop`

Dùng khi cùng một thao tác được thực hiện lặp trên danh sách hoặc retry theo điều kiện.

Viền của `alt`, `opt`, `break`, `par`, `loop` và `ref` phải hiển thị nét liền trong bản trình bày cuối cùng.

## 8. Đánh số thông điệp

- Đánh số theo cấp gọi, không theo số dòng code.
- Hành động của actor bắt đầu bằng `1`, lời gọi trực tiếp tiếp theo là `1.1`, lời gọi lồng là `1.1.1`, rồi `1.1.1.1`.
- Khi return về cấp trên, thông điệp tiếp theo tiếp tục ở cấp của caller đó.
- Return nên mang số con liên quan tới lời gọi đã tạo ra nó.
- Các nhánh loại trừ nhau có thể dùng cùng vị trí số cho cùng một kết quả thay thế, nhưng không được trùng số cho hai hành động không liên quan trong cùng một đường chạy.
- Sau khi thêm, xóa hoặc chuyển một message, phải rà lại toàn bộ số phía sau.
- Số trong overview và số trong diagram con có thể có phạm vi riêng, nhưng tên diagram/ref phải làm rõ quan hệ giữa chúng.

## 9. Tạo đối tượng, DTO và cập nhật state

### Tạo đối tượng

Giữ nếu việc tạo đối tượng là một bước có ý nghĩa trong luồng. Dùng create message nét đứt và ghi `<<create>>` hoặc `new Type(...)`.

```mermaid
sequenceDiagram
    participant S as Service
    create participant E as Entity
    S-->>E: 1.1 <<create>> new Entity(...)
```

Không vẽ từng phép gán sau khi tạo như `entity.id = ...` hoặc `entity.status = ...`.

Phân loại đúng:

- DTO dùng để vận chuyển dữ liệu qua boundary/API.
- Entity là đối tượng persistence/domain phía backend.
- Model là đối tượng phía client nếu code định nghĩa như model.
- Result object không tự động trở thành DTO.

### Cập nhật state quan trọng

Giữ khi đó là kết quả nghiệp vụ hoặc trạng thái persistence quan trọng. Thể hiện bằng lời gọi tới Repository/DAO/Database hoặc một note ngắn.

Ví dụ:

- `markSyncSuccess(...)`
- `Persist RETRY_WAIT state`
- `SOS is active and pending synchronization.`

Không biến một phép gán nội bộ thành self-call giả.

## 10. `ref` và cách tách diagram

- Khi diagram quá dài, tách thành các sequence nhỏ theo trách nhiệm hoặc ranh giới nghiệp vụ.
- Diagram tổng chỉ thể hiện luồng chính và tham chiếu tới diagram chi tiết.
- Mỗi `ref` chỉ nên gọi đúng một diagram tại đúng vị trí luồng được tiếp tục.
- Không đặt bốn diagram khác nhau vào một `ref` nếu chúng không cùng được gọi tại vị trí đó.
- Độ dài/ngắn của khung `ref` không thay đổi ý nghĩa; participant mà khung phủ qua mới là phần cần được đọc đúng.
- Tên `ref` phải nhất quán với tên/số diagram và mục đích của diagram đó.
- Nếu vẽ UML thủ công, dùng frame có nhãn `ref`. Mermaid hiện không có UML `ref` fragment gốc, vì vậy dùng một `rect` trắng đen làm khung giống combined fragment và đặt note `ref` cùng tên diagram ở chính giữa khung.

Mẫu hiện dùng:

```mermaid
sequenceDiagram
    participant A
    participant B
    A->>B: 1.1 synchronize()
    rect rgb(255,255,255)
        Note over A,B: ref<br/>Diagram 2 - SOS API Synchronization
    end
```

## 11. Giao diện trình bày

- Chỉ dùng trắng và đen.
- Không dùng màu riêng cho participant, fragment, note hoặc message.
- Hộp participant và note phải là hình chữ nhật góc vuông, không bo tròn.
- Fragment border phải là nét liền.
- Call dùng nét liền; return dùng nét đứt.
- Lifeline vẫn dùng kiểu nét chuẩn của sequence diagram.
- Activation bar có nền trắng, viền đen.
- Không dùng icon hoặc ký hiệu trang trí không mang ý nghĩa UML.
- Stereotype phải xuất hiện trên mỗi class/participant phù hợp, ví dụ `<<boundary>>`, `<<service>>`, `<<repository>>`.
- Khi import vào draw.io, cần lưu ý style của shape trong draw.io có thể ghi đè theme Mermaid.

Cấu hình Mermaid chuẩn:

```yaml
config:
  theme: base
  look: classic
  sequence:
    actorMargin: 55
    messageMargin: 30
    mirrorActors: false
  themeVariables:
    background: "#ffffff"
    primaryColor: "#ffffff"
    secondaryColor: "#ffffff"
    tertiaryColor: "#ffffff"
    primaryTextColor: "#000000"
    textColor: "#000000"
    primaryBorderColor: "#000000"
    lineColor: "#000000"
    actorBkg: "#ffffff"
    actorBorder: "#000000"
    actorTextColor: "#000000"
    actorLineColor: "#000000"
    activationBkgColor: "#ffffff"
    activationBorderColor: "#000000"
    signalColor: "#000000"
    signalTextColor: "#000000"
    labelBoxBkgColor: "#ffffff"
    labelBoxBorderColor: "#000000"
    labelTextColor: "#000000"
    loopTextColor: "#000000"
    noteBkgColor: "#ffffff"
    noteTextColor: "#000000"
    noteBorderColor: "#000000"
  themeCSS: ".actor{rx:0!important;ry:0!important}.note{rx:0!important;ry:0!important}.loopLine,path.loopLine,line.loopLine,rect.loopLine,polygon.loopLine{stroke-dasharray:none!important;stroke-dashoffset:0!important;stroke-linecap:square!important}"
```

Khi stereotype bị draw.io hiểu nhầm là HTML, có thể mã hóa dấu ngoặc như sau:

```text
#60;#60;#8203;service#62;#62;<br/>:SosService
```

## 12. Quy tắc riêng rút ra từ luồng SOS

- Nhấn normal SOS và SOS shortcut không được gộp nếu code xử lý chúng khác nhau.
- Cancel countdown chỉ hủy giai đoạn đếm ngược; không phải stop một SOS đã active.
- Evidence recording có thể bắt đầu trong luồng kích hoạt, nhưng evidence chỉ được finalize/lưu khi `stopActiveSos()` gọi luồng stop-and-save.
- Nếu chưa dừng SOS thì không được vẽ là evidence đã lưu hoàn chỉnh.
- Nếu khởi tạo SOS thất bại sau khi recording đã bắt đầu, phải thể hiện lời gọi hủy recording nếu code có làm vậy.
- SOS phải được lưu local cùng queue item trước khi đồng bộ API nếu code là local-first.
- Không làm mất bản ghi pending; ID phải ổn định khi retry.
- Chỉ đánh dấu đồng bộ thành công sau khi backend tiếp nhận thành công và trả về dữ liệu cần thiết.
- Gửi SMS, gọi điện, ghi âm, gửi notification và background sync phải xuất hiện nếu chúng thực sự được kích hoạt trong phạm vi đang vẽ.
- Luồng chạy nền nên được tách diagram riêng và tham chiếu bằng `ref` tại nơi nó được khởi động.
- API success/failure phải được biểu diễn tại boundary HTTP; trạng thái người dùng thấy phải được biểu diễn tại UI/actor.
- Không dùng câu mơ hồ như `No new SOS` nếu ý thật là “trigger kết thúc trước khi lưu local”. Tên nhánh phải mô tả chính xác điều kiện hoặc kết quả.
- Không đặt một note lớn như `Header Idempotency-Key = request.id` nếu nó không cần cho việc đọc luồng. Nếu idempotency quyết định hành vi retry, ghi ngắn gọn ngay trong HTTP message.

## 13. Những lỗi cần tránh

- Vẽ theo suy đoán thay vì theo code.
- Bỏ nhánh cancel, failure, retry hoặc permission vì cho rằng đó không phải luồng chính.
- Vẽ evidence được lưu ngay lúc kích hoạt SOS.
- Dùng self-call cho phép gán biến.
- Vẽ self-call bằng nét đứt ở chiều gọi.
- Return bằng nét liền.
- Return từ helper nhưng không thể hiện phương thức ngoài tiếp tục hoặc return về caller.
- API trả thẳng cho actor, bỏ qua các lớp trung gian.
- Để activation bar treo, chồng sai hoặc không có message tạo activation.
- Gộp nhiều `ref` không liên quan trong cùng một khung.
- Thiếu stereotype như `<<boundary>>` hoặc `<<service>>`.
- Dùng sai loại đối tượng, ví dụ gọi model/result là DTO hoặc gọi SQLite là backend database.
- Dùng màu sắc mặc định của công cụ làm mất chuẩn trắng đen.
- Ghi quá nhiều mô tả nội bộ như “future starts but is not awaited” thay vì vẽ lời gọi và quan hệ thực tế.
- Đánh số nhảy cấp, trùng cho message không liên quan hoặc không cập nhật sau khi sửa luồng.

## 14. Quy trình thực hiện và rà soát

1. Xác định chính xác phạm vi use case.
2. Tìm điểm bắt đầu ở actor/UI.
3. Theo từng lời gọi thật qua Provider/Controller, Service, Repository, DAO, API và Database.
4. Ghi lại các giá trị return làm thay đổi nhánh.
5. Ghi lại các side effect nghiệp vụ quan trọng.
6. Xác định các nhánh `alt`, `opt`, `break`, `par` và `loop` từ code.
7. Tách diagram khi quá dài và đặt `ref` đúng vị trí gọi.
8. Thêm activation bar và đóng chúng theo return.
9. Đánh số lại toàn bộ message theo cấp gọi.
10. Chuẩn hóa stereotype, màu, góc hộp, nét call/return và fragment border.
11. Parse Mermaid để phát hiện lỗi cú pháp.
12. Soát lại từ UI đến điểm cuối và đi ngược theo return để phát hiện message hoặc activation bị thiếu.

## 15. Checklist trước khi chốt

- [ ] Phạm vi diagram được ghi rõ và không lẫn use case khác.
- [ ] Mọi participant đều tồn tại trong code hoặc nền tảng thực tế.
- [ ] Tên class, method, DTO/entity/model và database đúng với code.
- [ ] Mọi lời gọi chính đi đúng caller và callee.
- [ ] Thứ tự message đúng với code, kể cả tác vụ song song/chạy nền.
- [ ] Giá trị return quyết định nhánh đã được thể hiện.
- [ ] Return là nét đứt; call là nét liền.
- [ ] Self-call có hình chữ U và activation lồng đúng.
- [ ] Activation bar đều có điểm bắt đầu và kết thúc hợp lệ.
- [ ] `alt`, `opt`, `break`, `par`, `loop` dùng đúng nghĩa.
- [ ] Object quan trọng dùng create message; phép gán chi tiết đã được bỏ.
- [ ] State nghiệp vụ quan trọng được giữ, state nội bộ vụn vặt đã được bỏ.
- [ ] Mỗi `ref` trỏ tới đúng một diagram tại đúng vị trí.
- [ ] Số message liên tục, đúng cấp và không trùng sai.
- [ ] API success/failure đi ngược qua đúng các lớp và UI phản ánh kết quả cho actor.
- [ ] Diagram chỉ dùng trắng đen, hộp góc vuông và fragment border nét liền.
- [ ] Mermaid parse thành công.
- [ ] Đã đối chiếu lại toàn bộ với code sau lần chỉnh sửa cuối.

