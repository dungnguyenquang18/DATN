# Luồng demo tổng quan

Mô tả cách demo chạy từ đầu đến cuối: ai làm gì, dữ liệu đi đâu, khi nào thì thấy kết quả trên màn hình, và cách dựng một buổi demo. Dữ liệu minh họa chi tiết giữa các node nằm ở `PROJECT-STRUCTURE.md` và `DASHBOARD-INTEGRATION.md`.

## 1. Mục tiêu của demo
Cho thấy hệ thống **tự động dự báo sự cố thiết bị mạng 5–20 phút trước**: thiết bị gửi log liên tục, cứ 5 phút hệ thống chấm điểm nguy cơ cho từng thiết bị và đẩy kết quả lên màn hình ngay khi xong.

Không có thiết bị thật nên **Simulator** đóng vai thiết bị: phát lại log từ dataset (mỗi thiết bị một chuỗi log thật đã gán mã khái niệm, có đoạn dẫn tới sự cố).

## 2. Các vai trong demo

| Vai | Là gì | Chạy ở đâu |
|---|---|---|
| Thiết bị (giả lập) | `ART.Simulator`, gửi log bằng khóa API riêng cho từng thiết bị | VPS worker |
| Cổng nhận log | `ART.BE.App`, `POST /api/ingest/logs` | VPS chính |
| Kho log tạm | MongoDB `log_events`, tự xóa sau 24 giờ | Remote dùng chung |
| Bộ suy luận | `ART.BE.JobRunner`, job `InferenceWorker` mỗi 5 phút | VPS worker |
| Mô hình | AI server, `POST /forward` | Remote dùng chung |
| Kho kết quả | PostgreSQL | Remote dùng chung |
| Màn hình | Trang admin "Theo dõi demo" (`/admin/monitor`) và dashboard của nhóm làm giao diện | Trình duyệt |

## 3. Luồng từ đầu đến cuối

```
① Simulator       mỗi thiết bị lấy "đoạn 5 phút" kế tiếp từ dataset, gửi dần (mỗi N giây)
        │  POST /api/ingest/logs   header X-Api-Key
        ▼
② App             xác thực khóa → thiết bị; bỏ log lệch giờ; mã ngoài từ điển → [UNK]
        ▼
③ MongoDB         ghi {d: thiết bị, t: thời điểm, c: mã khái niệm}
        │
        │  (mốc 5 phút: τ = 10:30, 10:35, ... theo UTC)
        ▼
④ Runner          đọc 15 phút gần nhất (τ−15', τ] → chuỗi mã cho từng thiết bị
        ▼
⑤ AI server       POST /forward: chuỗi mã → logits → xác suất sự cố pART
        ▼
⑥ Runner          ghi Postgres: lần chạy, dự báo, cảnh báo (theo chính sách), chất lượng dữ liệu
        │  publish Redis "monitor:run"
        ▼
⑦ App → SignalR   sự kiện RunCompleted / RunFailed xuống /hubs/monitor
        ▼
⑧ Màn hình        nhận sự kiện → gọi lại REST /api/alerts → vẽ danh sách thiết bị có nguy cơ
```

### Quy tắc thời gian
- Mọi thời điểm trong hệ thống là **UTC**. Giờ Việt Nam = UTC + 7 (03:30Z ứng với 10:30).
- Cửa sổ 15 phút = 3 đoạn 5 phút liên tiếp của Simulator, nên mỗi lần chạy suy luận thấy trọn dữ liệu của 3 lần phát gần nhất.
- Chu kỳ chạy mỗi 5 phút. Nên đặt cron `1-59/5 * * * *` để chạy sau mốc 1 phút, cho log cuối cửa sổ kịp về Mongo.
- Log gửi lệch quá −2 giờ hoặc +5 phút so với giờ App bị từ chối (`rejected`).

### Một chu kỳ điển hình
| Giờ (UTC) | Việc xảy ra |
|---|---|
| 03:25 – 03:30 | Simulator gửi đoạn thứ N cho từng thiết bị; Mongo nhận log |
| 03:31 | Runner chạy chu kỳ τ = 03:30: đọc (03:15, 03:30] |
| 03:31 + vài giây | AI chấm điểm từng thiết bị, ghi kết quả, phát sự kiện |
| ngay sau đó | Màn hình nhận `RunCompleted`, làm mới danh sách cảnh báo |
| 03:30 – 03:35 | Simulator gửi đoạn thứ N+1 cho chu kỳ kế tiếp |

## 4. Dựng một buổi demo (theo thứ tự)

### 4.1 Chuẩn bị một lần
1. **Hạ tầng sẵn sàng**: Postgres, Redis, RabbitMQ, MongoDB, MinIO, AI server (`GET /health` của App trả 200). Triển khai theo `DEPLOY.md`.
2. **Mô hình**: có đúng một phiên bản mô hình đang kích hoạt (`Models`), gắn với từ điển mẫu log (`LogDictionaries`). Nếu không, chu kỳ suy luận báo lỗi "Chưa có phiên bản mô hình nào được kích hoạt".
3. **Chính sách cảnh báo** (`/api/alert-policy`): ví dụ ngưỡng thiết bị 0.5, Top N nguyên nhân 5.
4. **Job suy luận**: trang admin **Tác vụ**, tạo job worker `InferenceWorker`, cron `1-59/5 * * * *`. Chỉ giữ **một** job suy luận; tắt `DemoReplayWorker` và job thử (`test2`) để không va chạm.
5. **Runner đã đăng ký**: trang **Host tác vụ** thấy host runner đang hoạt động.

### 4.2 Bật Simulator
1. Mở Simulator (`127.0.0.1:5200` trên VPS worker, thường qua SSH tunnel).
2. Trang **Cấu hình**: URL của App, tài khoản admin (chỉ để tạo thiết bị và cấp khóa), file dữ liệu (đã đóng sẵn trong image).
3. Trang **Thêm thiết bị**: chọn thiết bị hoặc "thêm N thiết bị đầu tiên". Simulator tự đăng nhập App, tạo thiết bị nếu chưa có và cấp khóa API.
4. Trang **Thiết bị**: bấm **Bắt đầu phát**.
5. Muốn thấy cảnh báo nhanh: bấm **Tới sự cố** ở một thiết bị, nó nhảy tới đoạn dẫn đến sự cố (sau vài đoạn bình thường).

### 4.3 Theo dõi trong lúc chạy
| Xem ở đâu | Thấy gì | Dấu hiệu bình thường |
|---|---|---|
| Simulator → Thiết bị | Số đã gửi, lỗi, lần gửi cuối, trạng thái | "Đã gửi" tăng, "Lỗi" bằng 0 |
| Admin → **Theo dõi demo** | Số sự kiện vào Mongo trong 1/5/15 phút, thiết bị đang gửi, chu kỳ gần nhất | Số sự kiện 5 phút > 0 và số thiết bị đang gửi bằng số thiết bị bật |
| Admin → **Tác vụ** | Lần chạy của `InferenceWorker` | Trạng thái Done mỗi 5 phút |
| Admin → **Nhật ký hệ thống** | Log App và Runner | Không có lỗi `23505`, kết nối AI/Mongo |
| Dashboard | Danh sách cảnh báo mới sau mỗi chu kỳ | Thiết bị có xác suất cao xuất hiện đầu danh sách |

## 5. Dữ liệu trong demo hiển thị thế nào

- **Danh sách cảnh báo**: mặc định chỉ các thiết bị bị cảnh báo (đạt hoặc vượt ngưỡng) của chu kỳ mới nhất, xếp theo xác suất giảm dần. Gửi `onlyAlerts=false` để xem mọi thiết bị; chọn chu kỳ cũ bằng `GET /api/runs`.
- **Chất lượng dữ liệu**: số log, tỉ lệ `[UNK]` theo chu kỳ; thiết bị không có log trong cửa sổ được đánh dấu mất log.
- **Lịch sử thiết bị**: đường xác suất theo thời gian, điểm cảnh báo được đánh dấu.

## 6. Phần chưa có trong demo (cần nói rõ khi trình bày)

| Hạng mục | Tình trạng |
|---|---|
| Gợi ý nguyên nhân (mẫu log đóng góp `ct`) | Chưa có: AI server hiện chỉ trả logits |
| LightGBM và xác suất kết hợp | Chưa có (thiếu SNMP): `pCombined = pART` |
| PSI | Chưa có: thiếu phân phối tham chiếu của tập huấn luyện |
| Danh sách log thô và vị trí của thiết bị | Chưa có API |
| Simulator | Công cụ demo, không thuộc hệ thống theo báo cáo (báo cáo lấy cửa sổ từ Insights zone) |

## 7. Lỗi hay gặp khi demo

| Hiện tượng | Kiểm tra |
|---|---|
| Không có cảnh báo, "mất log" nhiều | Simulator đã bật đủ thiết bị chưa; "Theo dõi demo" có sự kiện vào Mongo không; log bị từ chối do lệch giờ không |
| Màn hình không tự cập nhật | Hub `/hubs/monitor` (nginx có header WebSocket chưa; Redis truy cập được chưa) |
| Chu kỳ báo Failed | Xem cột lỗi trong trang Tác vụ; thường là AI server không truy cập được hoặc trùng khóa `LogWindows` do hai job cùng chạy |
| Giờ trên Simulator lệch 7 tiếng | Container chạy UTC; đã đặt `TZ=Asia/Ho_Chi_Minh` cho Simulator. Gửi log vẫn dùng UTC |
| Chu kỳ không chạy | Job chưa bật, runner chưa đăng ký, hoặc cron sai múi giờ (`JOB_CRON_TIMEZONE`) |

Xử lý sự cố triển khai chi tiết: `DEPLOY.md` mục 7. Cách dùng Simulator đầy đủ: `ART.Simulator/README.md`.
