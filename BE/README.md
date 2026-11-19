# ART.BE

Backend của đồ án **ART**: giám sát và dự báo sự cố thiết bị mạng lõi từ log. Hệ thống nhận log từ thiết bị, cứ 5 phút gom cửa sổ log 15 phút, gọi AI server để dự báo, ghi kết quả, áp chính sách cảnh báo và đẩy sự kiện thời gian thực lên dashboard.

Công nghệ: .NET 8 (ASP.NET MVC + API), PostgreSQL (EF Core), Redis, RabbitMQ, MongoDB, SignalR, MinIO/S3.

## Luồng tổng quát
```
Thiết bị / Simulator → App (POST /api/ingest/logs) → MongoDB
JobRunner (cron 5 phút): đọc cửa sổ từ MongoDB → AI server (POST /forward)
   → Postgres (dự báo, chất lượng dữ liệu) → Redis → SignalR (/hubs/monitor) → Dashboard
Dashboard → REST (/api/alerts, /api/predictions, ...) → App → Postgres
```

## Cấu trúc
| Project | Vai trò |
|---|---|
| `ART.BE.App` | Web, API, trang quản trị, SignalR, scheduler/watchdog của job |
| `ART.BE.BL` | Entity, DTO, request, interface dịch vụ, `IWorker` |
| `ART.BE.DL` | `AppDbContext`, cấu hình EF, migration |
| `ART.BE.IL` | Cài đặt hạ tầng: Redis, RabbitMQ, MongoDB, JWT, MinIO, mail, AI client, suy luận |
| `ART.BE.JobRunner` | Tiến trình chạy job (có thể chạy nhiều bản); worker nằm trong `Workers/` |
| `ART.BE.Shared` | Tiện ích, exception, request chung |
| `ART.BE.Tests` | Test đơn vị |
| `ART.Simulator` | Công cụ demo giả lập thiết bị gửi log (không thuộc hệ thống theo báo cáo) |
| `deploy/`, `tools/` | Script và compose triển khai; script xử lý dataset |

Mô tả chi tiết từng tầng, luồng xử lý và cách mở rộng: `docs/PROJECT-STRUCTURE.md`.

## Tài liệu
| File | Nội dung |
|---|---|
| `docs/PROJECT-STRUCTURE.md` | Cấu trúc dự án và hướng dẫn phát triển tiếp |
| `docs/CONVENTIONS.md` | Quy ước tầng, đặt tên, quy trình thêm tính năng |
| `docs/DB-DESIGN.md` | Thiết kế CSDL miền giám sát và dự báo |
| `docs/API.md` | Danh sách API và hợp đồng với AI server |
| `docs/DASHBOARD-INTEGRATION.md` | Hướng dẫn tích hợp cho người làm dashboard |
| `docs/DEPLOY.md` | Triển khai CI/CD lên VPS và xử lý sự cố |
| `docs/DEMO-FLOW.md` | Luồng demo tổng quan và cách dựng một buổi demo |
| `ART.Simulator/README.md` | Cách dùng Simulator |

## Chạy trên máy dev
Yêu cầu: .NET 8 SDK, Postgres, Redis, RabbitMQ, MongoDB (chạy Mongo local bằng `docker compose --env-file .env -f deploy/docker-compose.mongo.local.yml up -d`), AI server truy cập được.

1. Sao chép `.env.example` thành `.env` rồi điền giá trị (không commit `.env`).
2. `dotnet run --project ART.BE.App`: tự migrate DB, tạo tài khoản Admin từ `BASE_ADMIN_*`.
3. `dotnet run --project ART.BE.JobRunner`: runner xử lý job.
4. Kiểm tra: `GET /health`.
5. Vào trang admin, tạo job `InferenceWorker` với cron `*/5 * * * *` để chạy chu kỳ suy luận (hoặc `POST /api/inference/run` để chạy tay một lần).
6. Muốn có dữ liệu demo: chạy `ART.Simulator` (xem README của nó).

Chạy test: `dotnet test ART.BE.sln`.

## Biến môi trường
Xem `.env.example` (nhóm bắt buộc, MinIO, AI server, MongoDB, suy luận). Redis dùng chung với app khác thì thêm `defaultDatabase=<số>` vào `BASE_REDIS_CONNECTION_STRING`. Sau reverse proxy đặt `TRUST_FORWARDED_HEADERS=true`.

## Triển khai
CI/CD bằng GitHub Actions trên nhánh `deploy_test` (App ở VPS chính, Runner và Simulator ở VPS worker). Chi tiết: `docs/DEPLOY.md`.

## Tính năng quản trị
- **Phân quyền**: action của API được quét vào bảng quyền khi app khởi động; cấp quyền theo vai trò ở trang Vai trò và quyền. Admin luôn toàn quyền; action mới mặc định chỉ Admin.
- **Tác vụ (job)**: tạo job theo cron ở trang Tác vụ. Có sẵn worker dọn dẹp `JobRunCleanupWorker`, `LocalLogCleanupWorker`, `StaleHostCleanupWorker` (tham số `keep` như `30d`, `12h`, `90m`; `dryRun` để chạy thử). Thêm worker: tạo class implement `IWorker` trong `JobRunner/Workers/`, khai báo `Parameters` để giao diện dựng form.
- **Truy cập và bảo mật** (`/admin/traffic`): thống kê lượt xem trang và request API (Redis), chặn IP (bảng `BlockedIps`), giới hạn request mỗi phút theo IP và tự khóa tạm khi vượt. Thêm IP của bạn vào danh sách trắng. Request API của tài khoản Admin không tính vào thống kê.
- **Nhật ký hệ thống** (`/admin/logs`): xem log App, nhật ký thao tác (`logs/audit-*.log`) và log của các runner (runner tự đẩy `logs/app-*.log` lên MinIO mỗi phút); lọc theo mức/từ khóa, theo dõi trực tiếp, tải về, dọn log cũ.
- **Theo dõi demo** (`/admin/monitor`): xem luồng dữ liệu vào Mongo và chu kỳ suy luận gần nhất.

Log từng lần chạy job được lưu local rồi đẩy lên MinIO khi xong (đặt vòng đời hết hạn cho bucket trên MinIO).
