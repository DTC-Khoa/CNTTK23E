# Bài kiểm tra số 2 — Đề 7: Điều chuyển sách

Giải nén toàn bộ gói rồi mở Test02Starter.slnx. Viết bài trong ba project Client, Server và Worker theo mã đề được giao. Tự chọn vị trí, tạo hợp đồng .proto và cấu hình sinh mã cho máy khách và máy chủ.

Máy cần có .NET 10 SDK và RabbitMQ đang chạy trên localhost. Trong thư mục chứa solution, khôi phục và build:

    dotnet restore Test02Starter.slnx
    dotnet build Test02Starter.slnx --no-restore

NuGet sử dụng thư mục `offline-feed` đi kèm.

## Chạy ứng dụng

Mở ba terminal tại thư mục solution. Khởi động worker trước để nó tạo queue và chờ phiếu:

```powershell
dotnet run --project Worker
```

Khởi động máy chủ gRPC trong terminal thứ hai:

```powershell
dotnet run --project Server
```

Máy chủ lắng nghe HTTP/2 tại `http://localhost:5001`. Từ terminal thứ ba, nhập dữ liệu tương tác:

```powershell
dotnet run --project Client
```

Hoặc truyền tên sách và số lượng trên dòng lệnh:

```powershell
dotnet run --project Client -- "Dế Mèn phiêu lưu ký" 3
```

Client chờ tối đa 3 giây cho RPC. Server trả `InvalidArgument` khi tên sách rỗng hoặc số lượng nhỏ hơn 1. Phiếu hợp lệ được gửi dưới dạng JSON qua default exchange với routing key `library.transfers`; worker in nội dung rồi ack. JSON không hợp lệ bị loại bỏ với `requeue=false`.

Các biến môi trường `RABBITMQ_HOST`, `RABBITMQ_PORT`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` cấu hình RabbitMQ. `GRPC_PORT` đổi cổng server, còn `GRPC_ADDRESS` đổi địa chỉ client.
