# Bài thực hành 7 — Event-driven và Pub/Sub

MSSV đã điền trong code: DTC245200665. Mã bài nộp đầu tiên: 66501.

## RabbitMQ

RabbitMQ đang chạy trong Docker với cổng AMQP 5672 và trang quản trị 15672. Nếu container chưa chạy, khởi động theo hướng dẫn môn học:

    docker run --name edusubmit-rabbitmq --hostname rmq-DTC245200665 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management

Trang quản trị: http://localhost:15672 (guest / guest).

## Phần 2 — PubSubDemo

Solution: PubSubDemo/PubSubDemo.slnx

Build:

    dotnet build PubSubDemo/PubSubDemo.slnx

Mở các terminal riêng để chạy ba subscriber và publisher:

    dotnet run --project PubSubDemo/src/EventSubscriber -- "order.*"
    dotnet run --project PubSubDemo/src/EventSubscriber -- "user.*"
    dotnet run --project PubSubDemo/src/EventSubscriber -- "#"
    dotnet run --project PubSubDemo/src/EventPublisher

Kết quả cần thấy: order.* nhận 3 sự kiện, user.* nhận 2, # nhận 5. Các chế độ bổ sung:

    dotnet run --project PubSubDemo/src/EventPublisher -- dup
    dotnet run --project PubSubDemo/src/EventPublisher -- v2
    dotnet run --project PubSubDemo/src/EventPublisher -- order.created.v2

## Phần 3 — EduSubmit 7.3

Solution: EventDrivenNotificationSystem/EventDrivenNotificationSystem.slnx

Build:

    dotnet build EventDrivenNotificationSystem/EventDrivenNotificationSystem.slnx

Chạy các dịch vụ ở terminal riêng, theo thứ tự:

    dotnet run --project EventDrivenNotificationSystem/src/Submission.Api
    dotnet run --project EventDrivenNotificationSystem/src/Notification.Api
    dotnet run --project EventDrivenNotificationSystem/src/Grading.Worker
    dotnet run --project EventDrivenNotificationSystem/src/Submission.RealtimeClient

Submission.Api dùng cổng 5200; Notification.Api dùng cổng 5300. Client nộp bài qua REST, worker chấm bài rồi phát submission.graded, Notification.Api nhận sự kiện và gửi SignalR. Ca HTTP nằm trong EventDrivenNotificationSystem/requests.http. Sau khi nộp bài, sửa biến @id trong file requests.http thành mã bài vừa nhận nếu cần.

## Ảnh kết quả

- Ảnh/Phần 2 - PubSubDemo/P6-pubsub-topic-5-events.png — publisher và ba subscriber nhận đúng 5 sự kiện.
- Ảnh/Phần 3 - EduSubmit/E8-signalr-end-to-end.png — nộp bài, chấm điểm và nhận thông báo SignalR.
- Ảnh/Phần 4 - Phá thử/PT1-topic-wildcards.png — so sánh order.* và order.#.
- Ảnh/Phần 4 - Phá thử/PT2-notification-durable-queue.png — Notification.Api nhận lại sự kiện sau khi khởi động lại.
- Ảnh/Phần 4 - Phá thử/PT4-deduplicate-and-v2.png — bỏ qua EventId trùng và nhận sự kiện v2.

- Ảnh/Phần 1 - Chuẩn bị/P0-rabbitmq-running.png — RabbitMQ và các cổng đã chạy.

## Phần 5 — Bài tập mở rộng

Analytics.Worker nghe submission.received và submission.graded trên queue riêng, rồi in bộ đếm sự kiện. Notification.Api ghi mỗi thông báo đã xử lý vào EventDrivenNotificationSystem/notifications.jsonl. Ảnh chạy thật: Ảnh/Phần 5 - Bài tập/B7-analytics-jsonl.png.

Chạy Analytics.Worker cùng ba dịch vụ ở Phần 3:

    dotnet run --project EventDrivenNotificationSystem/src/Analytics.Worker

- Ảnh/Phần 4 - Phá thử/PT3-wrong-routing-key.png — sai routing key làm client hết thời gian chờ; source đã khôi phục về submission.graded.
