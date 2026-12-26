# Cấu trúc dự án (dành cho người phát triển tiếp)

Mục đích: giúp người mới hiểu hệ thống chạy thế nào, code nằm ở đâu và cần sửa chỗ nào khi thêm tính năng. Quy ước đặt tên và quy trình thêm tính năng chi tiết nằm ở `CONVENTIONS.md`. Hệ thống là phần BE của đồ án ART (dự báo sự cố thiết bị mạng lõi từ log).

## 1. Bức tranh tổng thể

```
Thiết bị / Simulator ──HTTP──▶ App ──▶ MongoDB (log_events, TTL 24h)
                                │
                                │  cron mỗi 5 phút
                                ▼
                      JobRunner (InferenceWorker)
                         │ đọc cửa sổ 15 phút từ MongoDB
                         │ gọi AI server  POST /forward  (trả logits)
                         │ ghi Postgres: InferenceRuns, LogWindows, Predictions,
                         │               DeviceQualities, RunQualities
                         └─ publish Redis kênh monitor:run
                                │
                      App (MonitorEventForwarder) ──SignalR /hubs/monitor──▶ Dashboard
Dashboard ──REST (/api/alerts, /api/predictions, ...)──▶ App ──▶ Postgres
```

Có hai tiến trình .NET chính, hai image Docker và một công cụ demo:

| Project | Vai trò | Image / cách chạy |
|---|---|---|
| `ART.BE.App` | Web + API + trang quản trị + SignalR + scheduler/watchdog của job | `Dockerfile.app` |
| `ART.BE.JobRunner` | Tiến trình chạy job (có thể nhiều bản, mỗi bản là một "host") | `Dockerfile.jobrunner` |
| `ART.Simulator` | MVC giả lập thiết bị gửi log (chỉ để demo) | `Dockerfile.simulator` (nhánh `deploy_test`) |
| `ART.BE.Tests` | Test đơn vị logic thuần | `dotnet test` |

## 2. Phân tầng

```
Shared  <-  BL  <-  DL  <-  IL  <-  App / JobRunner
```

| Tầng | Chứa gì | Không được |
|---|---|---|
| `ART.BE.Shared` | Tiện ích, exception, request/response chung, attribute | Biết DB hoặc web |
| `ART.BE.BL` | Entity, DTO, request, enum, **interface** dịch vụ, hằng khóa cấu hình, `IWorker` | Phụ thuộc EF, Redis, HTTP |
| `ART.BE.DL` | `AppDbContext`, cấu hình EF (`EntityConfigs/`), `Migrations/`, repository, interceptor | Chứa logic nghiệp vụ |
| `ART.BE.IL` | Cài đặt hạ tầng và dịch vụ cần hạ tầng (Redis, RabbitMQ, JWT, Mail, MinIO, Mongo, AI client, scheduler...). Đăng ký DI ở `DI.cs` | |
| `ART.BE.App` | Controller mỏng, view, middleware, filter, hub, health check, `Program.cs` | Dùng `AppDbContext` trực tiếp trong controller |

Controller chỉ gọi interface dịch vụ ở BL. Hai ngoại lệ có sẵn: `EnumsController` và `HealthChecks/HealthCheck`.

## 3. Bản đồ thư mục

### `ART.BE.BL` (theo context)
| Context | Nội dung |
|---|---|
| `IdentityContext` | User, Role, Permission, đăng nhập, đổi mật khẩu |
| `JobContext` | Job, JobRun, host runner, worker |
| `SystemContext` | Cấu hình (Settings), mail template, chặn IP, thống kê |
| `ResourceContext` | Tài nguyên/tệp |
| `DeviceContext` | `Device`, `DeviceApiKey`, `LogWindow`; `ILogEventStore` (Mongo) |
| `ModelContext` | `LogDictionary`, `LogTemplate`, `ModelVersion`, `ModelActivation`; điều khiển AI server qua `IAiInferenceClient` |
| `InferenceContext` | `InferenceRun`, `Prediction`, `PredictionCause`, `DeviceQuality`, `RunQuality`, `AlertPolicy`; DTO và interface suy luận |

Thiết kế bảng ở `DB-DESIGN.md`.

### `ART.BE.IL` (theo chức năng)
| Thư mục | Nội dung |
|---|---|
| `Inference/` | `InferenceService` (chu kỳ suy luận), `AiInferenceClient` (gọi AI server), `PredictionQueryService` (phục vụ API đọc), `MonitorEventPublisher` (đẩy sự kiện Redis), `DemoReplayService`, `InferenceOptions` |
| `Ingest/` | `MongoLogEventStore` (ghi/đọc `log_events`, tạo index và TTL) |
| `Devices/` | `DeviceApiKeyService` (cấp/thu hồi khóa, xác thực bằng SHA-256) |
| `BackgroundJob/` | Scheduler cron, watchdog, host metrics, khóa lãnh đạo Redis, log job, đẩy log lên MinIO |
| `Traffic/`, `SystemLogs/`, `Dashboard/` | Thống kê lưu lượng, đọc log hệ thống, số liệu tổng quan |
| `Identity/`, `JWT/`, `Mail/`, `RabbitMQ/`, `Storage/`, `FusionCache/` | Hạ tầng dùng chung |

### `ART.BE.App`
| Thư mục | Nội dung |
|---|---|
| `Controllers/Api/` | API REST (route `api/<name>`) |
| `Controllers/AdminController.cs` + `Views/Admin/` + `wwwroot/js/` | Trang quản trị (Razor + JS), sidebar ở `Views/Shared/_AdminLayout.cshtml` |
| `Hubs/` | `JobHub` (`/hubs/jobs`), `MonitorHub` (`/hubs/monitor`) và `MonitorEventForwarder` |
| `HealthChecks/` | `/health`, `/api/health` (Postgres, Redis bắt buộc; AI server tùy chọn) |
| `Middlewares/`, `Filters/`, `Security/` | Thống kê lưu lượng, audit, quét quyền theo action |
| `Program.cs` | Cấu hình pipeline, DI, hub, health check, migrate DB, tạo admin |

### `ART.BE.JobRunner`
| Thư mục | Nội dung |
|---|---|
| `Workers/` | Mỗi class `IWorker` là một loại job: `InferenceWorker` (suy luận), `DemoReplayWorker` (phát lại dữ liệu lịch sử vào `LogWindows`), các worker dọn dẹp (`JobRunCleanupWorker`, `LocalLogCleanupWorker`, `StaleHostCleanupWorker`, `InferenceDataCleanupWorker` dọn kết quả suy luận cũ), `TestWorker` |
| `Services/` | `RunnerConsumerService` (nhận job từ RabbitMQ), `HostAgent` (đăng ký host, gửi metric), `RunReporter`, `RunLogWriter`, `LogShipperService` (đẩy log lên MinIO) |

### Khác
| Đường dẫn | Nội dung |
|---|---|
| `deploy/` | `run.sh`, compose (`docker-compose.test.yml`, `docker-compose.worker.yml` trên `deploy_test`), compose Mongo local cho dev |
| `.github/workflows/deploy-test.yml` | CI/CD (nhánh `deploy_test`) |
| `tools/pkl/` | Script Python xuất dữ liệu từ dataset `.pkl` (`export_sim.py`, `export_vocab.py`); `.pkl` có thể chạy mã khi nạp nên chỉ mở trong container cách ly |
| `docs/` | Tài liệu (xem mục 9) |

## 4. Luồng chính: từ log đến cảnh báo

1. **Nhận log** — `Controllers/Api/IngestController` (`POST /api/ingest/logs`, header `X-Api-Key`, ẩn danh). Xác thực khóa (`DeviceApiKeyService`), loại sự kiện ngoài cửa sổ thời gian (−2 giờ / +5 phút), đổi mã khái niệm ≥ `AI_VOCAB_SIZE` thành `[UNK]`, rồi ghi Mongo.
2. **Lưu Mongo** — `MongoLogEventStore`: document `{ d: id thiết bị, t: thời điểm UTC, c: mã khái niệm }`; index `(d, t)` và index TTL trên `t` (mặc định 24 giờ, đổi bằng `MONGO_EVENT_TTL_HOURS`).
3. **Chu kỳ suy luận** — `InferenceWorker` gọi `InferenceService.RunCycleAsync`:
   - τ là mốc 5 phút gần nhất (UTC); cửa sổ `(τ − 15 phút, τ]`.
   - Tạo hoặc dùng lại `InferenceRun` theo τ (khóa duy nhất): run `Done` thì bỏ qua; `Failed`/`Running` thì xóa kết quả dở và làm lại.
   - Đọc cửa sổ từ Mongo (`INFERENCE_SOURCE=auto`), lưu bản sao vào `LogWindows` để tra cứu về sau (có xử lý trùng khóa khi hai chu kỳ chạy đồng thời).
   - Gộp các chuỗi **cùng độ dài** thành lô (tối đa `AI_BATCH_SIZE`) gọi `POST /forward` của AI server; softmax logits cho `pArt`.
   - Ghi `Prediction`, áp `AlertPolicy` (ngưỡng xác suất và Top N thiết bị) để đặt `IsAlert`, ghi `DeviceQuality`/`RunQuality`.
4. **Sự kiện** — `MonitorEventPublisher` publish JSON lên Redis kênh `monitor:run`; `MonitorEventForwarder` (trong App) chuyển thành sự kiện SignalR `RunCompleted`/`RunFailed`.
5. **Đọc** — Dashboard gọi REST: `RunsController`, `AlertsController`, `PredictionsController`, `DevicesController`, `DataQualityController` (qua `PredictionQueryService`). Hợp đồng chi tiết ở `DASHBOARD-INTEGRATION.md`.

### Hợp đồng với AI server
Chỉ có `GET /health` và `POST /forward` (`input_ids: int[][]`, `device_ids: int[][]` → `logits: number[][]`), header `x-api-key`. Server **không nhận mặt nạ đệm** nên các chuỗi trong một lần gọi phải cùng độ dài. Muốn có nguyên nhân (`PredictionCause`), PSI hay LightGBM thì cần bổ sung phía AI server (xem `API.md` mục "Giới hạn").

## 5. Cơ chế job (chạy nền)
- App chứa scheduler (cron theo `JOB_CRON_TIMEZONE`) và watchdog; chỉ một App giữ khóa lãnh đạo Redis (`RedisLeaderLock`).
- Scheduler đẩy yêu cầu chạy qua RabbitMQ; `RunnerConsumerService` của JobRunner nhận và gọi worker tương ứng.
- Mỗi lần chạy có log riêng (`JOB_LOG_DIR`), khi xong đẩy lên MinIO. App đọc log đang chạy qua Redis (`RedisRunLiveService`) và log đã xong qua MinIO.
- Tạo job ở trang admin **Tác vụ**: chọn worker, cron, tham số. Với suy luận: worker `InferenceWorker`, cron `*/5 * * * *` (hoặc `1-59/5 * * * *` để chạy sau mốc 1 phút, cho log kịp về). Tránh bật nhiều job `InferenceWorker` cùng lúc.

## 6. Cách mở rộng (công thức nhanh)

### Thêm một API đọc/ghi
1. Entity trong `BL/<Ctx>/Entities` + `DL/EntityConfigs` + migration (`dotnet ef migrations add <Ten> -p ART.BE.DL -s ART.BE.DL`).
2. DTO/Request trong `BL/<Ctx>`; interface `I<Name>Service` trong `BL/<Ctx>/Services`.
3. Cài đặt ở `BL/.../Impl` (chỉ cần DB) hoặc `IL/<Name>` (cần Redis/HTTP...); đăng ký trong `BL/DI.cs` hoặc `IL/DI.cs`.
4. Controller mỏng ở `App/Controllers/Api`. Action mới tự vào bảng quyền (`{Controller}.{Action}`), **mặc định chỉ Admin**; cấp quyền cho vai trò `Noc` ở trang Vai trò và quyền.
5. Cập nhật `docs/API.md` (và `DASHBOARD-INTEGRATION.md` nếu dashboard dùng).

### Thêm một worker
Tạo class implement `IWorker` trong `JobRunner/Workers/` (tự đăng ký, hiện trong form tạo job), khai báo `Parameters` để UI dựng form.

### Thay phần ước lượng nguyên nhân bằng Ct chính thức
Hiện `InferenceService.EstimateCausesAsync` ước lượng Ct bằng cách che mã khái niệm. Khi AI server có endpoint giải thích: mở rộng `IAiInferenceClient`/`AiInferenceClient` theo hợp đồng mới và thay thân hàm này để ghi `PredictionCause` từ kết quả của server. DTO và API đọc (`CauseDto`, `PredictionQueryService`) đã sẵn.

### Cấp phân phối tham chiếu cho PSI
Đặt `PSI_REFERENCE_PATH` trỏ tới file JSON `{"mã khái niệm": số lần}` (phân phối của tập huấn luyện). `PsiCalculator` tính ở cuối mỗi chu kỳ; không cần sửa code.

### Thêm cấu hình
Khóa `UPPER_SNAKE_CASE` trong `BL/*/Utils/*ConfigKeys.cs`, seed trong `SettingService`, thêm tab trong `wwwroot/js/featureConfig.js`. Biến môi trường mới thì ghi vào `BE/.env.example`.

## 7. Quy ước cần nhớ (chi tiết ở `CONVENTIONS.md`)
- Thời gian **luôn UTC** trong DB và API (hậu tố `Utc`). Chỉ đổi sang giờ VN ở giao diện.
- Id trả ra ngoài là `GuidId`, `Id` số chỉ dùng nội bộ.
- Enum lưu dạng `int`; tên bảng số nhiều PascalCase.
- Khóa Redis `<tính-năng>:<loại>:<định-danh>`, luôn đặt TTL. Redis dùng chung với app khác thì đặt `defaultDatabase`.
- Không commit `.env`, `logs/`, `job-logs/`, `bin/`, `obj/`.

## 8. Cạm bẫy đã gặp
| Vấn đề | Ghi chú |
|---|---|
| Hai tiến trình cùng τ | `InferenceService` giữ khóa tư vấn Postgres theo τ nên tiến trình thứ hai bỏ qua; việc ghi bản sao `LogWindows` cũng bỏ qua khi trùng khóa. Vẫn nên tránh bật nhiều job `InferenceWorker` trùng lịch (tốn tài nguyên) |
| `DemoReplayWorker` và Mongo cùng ghi `LogWindows` | Cùng khóa duy nhất `(DeviceId, WindowEndUtc)`. Khi dùng Simulator thật thì tắt `DemoReplayWorker` |
| `LogWindows`, `Predictions` tăng liên tục | Tạo job `InferenceDataCleanupWorker` (ví dụ giữ `30d`) để dọn |
| Quyền mặc định chỉ Admin | API mới trả 403 cho vai trò khác cho đến khi cấp quyền |
| `/health` chưa kiểm tra MinIO | Mongo đã được kiểm tra (lỗi thì `Degraded`) |
| Gợi ý nguyên nhân là thống kê | Xếp hạng theo P(sự cố \| mẫu log) trong `concept_stats.json`, không phải quan hệ nhân quả; tắt bằng `INFERENCE_CAUSE_TOPK=0` |
| `env_file` chỉ đọc lúc tạo container | Sửa `.env` xong phải `--force-recreate` |
| Nginx thiếu header WebSocket | SignalR không kết nối được |

## 9. Danh mục tài liệu (`docs/`)

| File | Nội dung |
|---|---|
| `PROJECT-STRUCTURE.md` | Tài liệu này |
| `CONVENTIONS.md` | Quy ước tầng, đặt tên, quy trình thêm tính năng |
| `DB-DESIGN.md` | Thiết kế CSDL miền giám sát và dự báo, Mongo |
| `API.md` | API phía BE (đọc kết quả, quản trị, nhận log), chu kỳ suy luận, giới hạn |
| `DASHBOARD-INTEGRATION.md` | Hướng dẫn tích hợp cho người làm dashboard (request/response, SignalR) |
| `DEPLOY.md` | Triển khai bằng GitHub Actions, cấu hình VPS, xử lý sự cố |
| `DEMO-FLOW.md` | Luồng demo tổng quan và cách dựng một buổi demo |

Tài liệu riêng của Simulator: `ART.Simulator/README.md`.
