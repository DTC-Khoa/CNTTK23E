# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service

- **Sinh viên:** Giáp Đăng Khoa
- **MSSV:** `dtc245200665`
- **Thư mục:** `Giáp Đăng Khoa - dtc245200665/Bai6`

## 1. Giới thiệu

Bài 6 áp dụng mô hình trao đổi thông điệp bất đồng bộ **Producer – RabbitMQ (Queue) – Consumer (Worker Service)** để tách khâu **tiếp nhận yêu cầu (nhanh)** ra khỏi khâu **xử lý tốn thời gian (chậm)**:

- **Phần 2 (`TaskQueueDemo`):** Demo nền tảng RabbitMQ với `MessageSender` (Producer) và `TaskProcessor` (Worker Service kế thừa `BackgroundService`), thực hành khai báo hàng đợi bền vững (`durable: true`), tuần tự hóa JSON UTF-8, `BasicPublishAsync`, `AsyncEventingBasicConsumer`, cơ chế xác nhận `BasicAckAsync` / `BasicNackAsync` (3 trường hợp: thành công, lỗi tạm thời `requeue: true`, thông điệp hỏng `requeue: false`), `BasicQosAsync` (`prefetchCount = 1`) và tự phục hồi kết nối (`AutomaticRecoveryEnabled = true`).
- **Phần 3 (`AsyncQueueSubmissionSystem`):** Chuyển chức năng chấm bài của **EduSubmit** sang xử lý nền thông qua hàng đợi `edusubmit.grading.jobs`: `Submission.Api` tiếp nhận bài nộp, lưu trạng thái `Processing`, đẩy `GradingJobMessage` vào RabbitMQ và trả ngay `202 Accepted`; `Grading.Worker` nhận thông điệp, chấm điểm mô phỏng 2 giây rồi mới gọi `BasicAckAsync`.

### Danh sách 4 project trong bài nộp

Giải pháp tổng `Bai6.slnx` gồm chính xác **4 project** (hợp đồng dùng chung được liên kết qua thư mục `Shared/`):

| Phần | Project | Vai trò | Đường dẫn |
|---|---|---|---|
| Phần 2 | `MessageSender` | Console Producer gửi `TaskMessage` vào `demo.task.queue` | `TaskQueueDemo/src/MessageSender` |
| Phần 2 | `TaskProcessor` | Worker Service (`BackgroundService`) nhận việc, ACK/NACK & Prefetch | `TaskQueueDemo/src/TaskProcessor` |
| Phần 3 | `Submission.Api` | Web API nhận bài (`POST /api/submissions` → `202`), publish RabbitMQ | `AsyncQueueSubmissionSystem/src/Submission.Api` |
| Phần 3 | `Grading.Worker` | Console Worker nhận `edusubmit.grading.jobs`, chấm bài và ACK | `AsyncQueueSubmissionSystem/src/Grading.Worker` |

---

## 2. Hướng dẫn chạy hệ thống và kiểm thử

### Bước 1: Khởi chạy RabbitMQ bằng Docker

```powershell
docker run -d --name edusubmit-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

- Cổng AMQP: `5672`
- Giao diện quản trị: `http://localhost:15672` (tài khoản mặc định: `guest` / `guest`)

### Bước 2: Build toàn bộ solution

```powershell
dotnet build Bai6.slnx
```

### Bước 3: Chạy Phần 2 (`TaskQueueDemo`)

```powershell
# Cửa sổ 1: gửi 5 thông điệp khi chưa bật worker (Ready = 5)
dotnet run --project TaskQueueDemo/src/MessageSender -- 5

# Cửa sổ 2: bật Worker W1
dotnet run --project TaskQueueDemo/src/TaskProcessor

# Cửa sổ 3 (tùy chọn): bật thêm Worker W2 để chia sẻ công việc
dotnet run --project TaskQueueDemo/src/TaskProcessor -- --Worker:Name=W2

# Thử lỗi tạm thời (requeue=true) và thông điệp hỏng (requeue=false)
dotnet run --project TaskQueueDemo/src/MessageSender -- 1 tam-thoi
dotnet run --project TaskQueueDemo/src/MessageSender -- hong
dotnet run --project TaskQueueDemo/src/MessageSender -- 3 gap 3
```

### Bước 4: Chạy Phần 3 (`AsyncQueueSubmissionSystem`)

```powershell
# Cửa sổ 1: chạy Submission.Api tại http://localhost:5000
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api --urls http://localhost:5000

# Cửa sổ 2: chạy Grading.Worker
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

Dùng file [`requests.http`](requests.http) bằng **REST Client** trong VS Code để kiểm thử đầy đủ 9 ca.

---

## 3. Ba câu giải thích trọng tâm

### Câu 1: Tại sao API trả `202 Accepted` thay vì chờ chấm bài xong mới trả `200 OK`?
- Nếu API chấm bài đồng bộ ngay trong HTTP request (như hàm `Grade()` mất 2 giây – 2 phút), người dùng phải chờ toàn bộ thời gian xử lý, kết nối HTTP bị giữ mở dễ gây nghẽn luồng và hết giờ chờ (timeout) khi hàng trăm sinh viên nộp cùng lúc trước hạn chót.
- Trả về **`202 Accepted`** kèm `submissionId`, `status: "Processing"` và `Location` / `statusUrl` thể hiện đúng ngữ nghĩa thiết kế bất đồng bộ: API đã tiếp nhận hợp lệ và đẩy việc vào hàng đợi RabbitMQ (chỉ mất vài mili-giây), còn khâu chấm bài nặng được chuyển cho `Grading.Worker` xử lý ở tiến trình nền.

### Câu 2: Khi `Grading.Worker` tắt trong lúc nhiều sinh viên nộp bài, bài nộp được lưu ở đâu và xử lý thế nào khi worker bật lại?
- `Submission.Api` vẫn hoạt động bình thường và trả `202 Accepted`. Thông điệp `GradingJobMessage` được xuất bản với `Persistent = true` vào hàng đợi bền vững `edusubmit.grading.jobs` (`durable: true`) nằm trên broker **RabbitMQ**.
- Trên trang quản trị RabbitMQ, các bài nộp này nằm ở trạng thái **`Ready`** (ví dụ nộp 3 bài khi worker tắt → `Ready = 3, Unacked = 0`), không bị mất kể cả khi khởi động lại broker.
- Khi bật lại `Grading.Worker`, RabbitMQ tự động đẩy lần lượt từng thông điệp từ `Ready` sang worker để chấm bù và chỉ xóa khỏi hàng đợi sau khi worker gửi `BasicAckAsync`.

### Câu 3: Khi chạy 3 worker cùng lúc và gửi 10 bài, các bài được chia ra sao? Một bài có thể được xử lý lại không?
- Khi 3 worker (`W1`, `W2`, `W3`) cùng đăng ký consumer trên một hàng đợi `edusubmit.grading.jobs`, RabbitMQ áp dụng mô hình **competing consumers**: **mỗi thông điệp chỉ được giao cho duy nhất một worker** tại một thời điểm (kết hợp `BasicQosAsync` với `prefetchCount = 1`, worker nào rảnh xong việc mới nhận tiếp). Do đó 10 bài được chia đều (ví dụ 3 / 4 / 3), không chạy trùng trong điều kiện bình thường.
- Tuy nhiên, vì worker dùng `autoAck: false` và chỉ gọi `BasicAckAsync` **sau khi** chấm xong, nếu một worker nhận bài rồi bị sập/dừng giữa chừng trước khi ACK, RabbitMQ phát hiện kênh đóng và tự động chuyển thông điệp đó từ `Unacked` quay về `Ready` để giao lại cho worker khác (với cờ `Redelivered = true`). Đây là cơ chế đảm bảo giao hàng ít nhất một lần (**at-least-once delivery**), nên một bài vẫn có thể được xử lý lại nếu worker gặp sự cố giữa chừng trước khi ACK.

---

## 4. Luồng xử lý 5 bước của EduSubmit

```mermaid
sequenceDiagram
    autonumber
    actor SV as Sinh viên (Client)
    participant API as Submission.Api (Producer)
    participant RMQ as RabbitMQ (edusubmit.grading.jobs)
    participant W as Grading.Worker (Consumer)

    SV->>API: 1. POST /api/submissions (JSON)
    API->>API: 2. Kiểm tra dữ liệu, cấp submissionId, lưu Processing
    API->>RMQ: 3. Publish GradingJobMessage (Persistent=true)
    API-->>SV: HTTP 202 Accepted + Location + statusUrl
    RMQ->>W: 4. Deliver thông điệp cho Worker đang rảnh (Unacked=1)
    W->>W: 5. Chấm điểm Grade() (2s)
    W-->>RMQ: BasicAckAsync(deliveryTag) -> Broker xóa thông điệp
```

1. **Sinh viên gửi `POST /api/submissions`** kèm `assignmentId`, `studentId`, `answerText`, `priority`.
2. **`Submission.Api` kiểm tra dữ liệu đầu vào** (trả `400` nếu thiếu dữ liệu hoặc `priority` ngoài `1..3`), cấp `submissionId` tăng dần an toàn luồng (`Interlocked.Increment`) và lưu trạng thái `"Processing"` trong `SubmissionStore`.
3. **`Submission.Api` đóng gói `GradingJobMessage` và publish vào RabbitMQ** qua `RabbitMqPublisher` (`exchange: ""`, `routingKey: "edusubmit.grading.jobs"`, `ContentType: "application/json"`, `MessageId`, `Persistent = true`), sau đó trả ngay **`202 Accepted`**.
4. **RabbitMQ giao thông điệp cho `Grading.Worker`** thông qua `AsyncEventingBasicConsumer` (`autoAck: false`). Trong thời gian worker đang giữ để xử lý, thông điệp chuyển từ `Ready` sang `Unacked`.
5. **`Grading.Worker` chấm bài và gọi `BasicAckAsync`** sau khi hàm `Grade()` và mô phỏng xử lý 2 giây hoàn tất, in log `Da cham submission ...`, lúc này RabbitMQ mới xóa thông điệp khỏi hàng đợi.

---

## 5. Giải thích trạng thái `Ready` và `Unacked`

- **`Ready`:** Số lượng thông điệp đang nằm chờ trong hàng đợi trên RabbitMQ, chưa được giao cho bất kỳ consumer nào.
- **`Unacked` (Unacknowledged):** Số lượng thông điệp RabbitMQ đã giao cho một consumer (với `autoAck: false`), nhưng consumer đó chưa gửi xác nhận `BasicAckAsync` hoặc từ chối `BasicNackAsync`.
- **Diễn biến trạng thái:**
  - *Trước khi worker bật (hoặc khi worker bận):* Producer gửi bài → `Ready` tăng lên (ví dụ `Ready = 5, Unacked = 0`).
  - *Trong lúc worker đang xử lý:* Worker nhận việc → `Ready` giảm 1, `Unacked` tăng 1 (mỗi worker giữ tối đa `prefetchCount = 1` việc `Unacked`).
  - *Sau khi worker hoàn thành và gọi `BasicAckAsync`:* `Unacked` giảm về `0`, thông điệp bị xóa khỏi hàng đợi (`Total = 0`). Nếu worker bị lỗi trước khi ACK mà không NACK, thông điệp kẹt ở `Unacked = 1` cho đến khi kết nối đóng.

---

## 6. Kết quả thực nghiệm các bài tập (BT1 – BT4)

### BT1 – Bổ sung `Priority` và kiểm tra đầu vào
- Đã thêm `int Priority = 1` vào cuối record `SubmitAssignmentRequest` và `GradingJobMessage` trong `AsyncQueueSubmissionSystem/Shared/Messages.cs` để giữ tương thích ngược.
- **Trước khi thêm validation (ảnh `PT1.png`):** Khi gửi `POST` thiếu `answerText`, `Submission.Api` vẫn trả `202 Accepted` và đẩy job vào queue; `Grading.Worker` ném `NullReferenceException` trước bước ACK làm thông điệp bị kẹt ở `Unacked = 1`.
- **Sau khi hoàn thiện BT1 (ảnh `PT2.png`):** `Submission.Api` kiểm tra ngay ở cửa vào: thiếu `StudentId`/`AnswerText` hoặc `Priority` ngoài khoảng `1..3` → trả **`400 Bad Request`** (không đẩy vào RabbitMQ). Yêu cầu hợp lệ với `priority = 3` → trả `202 Accepted`, và `Grading.Worker` in đúng `priority=3` trong log.
- *Lưu ý:* Trường `Priority` trong phạm vi bài này dùng để truyền qua thông điệp và hiển thị trong log; RabbitMQ chỉ sắp xếp thứ tự ưu tiên thực sự trong queue nếu khai báo thêm tham số `x-max-priority`.

### BT2 – Ba Worker (`W1`, `W2`, `W3`) xử lý mười bài nộp

Chạy đồng thời 3 tiến trình `Grading.Worker` (`WORKER_NAME=W1`, `W2`, `W3`, `prefetch=1`, `delay=2s`) và gửi 10 bài nộp liên tiếp (`1001` → `1010`). Trạng thái hàng đợi giữa lúc đang chạy ghi nhận `Ready = 3, Unacked = 3, Consumers = 3`, tổng thời gian hoàn tất cả 10 bài là **9,0 giây** (so với ~20 giây nếu chỉ dùng 1 worker).

| Worker | Các submission đã xử lý (chạy thực tế) | Tổng |
|---|---|---|
| `W1` | `1002`, `1005`, `1008` | 3 |
| `W2` | `1001`, `1004`, `1007`, `1010` | 4 |
| `W3` | `1003`, `1006`, `1009` | 3 |
| **Tổng** | **Không trùng, không sót** | **10** |

**Giải thích cơ chế Competing Consumers:** Cả 3 worker cùng lắng nghe trên cùng một hàng đợi `edusubmit.grading.jobs`. RabbitMQ điều phối theo kiểu cạnh tranh (competing consumers): mỗi thông điệp chỉ được giao cho đúng một worker đang rảnh, nhờ đó các worker chia nhau gánh tải và có thể mở rộng thêm worker mà không phải sửa mã nguồn API.

### BT3 – Worker bị dừng trước khi ACK

Thực nghiệm đặt `GRADING_DELAY_SECONDS=10` trên `W1`:
1. Gửi submission `#1011` (`SV777`), `W1` nhận bài và đang chấm (`Ready = 0, Unacked = 1`).
2. Dừng cưỡng bức tiến trình `W1` trước khi hết 10 giây (chưa kịp gọi `BasicAckAsync`).
3. RabbitMQ phát hiện kết nối AMQP của `W1` bị ngắt nên đưa thông điệp `#1011` từ `Unacked` quay trở lại hàng đợi (`Ready = 1, Unacked = 0`).
4. Khởi động `W2`: `W2` lập tức nhận lại `#1011` kèm cờ **`GIAO LAI`** (`ea.Redelivered == true`), chấm xong điểm `score=8` và gọi `BasicAckAsync` (`Ready = 0, Unacked = 0`).

![BT3 - Worker bị dừng trước ACK và giao lại cho W2](anh/BT3.png)

**Giải thích:** Nhờ tắt tự động xác nhận (`autoAck: false`) và chỉ ACK sau khi làm xong, hệ thống đạt bảo đảm **at-least-once**: không làm mất bài nộp khi worker sập giữa chừng.

### BT4 – Thí nghiệm `Notification.Worker` cùng nghe một hàng đợi

Chạy đồng thời `Grading.Worker` (`W1`, `WORKER_ROLE=Grading`) và `Notification.Worker` (`WORKER_ROLE=Notification`, ghi log thông báo) trên cùng hàng đợi `edusubmit.grading.jobs`, sau đó gửi 4 bài nộp (`1001` → `1004`):
- **Kết quả thực tế (ảnh `PT4a.png`):**
  - `W1` chỉ nhận và chấm **1 bài** (`#1001`).
  - `Notification.Worker` nhận và ghi nhật ký **3 bài còn lại** (`#1002`, `#1003`, `#1004`).
  - Các bài `#1002`, `#1003`, `#1004` bị `Notification` lấy mất và ACK nên `Grading.Worker` không bao giờ nhận được để chấm!
- **Giải thích:** Một hàng đợi RabbitMQ có nhiều consumer hoạt động theo cơ chế **competing consumers** (chia việc), **không phải publish/subscribe**. Mỗi thông điệp chỉ giao cho 1 consumer nên 2 dịch vụ khác nghiệp vụ không thể dùng chung một queue.
- **Đề xuất giải pháp:** Sử dụng **Fanout Exchange** (ví dụ exchange `edusubmit.submission.events` kiểu `fanout`), trong đó `Grading.Worker` dùng queue riêng `edusubmit.grading.jobs` và `Notification.Worker` dùng queue riêng `edusubmit.notifications` cùng bind vào Fanout Exchange. Khi có sự kiện mới, RabbitMQ sẽ sao chép thông điệp tới cả hai hàng đợi để mỗi dịch vụ đều nhận đủ 100% thông điệp.

---

## 7. Bảng phá thử (dự đoán trước – chạy thật để đối chiếu)

| Thao tác | Dự đoán | Kết quả thực tế | Giải thích | Ảnh minh chứng |
|---|---|---|---|---|
| **PT1:** `POST /api/submissions` thiếu `answerText` (bản cơ sở trước BT1) | API có thể vẫn nhận và worker sẽ lỗi khi xử lý `AnswerText` rỗng/null | API trả **`202 Accepted`** (`#1002`); `Grading.Worker` ném `NullReferenceException` trước bước ACK; queue kẹt **`Ready=0, Unacked=1`** | Phiên bản cơ sở chưa kiểm tra đầu vào tại API; ngoại lệ xảy ra trong `ReceivedAsync` trước `BasicAckAsync` khiến broker giữ mãi ở `Unacked`. Sau khi bổ sung BT1, API trả ngay **`400 Bad Request`** | ![PT1](anh/PT1.png) |
| **PT2:** `POST /api/submissions` với JSON sai định dạng `{ abc` (kèm kiểm tra BT1 `priority=9` và thiếu `answerText`) | Minimal API từ chối parse JSON và trả `400 Bad Request`, không có message vào queue | API trả **`400 BadRequest`** ngay lập tức, `edusubmit.grading.jobs` giữ nguyên `0`; sau BT1, thiếu `answerText` và `priority=9` đều trả `400` | Lỗi cú pháp JSON bị tầng model binding của ASP.NET Core chặn trước khi vào handler nên không gọi `RabbitMqPublisher` | ![PT2](anh/PT2.png) |
| **PT3a:** Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi `POST /api/submissions` | API không kết nối được cổng 5672 và trả lỗi 500 | API trả **`HTTP 500 InternalServerError`** sau ~4,6s kèm ngoại lệ **`BrokerUnreachableException`** (`SocketException 10061`: connection refused) | Vì API phụ thuộc broker ở bước publish; khi RabbitMQ tắt hoàn toàn, kết nối TCP tới `127.0.0.1:5672` bị từ chối ngay | ![PT3a](anh/PT3a.png) |
| **PT3b:** Tạm dừng RabbitMQ (`docker pause edusubmit-rabbitmq`) rồi `POST /api/submissions` | Request bị treo chờ phản hồi AMQP cho đến khi hết giờ chờ | Request treo cho đến khi **hết giờ chờ (Timeout)** sau 20,1s (`The operation has timed out`) | Tiến trình RabbitMQ bị đóng băng nên cổng TCP vẫn mở nhưng không phản hồi AMQP handshake/publish, làm phía gọi bị treo tới khi timeout | ![PT3b](anh/PT3b.png) |
| **PT4a:** Chạy `Notification.Worker` và `Grading.Worker` nghe chung queue `edusubmit.grading.jobs`, gửi 4 bài | Hai worker chia nhau 4 bài thay vì cả hai cùng nhận đủ 4 bài | `W1` chỉ chấm `#1001`; `Notification` lấy `#1002`, `#1003`, `#1004` | Một queue duy nhất chia đều/cạnh tranh thông điệp cho các consumer (`competing consumers`), cần tách queue + dùng Fanout Exchange | ![PT4a](anh/PT4a.png) |
| **PT4b:** Đổi tên queue ở worker thứ hai thành `edusubmit.notifications` | RabbitMQ tự tạo 2 queue riêng biệt; worker ở queue mới chờ mãi | Trên RabbitMQ Management hiện 2 queue riêng (`edusubmit.grading.jobs` và `edusubmit.notifications`); `W1` chấm cả `#1005`, `#1006`, còn `W-SaiQueue` ngồi chờ mãi | `QueueDeclareAsync` mang tính idempotent: đổi tên queue sẽ tạo một hàng đợi độc lập hoàn toàn mới không nhận message từ producer cũ | ![PT4b](anh/PT4b.png) |

---

## 8. Tổng hợp ảnh minh chứng chạy thực tế

### Phần 2 – `TaskQueueDemo` (`CD1.png`)
`MessageSender` gửi 5 thông điệp vào `demo.task.queue`, `TaskProcessor` (`W1`) nhận, xử lý từng việc 2 giây và ACK sạch về `Ready = 0, Unacked = 0`:

![CD1 - TaskQueueDemo](anh/CD1.png)

### Phần 3 – `EduSubmit` (`CD2.png`)
`Submission.Api` trả `202 Accepted` kèm `Location: /api/submissions/1001`, `GET` trạng thái `200`/`404`, `Grading.Worker` chấm bài thành công `score=8`, queue về `0`:

![CD2 - EduSubmit](anh/CD2.png)

### Toàn bộ ảnh phá thử (`PT1` – `PT4b`)

- **PT1 – Thiếu `answerText` ở bản cơ sở (202 → Worker lỗi, `Unacked = 1`):**
  ![PT1 - Thiếu answerText bản cơ sở](anh/PT1.png)

- **PT2 – JSON sai định dạng `{ abc` trả `400` & kiểm tra BT1 (`priority=9` → 400, `priority=3` → 202):**
  ![PT2 - JSON sai định dạng và BT1 validation](anh/PT2.png)

- **PT3a – Tắt RabbitMQ (`docker stop`) rồi `POST` → HTTP 500 `BrokerUnreachableException`:**
  ![PT3a - Tắt RabbitMQ](anh/PT3a.png)

- **PT3b – Tạm dừng RabbitMQ (`docker pause`) rồi `POST` → Timeout:**
  ![PT3b - Tạm dừng RabbitMQ](anh/PT3b.png)

- **PT4a – `Notification.Worker` và `Grading.Worker` nghe chung queue (chia nhau 4 bài):**
  ![PT4a - Nghe chung queue](anh/PT4a.png)

- **PT4b – Đổi tên queue ở worker thành `edusubmit.notifications` (hai queue tách biệt):**
  ![PT4b - Đổi tên queue](anh/PT4b.png)
