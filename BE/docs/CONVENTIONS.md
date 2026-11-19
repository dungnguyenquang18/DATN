# Quy ước cấu trúc và cách thêm tính năng

Tổng quan hệ thống và bản đồ thư mục: xem `PROJECT-STRUCTURE.md`.

## Tầng và hướng phụ thuộc
```
Shared  <-  BL  <-  DL  <-  IL  <-  App / JobRunner
```
- **Shared**: tiện ích thuần, exception, request/response chung. Không biết gì về DB hay framework web.
- **BL**: entity, DTO, request, **interface** dịch vụ, enum, hằng số khóa cấu hình. Không phụ thuộc EF/Redis/HTTP.
- **DL**: `AppDbContext`, cấu hình EF (`IEntityTypeConfiguration`), migration, repository/UnitOfWork.
- **IL**: cài đặt hạ tầng và dịch vụ cần hạ tầng (JWT, Mail, RabbitMQ, Storage, Redis, MongoDB, AI server, suy luận, phân quyền, dịch vụ nền Job, thống kê lưu lượng, dashboard, đọc log...). Đăng ký DI trong `DI.cs`.
- **App**: chỉ có controller mỏng, view, filter/middleware phụ thuộc HTTP (`Middlewares/`, `Filters/`), `Security/` (quét/giải quyết quyền theo MVC), `HealthChecks/`, `Hubs/`, `Program.cs`. Dịch vụ nền (scheduler, watchdog) và `PermissionService` nằm ở IL.
- **JobRunner**: tiến trình chạy job, worker trong `Workers/`.

Controller không dùng `AppDbContext` trực tiếp: đi qua interface dịch vụ ở BL (ví dụ `ITrafficAdminService`, `IDashboardService`, `ISettingService`). Ngoại lệ còn lại: `EnumsController` (tra danh sách vai trò) và `HealthChecks/HealthCheck` (kiểm tra DB/Redis).

Thống kê lưu lượng và đọc log nằm ở IL (`IL/Traffic`, `IL/SystemLogs`); App chỉ giữ `TrafficMiddleware` và `AuditFilter` vì phụ thuộc HTTP.

## Cấu trúc một Context (BL)
```
BL/<Name>Context/
  DTOs/        kiểu trả về cho client
  Entities/    entity (kế thừa BaseEntity)
  Enums/
  Mappings/    cấu hình Mapster
  Requests/    kiểu nhận từ client
  Services/    interface (I<Name>Service) ; Impl/ cho cài đặt chỉ cần BL+DL
  Utils/       hằng số, khóa cấu hình
```
Context hiện có: Identity, Job, System, Resource, Device, Model, Inference (ba context cuối: xem `DB-DESIGN.md`).

## Đặt tên
- Interface `I<Name>Service`, cài đặt `<Name>Service`. Request `<Action><Name>Request`. DTO `<Name>Dto`.
- Controller API: `Controllers/Api/<Name>Controller`, route `api/<name>`. Controller trang quản trị: `Controllers/AdminController` + `Views/Admin/<Page>.cshtml` + `wwwroot/js/<page>.js`.
- Khóa Settings: `UPPER_SNAKE_CASE`, khai báo hằng trong `BL/*/Utils/*ConfigKeys.cs`.
- Khóa Redis: `<tính-năng>:<loại>:<định-danh>` (vd `traffic:h:2026110512`). Luôn đặt TTL.
- Thời gian lưu và bucket thống kê: UTC; client gửi `tz` (phút lệch) khi cần hiển thị giờ local.

## Thêm một tính năng mới
1. **Entity** trong `BL/<Ctx>/Entities` + config EF trong `DL` + migration:
   `dotnet ef migrations add <Ten> -p ART.BE.DL -s ART.BE.DL`.
2. **Request/DTO** trong `BL/<Ctx>`.
3. **Interface** `I<Name>Service` trong `BL/<Ctx>/Services`; cài đặt ở `BL/.../Impl` (nếu chỉ cần DB) hoặc `IL/<Name>` (nếu cần Redis/HTTP/…); đăng ký trong `BL/DI.cs` hoặc `IL/DI.cs`.
4. **Controller** mỏng trong `App/Controllers/Api`, chỉ gọi service. Action mới tự được quét vào bảng quyền (mã `{Controller}.{Action}`); mặc định chỉ Admin.
5. **Trang quản trị** (nếu có): view + js, thêm mục sidebar ở `_AdminLayout.cshtml`.
6. **Cấu hình** (nếu có): thêm khóa seed trong `SettingService`, thêm mục vào `FeatureConfig.DEFS` (`wwwroot/js/featureConfig.js`) để có tab cấu hình riêng.
7. **Test** trong `ART.BE.Tests` cho logic thuần (tính toán, parse, validate).

## Việc không commit
`logs/`, `job-logs/`, `bin/`, `obj/`, `.env`, `*.bak`, `*.user` (đã có trong `.gitignore`).
