# ART Simulator

Dự án MVC giả lập các thiết bị mạng gửi log lên BE để demo luồng realtime. **Đây là công cụ demo, không phải thành phần của hệ thống theo báo cáo** (báo cáo lấy cửa sổ từ Insights zone; ở đây BE nhận log qua HTTP, lưu MongoDB và tự dựng cửa sổ 15 phút để mô phỏng nhánh đó).

## Luồng
```
Simulator (đoạn 5 phút lấy từ dataset)
   -- POST /api/ingest/logs  (header X-Api-Key, mỗi thiết bị một khóa) -->  BE
BE: xác thực khóa, kiểm tra mốc thời gian, concept ngoài từ điển -> [UNK], ghi MongoDB (collection log_events)
Job suy luận (cron, mỗi 5 phút): đọc 15 phút gần nhất từ MongoDB -> AI server -> dự báo/cảnh báo (Postgres)
BE phát sự kiện RunCompleted/RunFailed qua Redis -> SignalR hub /hubs/monitor -> dashboard NOC
```

## Chạy
1. Cần: BE (App) đang chạy, MongoDB (`docker compose --env-file .env -f deploy/docker-compose.mongo.local.yml up -d` trong thư mục `BE`), `MONGO_CONNECTION` trong `.env` của BE.
2. Tạo file dữ liệu phát lại (một lần) bằng `tools/pkl/export_sim.py`, đặt vào `ART.Simulator/data/` (xem phần dưới). File này chứa IP thiết bị nên KHÔNG đưa lên git; trên VPS đặt vào `./data/simulator/`.
3. Đặt biến môi trường `SIM_UI_USER`, `SIM_UI_PASSWORD` (đăng nhập giao diện), rồi `dotnet run --project ART.Simulator` (mặc định http://localhost:5200).
4. Trang **Cấu hình**: URL BE, tài khoản admin BE (chỉ để tạo thiết bị và cấp khóa), file dữ liệu, chu kỳ gửi.
5. Trang **Thêm thiết bị**: chọn thiết bị (hoặc "thêm N thiết bị đầu tiên"). Simulator đăng nhập BE, tạo thiết bị nếu chưa có và cấp khóa API.
6. Trang **Thiết bị**: bấm **Bắt đầu phát**. Mỗi thiết bị có nút Bật/Tắt, **Tới sự cố** (nhảy tới đoạn có nhãn sự cố, sau vài đoạn bình thường), Về đầu, Gỡ.

Cột **Nội dung đã gửi** của trang Thiết bị hiển thị lô log gửi gần nhất (mã khái niệm); nội dung dài được thu gọn, bấm để mở hết. Nút **Xem trực tiếp** mở bảng cập nhật mỗi 1,5 giây các sự kiện vừa gửi (giờ GMT+7), có Tạm dừng/Xóa/Đóng. Dữ liệu chỉ giữ trong bộ nhớ (1000 sự kiện gần nhất mỗi thiết bị), mất khi khởi động lại; trang tự làm mới 10 giây một lần, trừ khi đang xem trực tiếp hoặc đang mở nội dung.

Mỗi mốc 5 phút (đồng hồ thật), mỗi thiết bị lấy đoạn kế tiếp trong dữ liệu, rải đều các sự kiện trong 5 phút và gửi dần mỗi N giây. Cửa sổ 15 phút BE gom = 3 đoạn liên tiếp = cửa sổ gốc của dataset (khớp ~97% do ranh giới đầu ngày và chuỗi lặp).

## Hai chế độ gửi log (tab trên trang Thiết bị)
| Tab | Gửi gì | File dữ liệu | Mô hình phù hợp |
|---|---|---|---|
| Mã khái niệm (FPT) | `POST /api/ingest/logs` | `sim-2025-12-21.json.gz` | ART, Hồi quy logistic FPT |
| Log thô (BGL) | `POST /api/ingest/raw` | `sim-bgl.json.gz` | Hồi quy logistic BGL |

Mỗi tab có danh sách thiết bị riêng; bấm tab nào thì chỉ thiết bị của tab đó gửi log. Đổi mô hình trên trang Quản lý mô hình của hệ thống. Để mô hình không hợp với log thì hệ thống vẫn dự báo, chỉ kém chính xác hơn.

Tạo `sim-bgl.json.gz` bằng `logTransformer/deploy-art-ai/tools/export_sim_raw.py` (dữ liệu BGL của Loghub, CC-BY-4.0). Trên VPS đặt vào `./data/simulator/`.

## Tạo dữ liệu phát lại từ dataset (pkl)
pickle có thể chạy mã khi nạp, **chỉ mở trong container cách ly**:
```
docker run --rm --network none --read-only \
  -v <noc-data>:/data:ro -v <BE>/tools/pkl:/tools:ro -v <thư mục ra>:/out \
  art-pkl-inspect python -I /tools/export_sim.py /data/test_org/2025-12-21.pkl /out/sim-2025-12-21.json.gz
```
Image `art-pkl-inspect` = python:3.11-slim + pandas, numpy, pytz, python-dateutil.
`tools/pkl/export_vocab.py` tạo SQL nạp từ vựng (8.120 mẫu log) và IP thật của thiết bị.

## Lưu ý
- `data/config.json` chứa mật khẩu admin dạng chữ thường: chỉ dùng ở môi trường dev, thư mục `data/` đã nằm trong `.gitignore`.
- Dữ liệu chỉ có log đã gán mã khái niệm; giá trị tham số trong log gốc (IP, cổng...) đã bị che nên không tái tạo được.
