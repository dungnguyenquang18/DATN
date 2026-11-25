# Hướng dẫn chạy LogBERT API trên máy chủ khác (Docker)

Image **`dungnq57/logbert-api:latest`** đã đóng gói sẵn code inference (`fastapi_infer.py`, `logbert/`), toàn bộ thư viện Python/PyTorch (CPU) và bộ model + vocab (`model_final.pt`, `vocab.pkl`, `dev_vocab.pkl`). Máy chủ đích chỉ cần cài **Docker** (không cần cài Python, PyTorch hay copy model riêng).

---

## 1. Yêu cầu trên máy đích

- Đã cài Docker Engine (`docker --version`).
- Kiến trúc máy: `linux/amd64` (x86_64 — chuẩn phổ biến trên hầu hết server/VPS/PC).
- Nếu repo `dungnq57/logbert-api` trên Docker Hub đang ở chế độ **Private**, đăng nhập trước khi pull:
  ```bash
  docker login -u dungnq57
  # Nhập Docker Hub Access Token khi được hỏi password
  ```
  *(Nếu repo đang để **Public** thì bỏ qua bước `docker login`.)*

---

## 2. Pull & chạy container

### Cách nhanh nhất (chạy background)

```bash
docker pull dungnq57/logbert-api:latest

docker run -d \
  --name logbert-api \
  --restart unless-stopped \
  -p 8000:8000 \
  -e API_KEY="thay-bang-secret-key-cua-ban" \
  dungnq57/logbert-api:latest
```

Kiểm tra container đang chạy và log khởi động:

```bash
docker ps
docker logs -f logbert-api
```

Khi thấy dòng `Application startup complete.` và `Uvicorn running on http://0.0.0.0:8000` là API đã sẵn sàng.

### Cách dùng Docker Compose (khuyên dùng trên server)

Tạo file `docker-compose.yml`:

```yaml
services:
  logbert-api:
    image: dungnq57/logbert-api:latest
    container_name: logbert-api
    restart: unless-stopped
    ports:
      - "8000:8000"
    environment:
      API_KEY: "thay-bang-secret-key-cua-ban"
      PORT: "8000"
      RATE_LIMIT_HEALTH: "60/minute"
      RATE_LIMIT_FORWARD: "100/minute"
      RATE_LIMIT_ROOTCAUSE: "100/minute"
```

Chạy:

```bash
docker compose up -d
```

---

## 3. Kiểm tra & gọi thử API

> Thay `thay-bang-secret-key-cua-ban` bằng `API_KEY` bạn đã truyền ở bước 2 (nếu không truyền `-e API_KEY=...`, giá trị mặc định trong image là `changeme`).

### 3.1. Health check (`GET /health`)

```bash
curl http://127.0.0.1:8000/health
```

Kết quả mong đợi:

```json
{
  "status": "ok",
  "model_loaded": true,
  "vocab_loaded": true,
  "device": "cpu"
}
```

### 3.2. Dự đoán bất thường (`POST /forward`)

> **Lưu ý:**
> - `input_ids` nhận **theo batch** (`List[List[int]]`), không cần các chuỗi dài bằng nhau.
> - `device_ids` (tuỳ chọn): truyền **1 index thiết bị cho mỗi chuỗi trong batch** dạng `List[int]` (ví dụ `[2, 5]`), API sẽ trả lại `device_ids` và giải mã `devices` (IP theo `dev_vocab.pkl`) để tiện truy xuất.
> - `batch_size` (tuỳ chọn): chia nhỏ mini-batch trên server nếu 1 request gửi quá nhiều chuỗi.
> - `prepend_sos`: nếu chuỗi `input_ids` **chưa có** token `<sos>` (`3`) ở đầu (ví dụ lấy trực tiếp từ file `.pkl`), truyền `"prepend_sos": true`. Nếu **đã có** `3` ở đầu, để `"prepend_sos": false` (mặc định).

```bash
curl -X POST http://127.0.0.1:8000/forward \
  -H "Content-Type: application/json" \
  -H "x-api-key: thay-bang-secret-key-cua-ban" \
  -d '{
    "input_ids": [
      [3623, 4122, 3623],
      [3623, 8069]
    ],
    "device_ids": [2, 3],
    "prepend_sos": true
  }'
```

### 3.3. Phân tích Root Cause (`POST /rootcause`)

**Cách 1: Truyền `input_ids` (ID token số nguyên) + `device_ids` theo batch**

```bash
curl -X POST http://127.0.0.1:8000/rootcause \
  -H "Content-Type: application/json" \
  -H "x-api-key: thay-bang-secret-key-cua-ban" \
  -d '{
    "input_ids": [
      [3623, 4122, 3623],
      [3623, 8069]
    ],
    "device_ids": [2, 3],
    "prepend_sos": true,
    "top_k": 5,
    "aggregate_by_token": true
  }'
```

**Cách 2: Truyền `tokens` (chuỗi log template thô — tự map qua `vocab.pkl` và tự thêm `<sos>`)**

```bash
curl -X POST http://127.0.0.1:8000/rootcause \
  -H "Content-Type: application/json" \
  -H "x-api-key: thay-bang-secret-key-cua-ban" \
  -d '{
    "tokens": [[
      "190 TIME DEVICE mgd PID <*> USER used <*> client to run command CMD",
      "28 TIME DEVICE authd PID <*> Status of radius server IPV4 set to <*> profile <*>"
    ]],
    "top_k": 5
  }'
```

---

## 4. Các biến môi trường tuỳ chỉnh

| Biến | Mặc định trong image | Ý nghĩa |
|---|---|---|
| `API_KEY` | `changeme` | Key xác thực qua header `x-api-key` cho `/forward` và `/rootcause` |
| `PORT` | `8000` | Cổng lắng nghe bên trong container |
| `MODEL_DIR` | `/app/model` | Thư mục chứa `model_final.pt`, `vocab.pkl`, `dev_vocab.pkl` |
| `MODEL_PATH` | *(rỗng)* | Trỏ thẳng tới file `.pt` khác (ghi đè `MODEL_DIR`) |
| `VOCAB_PATH` | *(tự lấy từ `MODEL_DIR`)* | Đường dẫn file `vocab.pkl` |
| `DEVICE_VOCAB_PATH` | *(tự lấy từ `MODEL_DIR`)* | Đường dẫn file `dev_vocab.pkl` |
| `RATE_LIMIT_HEALTH` | `60/minute` | Giới hạn request `/health` |
| `RATE_LIMIT_FORWARD` | `100/minute` | Giới hạn request `/forward` |
| `RATE_LIMIT_ROOTCAUSE` | `100/minute` | Giới hạn request `/rootcause` |

---

## 5. Thay model mới mà không cần build lại image

Nếu sau này train ra `outputs/run2/` trên máy chủ mới, bạn chỉ cần mount thư mục đó vào `/app/model`:

```bash
docker run -d \
  --name logbert-api \
  -p 8000:8000 \
  -e API_KEY="thay-bang-secret-key-cua-ban" \
  -v /duong-dan/outputs/run2:/app/model:ro \
  dungnq57/logbert-api:latest
```

---

## 6. Lệnh quản lý & cập nhật

```bash
# Dừng / khởi động lại
docker stop logbert-api
docker start logbert-api

# Cập nhật khi có bản image mới trên Docker Hub
docker pull dungnq57/logbert-api:latest
docker rm -f logbert-api
docker run -d --name logbert-api --restart unless-stopped -p 8000:8000 -e API_KEY="thay-bang-secret-key-cua-ban" dungnq57/logbert-api:latest
```
