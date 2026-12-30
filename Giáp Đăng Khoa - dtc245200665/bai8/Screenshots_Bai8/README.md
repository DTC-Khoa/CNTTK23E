# Ảnh quá trình Bài 8

Các ảnh PNG được tạo từ kết quả build và HTTP response thu được khi chạy hai service .NET cục bộ.

1. `01-build.png` — build solution.
2. `02-khoi-dong.png` — log khởi động BackendWorker và WebApi.
3. `03-health-proxy.png` — health, readiness và gọi worker.
4. `04-idempotency.png` — gửi lặp cùng Idempotency-Key.
5. `05-retry-fault.png` — bật lỗi, quan sát HTTP 503 sau retry, khôi phục service.
6. `06-ket-qua-tong-hop.png` — tổng hợp kết quả.

Docker Compose chưa được chạy vì Docker daemon chưa hoạt động.
