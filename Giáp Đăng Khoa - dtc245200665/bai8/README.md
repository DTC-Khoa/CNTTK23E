# Bài 8 — Docker Compose và dịch vụ phân tán

Thư mục này triển khai phần `OpsDemo` trong hướng dẫn Bài 8, với MSSV `dtc245200665`.

## Thành phần

- `WebApi`: cổng 5100, nhận yêu cầu từ máy khách và gọi `BackendWorker` qua HTTP.
- `BackendWorker`: cổng 8080, cung cấp API công việc, lưu job trong bộ nhớ và hỗ trợ mô phỏng lỗi.
- `Shared`: dùng chung mã MSSV `dtc245200665` giữa hai dịch vụ.
- `compose.yaml`: chạy hai dịch vụ cùng mạng Compose. Trong container, WebApi gọi worker bằng tên DNS `backendworker`.
- Mỗi dịch vụ có `Dockerfile` nhiều giai đoạn dùng .NET 10.

## Chạy bằng Docker Compose

Mở Docker Desktop trước, sau đó chạy tại thư mục chứa `compose.yaml`:

```powershell
docker compose up -d --build
docker compose ps
```

Mở `requests.http` bằng REST Client trong VS Code và gửi từng request. Hoặc thử nhanh:

```powershell
Invoke-RestMethod http://localhost:5100/health
Invoke-RestMethod http://localhost:5100/health/ready
Invoke-RestMethod http://localhost:5100/api/status
Invoke-RestMethod http://localhost:5100/api/work
```

Gửi cùng một `Idempotency-Key` hai lần đến `POST /api/jobs`; worker chỉ giữ một job cho khóa đó. Dùng `/admin/fault` trên cổng 8080 để chuyển giữa `normal`, `fail`, `slow` và `lose-reply`, sau đó quan sát retry/timeout ở WebApi.

```powershell
docker compose logs -f
docker compose down
```

## Chạy không dùng Docker

Mở hai terminal tại thư mục này:

```powershell
dotnet run --project src/BackendWorker
```

```powershell
dotnet run --project src/WebApi
```

Địa chỉ API vẫn là `http://localhost:5100`; WebApi gọi worker tại `http://localhost:8080`.

## Giới hạn phần EduSubmit

Hướng dẫn Bài 8 yêu cầu chép và sửa mã `EduSubmit` từ Bài 7. Thư mục được cung cấp hiện không có solution Bài 7, vì vậy phần đó chưa được ghép vào đây. Cần mã nguồn Bài 7 để thêm health endpoint, Dockerfile và Compose mà vẫn giữ nguyên luồng nộp bài, worker và RabbitMQ hiện có.
