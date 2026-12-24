# API giám sát và dự báo sự cố

Tài liệu API phía BE. Hướng dẫn cho người làm giao diện (cấu trúc JSON, SignalR) nằm ở `DASHBOARD-INTEGRATION.md`.

## Quy ước chung
- Mọi API yêu cầu đăng nhập, trừ các API ghi chú "ẩn danh" bên dưới.
- Action mới tự được quét vào bảng quyền (`{Controller}.{Action}`), **mặc định chỉ Admin**: cần cấp quyền cho vai trò `Noc` ở trang Vai trò và quyền để kỹ sư NOC dùng được.
- Thời gian trong request và response là **UTC**.
- Id trả về là `GuidId` của entity, không phải `Id` số.
- JSON dùng camelCase.

## Xác thực
| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| POST | `/api/users/sign-in` | Ẩn danh, giới hạn tần suất. Body `{ "account", "password" }`. Trình duyệt nhận token qua cookie |
| POST | `/api/users/refresh-token` | Ẩn danh, làm mới phiên bằng cookie |
| POST | `/api/users/sign-out` | Ẩn danh |
| GET | `/api/users/me` | Thông tin người đang đăng nhập |
| POST | `/api/users/change-password` | Đổi mật khẩu |

Báo cáo ghi `POST /api/auth/login`; đường dẫn thật trong code là `/api/users/sign-in`.

## Đọc kết quả (vai trò Noc)
| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| GET | `/api/runs?from=&to=&status=&pageIndex=&pageSize=` | Danh sách chu kỳ (mới nhất trước, phân trang); `status` = `Running`/`Done`/`Failed` |
| GET | `/api/runs/latest` | Chu kỳ hoàn thành gần nhất (null nếu chưa có) |
| GET | `/api/alerts?runId=&onlyAlerts=&search=` | Dự báo của chu kỳ chỉ định, mặc định chu kỳ gần nhất; xác suất giảm dần. `onlyAlerts=true` (mặc định) chỉ trả thiết bị bị cảnh báo, `false` trả mọi thiết bị có dự báo; `search` lọc theo hostname hoặc IP |
| GET | `/api/devices/{id}` | Tóm tắt thiết bị: thông tin, dự báo gần nhất, số cảnh báo 24 giờ qua, chất lượng dữ liệu gần nhất |
| GET | `/api/devices/{id}/logs?from=&to=&limit=` | Log gần đây của thiết bị đọc từ MongoDB (mới nhất trước), kèm nội dung mẫu log nếu có từ điển. Mặc định 15 phút gần nhất, `limit` tối đa 1000. Log chỉ còn trong Mongo theo TTL (mặc định 24 giờ) |
| GET | `/api/predictions/{id}` | Chi tiết dự báo kèm nguyên nhân (mẫu log xếp theo Ct) |
| GET | `/api/devices/{id}/predictions?from=&to=&pageIndex=&pageSize=` | Lịch sử dự báo của thiết bị |
| GET | `/api/data-quality?from=&to=` | Chất lượng dữ liệu theo chu kỳ |
| GET | `/api/data-quality/{runId}/devices` | Chất lượng dữ liệu theo thiết bị trong một chu kỳ |

## Quản trị (vai trò Admin)
| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| GET | `/api/devices?search=&isMonitored=&pageIndex=&pageSize=` | Danh sách thiết bị |
| POST | `/api/devices` | Thêm thiết bị (`externalId`, `ip`, `hostname`, `isMonitored`) |
| PATCH | `/api/devices/{id}` | Bật/tắt giám sát (`{ "isMonitored": true }`) |
| GET | `/api/devices/{deviceId}/keys` | Danh sách khóa API của thiết bị (không lộ khóa gốc) |
| POST | `/api/devices/{deviceId}/keys` | Tạo khóa mới (`{ "name": "..." }`). Khóa gốc ở trường `key`, **chỉ trả một lần** |
| DELETE | `/api/devices/{deviceId}/keys/{keyId}` | Thu hồi khóa |
| GET | `/api/models` | Danh sách phiên bản mô hình |
| POST | `/api/models` | Đăng ký phiên bản (chưa kích hoạt); `dictionaryVersion` phải có trong `LogDictionaries` |
| POST | `/api/models/{id}/activate` | Kích hoạt phiên bản, các bản khác bị tắt |
| GET / PUT | `/api/alert-policy` | Chính sách cảnh báo: `{ "mode": "Threshold", "value": 0.5, "causeTopN": 5 }`. `value` là ngưỡng cảnh báo thiết bị, `causeTopN` (1 đến 20) là số mẫu log nguyên nhân mỗi thiết bị |
| POST | `/api/inference/run?windowEnd=` | Chạy tay một chu kỳ (để thử); bỏ trống = cửa sổ log mới nhất |

## Nhận log từ thiết bị
| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| POST | `/api/ingest/logs` | **Ẩn danh về cookie**, xác thực bằng header `X-Api-Key` (khóa của thiết bị). Thiết bị suy ra từ khóa |

Request:
```json
{ "events": [ { "ts": "2026-11-19T03:29:41.230Z", "concept": 17 } ] }
```
Phản hồi: `{ "accepted": 1, "rejected": 0, "unk": 0, "monitored": true }`.

Quy tắc:
- Tối đa số sự kiện mỗi lần gửi theo hằng `MaxEventsPerRequest` trong `IngestController`; danh sách rỗng hoặc vượt mức thì trả 400.
- Sự kiện có `concept < 0` hoặc `ts` ngoài khoảng (−2 giờ, +5 phút) so với giờ App bị tính vào `rejected`.
- `concept ≥ AI_VOCAB_SIZE` (khi đã đặt) đổi thành `[UNK]` và tính vào `unk`.
- Thiếu hoặc sai khóa trả 401; chưa cấu hình `MONGO_CONNECTION` trả 400.

## Theo dõi luồng dữ liệu (trang admin "Theo dõi demo")
| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| GET | `/api/monitor/ingest` | Số sự kiện vào Mongo trong 1/5/15 phút, thời điểm sự kiện mới nhất, thiết bị đang gửi |
| GET | `/api/monitor/overview` | Chu kỳ suy luận gần nhất, tổng số thiết bị và số thiết bị đang giám sát |

## Thời gian thực (SignalR)
Hub `/hubs/monitor` (cần đăng nhập) đẩy sự kiện `RunCompleted` và `RunFailed` khi một chu kỳ suy luận kết thúc. Nguồn sự kiện: Redis kênh `monitor:run`. Hub `/hubs/jobs` dùng cho trang quản lý tác vụ. Cấu trúc payload: `DASHBOARD-INTEGRATION.md` mục 4.

## Sức khỏe
`GET /health` và `GET /api/health` (ẩn danh): kiểm tra Postgres và Redis (lỗi thì 503); AI server và MongoDB là tùy chọn (lỗi chỉ cho trạng thái `Degraded`, vẫn 200, `checks.aiServer` / `checks.mongo` ghi chi tiết; chưa cấu hình thì `not configured`). Chưa kiểm tra MinIO.

## Chu kỳ suy luận
Worker `InferenceWorker` (JobRunner) gọi `IInferenceService.RunCycleAsync`. Tạo một Job loại `InferenceWorker` trên trang quản trị tác vụ, đặt cron `*/5 * * * *` (hoặc `1-59/5 * * * *` để chạy sau mốc 1 phút cho log kịp về). Không bật nhiều job `InferenceWorker` cùng lúc.

**Chống chạy trùng**: mỗi chu kỳ (theo τ) giữ một khóa tư vấn Postgres; tiến trình thứ hai cùng τ ghi log "đang được tiến trình khác xử lý" và bỏ qua (không lỗi). Khóa tự nhả khi kết nối đóng.

Mỗi chu kỳ: lấy phiên bản mô hình đang kích hoạt, chọn τ (tham số `windowEnd` hoặc mốc 5 phút gần nhất), với mỗi thiết bị đang giám sát lấy cửa sổ trong (τ − 15 phút, τ] từ MongoDB (hoặc từ bảng `LogWindows` khi `INFERENCE_SOURCE=postgres`), gọi AI server, ghi `Predictions`, áp chính sách cảnh báo, ghi `DeviceQualities` và `RunQualities`. Cửa sổ lấy từ Mongo được sao vào `LogWindows` (bỏ qua nếu đã có). Chạy lại cùng τ: chu kỳ đã `Done` thì bỏ qua, `Failed`/`Running` thì làm lại.

## Cấu hình (biến môi trường, xem `.env.example`)
`AI_SERVER_URL`, `AI_SERVER_API_KEY`, `AI_SERVER_TIMEOUT_SECONDS`, `AI_BATCH_SIZE`, `AI_MAX_TOKENS`, `AI_UNK_CONCEPT_ID`, `AI_VOCAB_SIZE`, `AI_VERIFY_MODEL` (mặc định true: chu kỳ Failed nếu trọng số/từ điển AI server không khớp bản ghi phiên bản đang kích hoạt), `INFERENCE_WINDOW_MINUTES`, `INFERENCE_SOURCE`, `INFERENCE_CAUSE_TOPK` (mặc định 5, 0 = tắt; giá trị lưu trên trang Chính sách được ưu tiên), `PSI_REFERENCE_PATH`, `MONGO_CONNECTION`, `MONGO_DB`, `MONGO_EVENT_TTL_HOURS`. Các biến suy luận cần có cả ở App (chạy tay, hub) lẫn JobRunner.

## Hợp đồng với AI server
| Endpoint | Vào | Ra |
|---|---|---|
| `GET /health` | không | không có schema |
| `POST /forward` | `{ "input_ids": int[][], "device_ids": int[][] }` | `{ "logits": number[][] }` |

Header `x-api-key`. Server không nhận mặt nạ đệm nên các chuỗi trong một lần gọi phải cùng độ dài.

## Giới hạn hiện tại
- **Nguyên nhân** (`PredictionCause`): AI server `/forward` chỉ trả `logits`, không có điểm Ct do mô hình xuất ra. BE tự **ước lượng xấp xỉ**: với mỗi thiết bị cảnh báo (tối đa 10 thiết bị, 90 giây mỗi chu kỳ), lấy `INFERENCE_CAUSE_TOPK` mã xuất hiện nhiều nhất, thay mọi lần xuất hiện bằng `[UNK]` rồi gọi lại `/forward`; `ct = xác suất gốc − xác suất sau khi che`, chỉ giữ mã có `ct > 0`. Cần đặt `AI_UNK_CONCEPT_ID`; tốn thêm lệnh gọi AI. Đây không phải Ct chính thức của mô hình: nếu AI server cung cấp thì thay thế bằng giá trị đó. Chỉ xét các mã xuất hiện nhiều nhất nên có thể bỏ sót mã hiếm nhưng quan trọng.
- **LightGBM / xác suất kết hợp**: chưa có SNMP, `PLgbm` null, `PCombined = PArt`.
- **PSI**: tính khi có file phân phối tham chiếu (`PSI_REFERENCE_PATH`, JSON `{"mã khái niệm": số lần}`); chưa có file thì `null`. **Tỉ lệ UNK**: chỉ tính khi đặt `AI_UNK_CONCEPT_ID`, ngược lại là 0.
- **Chưa có API**: vị trí thiết bị (chưa có trường vị trí trong `Devices`).
- **Dọn dữ liệu**: worker `InferenceDataCleanupWorker` (tạo job ở trang Tác vụ, tham số `keep` như `30d`, `dryRun` để chạy thử) xóa chu kỳ, dự báo, chất lượng dữ liệu và bản sao cửa sổ log quá hạn, luôn giữ chu kỳ mới nhất.
- AI server không nhận mặt nạ đệm nên các chuỗi chỉ được gộp lô khi cùng độ dài; chuỗi rất dài có thể chậm trên CPU (dùng `AI_MAX_TOKENS` để cắt, nếu mô hình cho phép).
- `TestsController` (`GET /api/tests/get_setting_from_cache`) chỉ phục vụ thử nghiệm, nên gỡ trước khi nộp.
