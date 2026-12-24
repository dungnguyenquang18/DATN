# Tích hợp API cho Dashboard giám sát

Tài liệu cho người làm giao diện Dashboard (màn hình mô tả ở báo cáo mục 4.3.6). Nội dung lấy từ code BE hiện tại; chỗ nào chưa kiểm chứng trên hệ thống chạy thật được ghi rõ ở cuối tài liệu.

- Base URL (môi trường test): `https://art.hoangcn.com`
- Định dạng: REST JSON, tên trường **camelCase**.
- Thời gian trong request và response là **UTC** (hậu tố `Z`). Giao diện tự đổi sang giờ VN (UTC+7) khi hiển thị.
- `id` trả về là **GUID** (`GuidId` của entity), không phải số.

## 1. Đăng nhập và xác thực

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| POST | `/api/users/sign-in` | Không cần đăng nhập, có giới hạn tần suất |
| POST | `/api/users/refresh-token` | Làm mới phiên bằng cookie |
| POST | `/api/users/sign-out` | Đăng xuất |
| GET | `/api/users/me` | Thông tin người đang đăng nhập |

Báo cáo ghi `POST /api/auth/login`; trong code đường dẫn thật là `/api/users/sign-in`.

Request:
```json
{ "account": "ten-dang-nhap-hoac-email", "password": "..." }
```

- Với trình duyệt: token được đặt vào **cookie** (HttpOnly), body trả về không chứa token. Gọi API bằng `fetch(..., { credentials: "include" })`. Không tự lưu token trong localStorage.
- Khi API trả `401`, gọi `refresh-token` một lần rồi thử lại; vẫn `401` thì chuyển về màn hình đăng nhập.
- Dashboard nên chạy cùng origin (`art.hoangcn.com`) hoặc cấu hình CORS với phía BE nếu chạy ở origin khác (BE chưa xác nhận CORS cho origin ngoài).

### Phân quyền
Mỗi action tự được quét vào bảng quyền (`{Controller}.{Action}`) và **mặc định chỉ Admin**. Muốn kỹ sư NOC gọi được nhóm "Đọc kết quả" ở mục 2 thì quản trị phải cấp quyền cho vai trò `Noc` ở trang Vai trò và quyền. Gặp `403` là thiếu quyền, không phải lỗi mã nguồn.

## 2. Nhóm API đọc kết quả (vai trò NOC)

### 2.1 Chu kỳ gần nhất
`GET /api/runs/latest` → `RunDto` hoặc `null` nếu chưa có chu kỳ nào.

```json
{
  "id": "guid",
  "windowStartUtc": "2026-11-19T03:15:00Z",
  "windowEndUtc": "2026-11-19T03:30:00Z",
  "startedAtUtc": "2026-11-19T03:31:02Z",
  "finishedAtUtc": "2026-11-19T03:31:09Z",
  "status": "Done",
  "error": null,
  "modelVersionName": "art-demo",
  "predictionCount": 35,
  "alertCount": 3
}
```
`status`: `Running` | `Done` | `Failed`. Dùng cho thanh trên cùng của màn hình Cảnh báo (thời điểm chu kỳ gần nhất).

### 2.1b Danh sách chu kỳ (chọn chu kỳ cũ)
`GET /api/runs?from=&to=&status=&pageIndex=1&pageSize=50` — mới nhất trước. `status`: `Running` | `Done` | `Failed` (bỏ trống = tất cả). Trả về phân trang (`totalItems`, `pageIndex`, `pageSize`, `items`), mỗi phần tử là `RunDto` như mục 2.1. Dùng `id` của một chu kỳ làm `runId` cho API cảnh báo bên dưới.

### 2.2 Danh sách cảnh báo (màn hình Cảnh báo)
`GET /api/alerts?runId={guid}&onlyAlerts=true&search=` — bỏ `runId` thì lấy chu kỳ hoàn thành gần nhất. Sắp xếp theo xác suất kết hợp giảm dần.
- `onlyAlerts=true` (mặc định): chỉ thiết bị bị cảnh báo. `false`: mọi thiết bị có dự báo trong chu kỳ.
- `search`: lọc theo hostname hoặc IP (không phân biệt hoa thường).

```json
{
  "run": { "...RunDto như 2.1..." },
  "items": [
    {
      "predictionId": "guid",
      "deviceId": "guid",
      "hostname": "core-sw-01",
      "ip": "10.0.0.11",
      "pArt": 0.91,
      "pLgbm": null,
      "pCombined": 0.91,
      "isAlert": true
    }
  ]
}
```
- Mặc định `items` chỉ gồm thiết bị bị cảnh báo (`isAlert == true`). Muốn xem mọi thiết bị trong chu kỳ, gửi `onlyAlerts=false`.
- `run` có thể `null` khi chưa có chu kỳ nào: hiển thị trạng thái trống. Chu kỳ không có cảnh báo nào thì `items` rỗng (UC02 bước 2.3: hiển thị "Không có thiết bị có nguy cơ sự cố trong chu kỳ này").
- Chọn chu kỳ khác: dùng danh sách ở mục 2.1b.

### 2.2b Tóm tắt thiết bị (màn hình Lịch sử thiết bị, phần đầu)
`GET /api/devices/{deviceId}`
```json
{
  "id": "guid", "externalId": 12, "hostname": "core-sw-01", "ip": "10.0.0.11", "isMonitored": true,
  "lastPrediction": { "predictionId": "guid", "runId": "guid", "windowEndUtc": "...Z", "pCombined": 0.12, "isAlert": false },
  "alertsLast24h": 2,
  "lastQuality": { "runId": "guid", "windowEndUtc": "...Z", "logCount": 520, "unkRate": 0.01, "status": "Ok" }
}
```
`lastPrediction` và `lastQuality` là `null` nếu thiết bị chưa từng được xử lý.

### 2.2c Log gần đây của thiết bị
`GET /api/devices/{deviceId}/logs?from=&to=&limit=200` — mới nhất trước; mặc định 15 phút gần nhất, `limit` tối đa 1000. Đọc từ MongoDB nên chỉ có log còn trong thời gian giữ (mặc định 24 giờ).
```json
[ { "tsUtc": "2026-11-19T03:29:41.23Z", "conceptId": 17, "template": "mẫu log ... hoặc null" } ]
```
`template` là `null` nếu chưa có từ điển cho mô hình đang kích hoạt. Trả 400 nếu hệ thống chưa cấu hình MongoDB.

### 2.3 Chi tiết dự báo (màn hình Chi tiết cảnh báo)
`GET /api/predictions/{predictionId}`

```json
{
  "id": "guid",
  "run": { "...RunDto..." },
  "deviceId": "guid",
  "hostname": "core-sw-01",
  "ip": "10.0.0.11",
  "pArt": 0.91,
  "pLgbm": null,
  "pCombined": 0.91,
  "isAlert": true,
  "causes": [
    { "rank": 1, "conceptId": 1234, "template": "mẫu log ...", "ct": 0.42, "occurrences": 17 }
  ]
}
```
`causes` do BE **ước lượng xấp xỉ** (che từng mã khái niệm rồi so xác suất), không phải Ct chính thức của mô hình; chỉ có cho thiết bị bị cảnh báo và có thể rỗng (chưa đặt `AI_UNK_CONCEPT_ID`, hết thời gian ước lượng, hoặc không mã nào làm giảm xác suất). Giao diện phải hiển thị được trạng thái "chưa có gợi ý nguyên nhân" thay vì lỗi, và nên ghi chú "ước lượng".

### 2.4 Lịch sử dự báo của thiết bị (màn hình Lịch sử thiết bị)
`GET /api/devices/{deviceId}/predictions?from=&to=&pageIndex=1&pageSize=50` — `from`/`to` là UTC ISO 8601, có thể bỏ trống.

Mỗi phần tử:
```json
{
  "predictionId": "guid", "runId": "guid",
  "windowStartUtc": "...Z", "windowEndUtc": "...Z",
  "pArt": 0.12, "pLgbm": null, "pCombined": 0.12, "isAlert": false
}
```
Vẽ biểu đồ đường theo `windowEndUtc`, đánh dấu các điểm `isAlert`. Nhấn vào điểm cảnh báo thì mở màn hình chi tiết bằng `predictionId`. Kiểm tra `from < to` ở phía giao diện trước khi gọi.

### 2.5 Chất lượng dữ liệu (màn hình Chất lượng dữ liệu)
- `GET /api/data-quality?from=&to=` → danh sách theo chu kỳ:
  ```json
  { "runId": "guid", "windowEndUtc": "...Z", "totalLogs": 18234, "unkRate": 0.004, "psi": null }
  ```
- `GET /api/data-quality/{runId}/devices` → theo từng thiết bị trong chu kỳ:
  ```json
  { "deviceId": "guid", "hostname": "core-sw-01", "logCount": 520, "unkRate": 0.01, "status": "Ok" }
  ```
  `status`: `Ok` | `HighUnk` (tỉ lệ [UNK] cao) | `MissingLog` (mất log).

`psi` là `null` cho đến khi BE được cấp file phân phối tham chiếu: ẩn thẻ PSI hoặc hiển thị "chưa có". Ngưỡng cảnh báo màu theo báo cáo (ví dụ PSI > 0,25) chỉ áp dụng khi `psi != null`.

## 3. Nhóm API quản trị (vai trò Admin)

| Phương thức | Đường dẫn | Nội dung |
|---|---|---|
| GET | `/api/devices?search=&isMonitored=&pageIndex=&pageSize=` | Danh sách thiết bị |
| POST | `/api/devices` | Thêm: `{ "externalId": 1, "ip": "", "hostname": "", "isMonitored": true }` |
| PATCH | `/api/devices/{id}` | Bật/tắt giám sát: `{ "isMonitored": true }` |
| GET | `/api/models` | Danh sách phiên bản mô hình (có phân trang) |
| POST | `/api/models` | Đăng ký phiên bản (chưa kích hoạt) |
| POST | `/api/models/{id}/activate` | Kích hoạt, các bản khác bị tắt |
| GET / PUT | `/api/alert-policy` | `{ "mode": "Threshold", "value": 0.5, "causeTopN": 5 }` |
| POST | `/api/inference/run?windowEnd=` | Chạy tay một chu kỳ, chỉ để thử |

Thiết bị trả về: `{ id, externalId, ip, hostname, isMonitored, lastModifiedAt }`. Chính sách cảnh báo trả về thêm `lastModifiedAt`, `lastModifiedBy` (hiển thị người và thời điểm cập nhật gần nhất).

Kiểm tra ở giao diện trước khi gửi (báo cáo UC08): `value` là ngưỡng xác suất thuộc (0, 1]; `mode` luôn là `Threshold`; `causeTopN` là số nguyên từ 1 đến 20 (số mẫu log nguyên nhân mỗi thiết bị), bỏ trống thì giữ nguyên.

Khóa API của thiết bị (cho thiết bị gửi log) nằm ở `api/devices/{deviceId}/keys`; xem phần dành cho thiết bị gửi log ở mục 5 nếu dashboard có màn hình này.

## 4. Cập nhật thời gian thực (SignalR)

- Hub: `/hubs/monitor` (yêu cầu đăng nhập, dùng cùng cookie).
- Sự kiện server đẩy xuống (không có phương thức client gọi lên):

| Tên sự kiện | Khi nào |
|---|---|
| `RunCompleted` | Một chu kỳ suy luận kết thúc |
| `RunFailed` | Chu kỳ bị lỗi |

Payload (cả hai sự kiện cùng cấu trúc):
```json
{
  "type": "RunCompleted",
  "runId": "guid",
  "windowEndUtc": "2026-11-19T03:30:00Z",
  "skipped": false,
  "devices": 35,
  "predicted": 5,
  "alerts": 1,
  "missingLog": 30,
  "error": null,
  "atUtc": "2026-11-19T03:31:09Z",
  "topAlerts": [
    { "predictionId": "guid", "hostname": "core-sw-01", "ip": "10.0.0.11", "pCombined": 0.91, "isAlert": true }
  ]
}
```
`RunFailed` có `runId = null` và `error` chứa thông báo.

Cách dùng khuyến nghị:
1. Khi vào trang: gọi `GET /api/alerts` để vẽ trạng thái hiện tại.
2. Mở kết nối SignalR (`@microsoft/signalr`) và lắng nghe `RunCompleted`/`RunFailed`.
3. Khi nhận `RunCompleted` (và `skipped == false`): gọi lại `GET /api/alerts`, không dựa hoàn toàn vào `topAlerts` (danh sách này gồm các thiết bị xác suất cao nhất, kể cả thiết bị chưa bị cảnh báo, chỉ là tóm tắt).
4. Khi mất kết nối thì tự kết nối lại (`withAutomaticReconnect()`) và gọi lại `GET /api/alerts` để bù sự kiện đã lỡ.
5. Mở lại trang sau một thời gian dài: sự kiện không được lưu lại, luôn lấy trạng thái bằng REST.

Reverse proxy phải cho phép WebSocket (header `Upgrade`/`Connection`). Nếu hub không kết nối được, kiểm tra cấu hình nginx trước.

## 5. Thiết bị gửi log (không thuộc dashboard)

`POST /api/ingest/logs` dùng header `X-Api-Key` của thiết bị, không dùng cookie đăng nhập. Dashboard không gọi API này.

## 6. Hạn chế hiện tại và việc giao diện cần xử lý

| Hạng mục | Tình trạng | Giao diện nên làm |
|---|---|---|
| `causes` (nguyên nhân, Ct) | Ước lượng xấp xỉ do BE tự tính, có thể rỗng | Hiển thị nhãn "ước lượng"; xử lý trạng thái rỗng |
| `pLgbm`, xác suất kết hợp | `pLgbm = null`, `pCombined = pArt` | Ẩn cột LightGBM hoặc hiển thị "-" |
| `psi` | `null` khi chưa có file phân phối tham chiếu | Ẩn thẻ hoặc hiển thị "chưa có" |
| Danh sách chu kỳ để chọn | Đã có `GET /api/runs` | Dùng mục 2.1b |
| Tìm kiếm/lọc cảnh báo theo thiết bị | Đã có `search` và `onlyAlerts` trên `GET /api/alerts` | Dùng mục 2.2 |
| Chi tiết thiết bị | Có tóm tắt (`GET /api/devices/{id}`) và log (`/logs`); chưa có vị trí | Dùng mục 2.2b, 2.2c; ẩn phần vị trí |
| Lọc mẫu log theo từ khóa (UC03) | Không có dữ liệu `causes` | Lọc ở client khi đã có dữ liệu |

## 7. Điểm chưa được kiểm chứng

- Cấu trúc phân trang (`GET /api/devices`, `/api/models`) và định dạng body lỗi chưa được đối chiếu với phản hồi thực. Hãy gọi thử một lần và đối chiếu trước khi viết phần xử lý.
- Giá trị chính xác của `status` (chuỗi) lấy theo tên enum trong code; xác nhận bằng phản hồi thật.
- Các ví dụ JSON ở trên chỉ minh họa cấu trúc, số liệu là giả định.
- CORS cho origin khác `art.hoangcn.com` chưa kiểm tra.
