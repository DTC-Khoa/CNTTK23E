# Bai thuc hanh 7

MSSV dung trong hai ung dung: DTC245200665. Ma bai nop dau tien la 66501.

## Phan 2 - PubSubDemo

Solution tai PubSubDemo. Chay RabbitMQ qua Docker truoc, sau do mo terminal rieng cho moi tien trinh:

    dotnet build PubSubDemo/PubSubDemo.slnx
    dotnet run --project PubSubDemo/src/EventSubscriber -- "order.*"
    dotnet run --project PubSubDemo/src/EventSubscriber -- "user.*"
    dotnet run --project PubSubDemo/src/EventSubscriber -- "#"
    dotnet run --project PubSubDemo/src/EventPublisher

Kiem tra chong trung va version:

    dotnet run --project PubSubDemo/src/EventPublisher -- dup
    dotnet run --project PubSubDemo/src/EventPublisher -- v2

## Phan 3 - EduSubmit 7.3

Solution tai EventDrivenNotificationSystem. Chay bon tien trinh o bon terminal:

    dotnet build EventDrivenNotificationSystem/EventDrivenNotificationSystem.slnx
    dotnet run --project EventDrivenNotificationSystem/src/Submission.Api
    dotnet run --project EventDrivenNotificationSystem/src/Notification.Api
    dotnet run --project EventDrivenNotificationSystem/src/Grading.Worker
    dotnet run --project EventDrivenNotificationSystem/src/Submission.RealtimeClient

API dung cong 5200, Notification.Api dung cong 5300. Cac ca HTTP nam trong EventDrivenNotificationSystem/requests.http.

## Anh minh chung

Anh chup man hinh theo phan nam trong:
- Anh/Phan 2 - PubSubDemo
- Anh/Phan 3 - EduSubmit
- Anh/Phan 4 - Pha thu
