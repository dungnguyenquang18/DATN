# ART.BE

Bộ khung .NET 8: ASP.NET MVC + API, Postgres (EF Core), Redis, RabbitMQ, SignalR, MinIO/S3.

## Cấu trúc
Quy ước chi tiết và cách thêm tính năng mới: xem `CONVENTIONS.md`. Thiết kế CSDL miền giám sát/dự báo: xem `docs/DB-DESIGN.md`; API: xem `docs/API.md`.
- `App`: web + API + trang quản trị, scheduler/watchdog của job
- `BL`: entity, DTO, interface dịch vụ, `IWorker`
- `DL`: DbContext, cấu hình EF, migration
- `IL`: Redis, RabbitMQ, JWT, MinIO, mail, file
- `JobRunner`: tiến trình chạy job (có thể chạy nhiều bản), worker nằm trong `Workers/`
- `Shared`: tiện ích, exception, request chung

## Chạy
1. Sao chép `.env.example` thành `.env` và điền giá trị.
2. `dotnet run --project ART.BE.App` (tự migrate DB, tạo tài khoản Admin từ `BASE_ADMIN_*`).
3. `dotnet run --project ART.BE.JobRunner` để có runner xử lý job.
4. Kiểm tra sống: `GET /health`.

## Thêm worker
Tạo class implement `IWorker` trong `JobRunner/Workers/` (tự đăng ký, hiện trong form tạo job). Khai báo `Parameters` để UI dựng form. Có sẵn worker dọn dẹp: `JobRunCleanupWorker`, `LocalLogCleanupWorker`, `StaleHostCleanupWorker` (tham số `keep` như `30d`, `12h`, `90m`; `dryRun` để chạy thử).

## Phân quyền
Action của API được quét vào bảng quyền khi app khởi động; cấp quyền theo vai trò ở trang Vai trò và quyền. Admin luôn toàn quyền. Action mới mặc định bị chặn với mọi vai trò trừ Admin.

## Đổi tên sang dự án mới
`./rename-project.ps1 -New Ten.DuAn` trên bản sao đã commit, xóa bin/obj, build lại.
Sau khi đổi tên nên xóa thư mục `Migrations` cũ và tạo lại một migration gốc:
`dotnet ef migrations add Init -p <DL> -s <DL>` (DB mới).

## Biến môi trường chính
Xem `.env.example`. Log job lưu local rồi đẩy lên MinIO khi xong (đặt vòng đời hết hạn cho bucket trên MinIO); nhật ký thao tác ở `logs/audit-*.log`.

## Truy cập và bảo mật
Trang `/admin/traffic`: thống kê lượt xem trang/request API (Redis), chặn IP (bảng `BlockedIps`), giới hạn request mỗi phút theo IP và tự khóa tạm khi vượt. Thêm IP của bạn vào danh sách trắng. Sau reverse proxy đặt `TRUST_FORWARDED_HEADERS=true`.

## Nhật ký hệ thống
Trang `/admin/logs`: xem log App, nhật ký thao tác và log của các runner (runner tự đẩy `logs/app-*.log` lên MinIO mỗi phút), lọc theo mức/từ khóa, theo dõi trực tiếp, tải về, dọn log cũ. Các trang thống kê (Tổng quan, Truy cập và bảo mật, Host tác vụ) có liên kết nhảy tới log quanh thời điểm lỗi.

Ghi chú: request API của tài khoản Admin không tính vào thống kê lưu lượng (tránh nhiễu do trang quản trị tự làm mới).
