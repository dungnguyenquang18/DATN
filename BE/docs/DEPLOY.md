# Triển khai (môi trường test)

Triển khai tự động bằng GitHub Actions khi có commit mới trên nhánh **`deploy_test`**. Tài liệu mô tả quy trình merge, cấu hình hai máy chủ (VPS), cách vận hành và xử lý sự cố.

Dựng server mới, triển khai cho môi trường khác hoặc chuyển dữ liệu: xem [CHUYEN_DOI.md](CHUYEN_DOI.md).

## 1. Mô hình triển khai

```
                          ┌──────────── GitHub Actions (deploy-test.yml) ────────────┐
 build_be ──merge──▶ deploy_test ──push──▶  test → build 3 image → nén tar.gz → scp → ssh chạy run.sh │
                          └───────────────────────────────────────────────────────────┘
                                    │                                   │
                          VPS chính (secrets TEST_*)          VPS worker (secrets TEST_*_2)
                          └ App (art-be-app)                  └ Runner (art-be-runner)
                            nginx :443 → 127.0.0.1:APP_PORT     └ Simulator (art-be-sim) 127.0.0.1:SIM_PORT

 Dịch vụ dùng chung (đã có sẵn, không triển khai ở đây): Postgres, Redis, MongoDB, MinIO, RabbitMQ, AI server
```

| Thành phần | Chạy ở | Container | Cổng host |
|---|---|---|---|
| App (API, hub, trang admin) | VPS chính | `art-be-app` | `127.0.0.1:${APP_PORT}` (nginx proxy vào) |
| Runner (cron suy luận) | VPS worker | `art-be-runner` | không mở cổng |
| Simulator | VPS worker | `art-be-sim` | `127.0.0.1:${SIM_PORT}` (mặc định 5200) |

Nguyên tắc:
- **Không dùng DB local**: Postgres, Redis, MongoDB, MinIO đều ở máy chủ remote dùng chung (`BE/deploy/docker-compose.mongo.local.yml` chỉ để dev trên máy cá nhân).
- Hai VPS dùng **cùng giá trị** cho các biến kết nối (Postgres, Redis, Mongo, MinIO, RabbitMQ, AI server, `BASE_SECRETKEY`...).
- Runner không có giao diện web. Simulator có đăng nhập (`SIM_UI_USER`/`SIM_UI_PASSWORD`) nhưng vẫn chỉ bind `127.0.0.1`; truy cập qua SSH tunnel hoặc nginx.

## 2. Quy trình phát hành

Quy ước nhánh: code viết trên `build_be`, **chỉ merge `build_be` vào `deploy_test`** (không merge ngược lại). File triển khai chỉ tồn tại trên `deploy_test`:

| File | Nhánh |
|---|---|
| `.github/workflows/deploy-test.yml` | `deploy_test` |
| `BE/deploy/run.sh`, `docker-compose.test.yml`, `docker-compose.worker.yml` | `deploy_test` |
| `BE/Dockerfile.app`, `Dockerfile.jobrunner`, `Dockerfile.simulator` | `deploy_test` |

Các bước:
```bash
git checkout build_be
git add ... && git commit -m "feat: ..."          # commit code trên build_be
git checkout deploy_test
git merge build_be                                 # đưa code vào nhánh triển khai
git push origin deploy_test                        # kích hoạt CI/CD
```
Workflow chỉ chạy khi thay đổi nằm trong `BE/**` hoặc chính file workflow (hoặc chạy tay bằng `workflow_dispatch`). Chỉ commit file tài liệu trong `docs/` vẫn kích hoạt vì nằm dưới `BE/`.

## 3. Các bước của pipeline

| Job | Việc làm |
|---|---|
| `test` | `dotnet test BE/ART.BE.sln -c Release` |
| `build` | Build 3 image (`art-be-app`, `art-be-runner`, `art-be-sim`) gắn tag = 12 ký tự đầu của commit SHA, `docker save` nén `tar.gz`, đóng gói cùng `run.sh` và 2 file compose thành artifact |
| `deploy-app` | `scp` image App + `run.sh` + `docker-compose.test.yml` lên VPS chính, chạy `./run.sh <tag> app` |
| `deploy-worker` | `scp` image Runner + Simulator + `run.sh` + `docker-compose.worker.yml` lên VPS worker, chạy `./run.sh <tag> worker` |

Hai job deploy chạy song song, độc lập. Một bên lỗi thì bên kia vẫn có thể thành công. Push thì triển khai lên môi trường `test`; chạy tay (Run workflow) thì chọn được môi trường và thành phần. `concurrency` ngăn hai lần triển khai lên cùng môi trường chạy chồng nhau.

### Secrets cần có (Settings → Secrets → môi trường `test`)

| Secret | Ý nghĩa |
|---|---|
| `TEST_SSH_HOST`, `TEST_SSH_USER`, `TEST_SSH_KEY`, `TEST_SSH_PORT` (tùy chọn, mặc định 22) | Kết nối VPS chính |
| `TEST_DEPLOY_PATH` | Thư mục triển khai trên VPS chính (chứa `.env`) |
| `TEST_SSH_HOST_2`, `TEST_SSH_USER_2`, `TEST_SSH_KEY_2`, `TEST_SSH_PORT_2` | Kết nối VPS worker |
| `TEST_DEPLOY_PATH_2` | Thư mục triển khai trên VPS worker (chứa `.env`) |

`TEST_SSH_KEY*` là **khóa riêng** (private key); khóa công khai tương ứng phải nằm trong `~/.ssh/authorized_keys` của user đó trên VPS. Không bao giờ ghi giá trị secret vào tài liệu hoặc log.

Môi trường khác `test` dùng cùng các tên trên nhưng **bỏ tiền tố `TEST_`** (`SSH_HOST`, `DEPLOY_PATH`, `SSH_HOST_2`...).

## 4. Chuẩn bị VPS (làm một lần)

Mỗi VPS cần: Docker Engine + Docker Compose plugin, user SSH thuộc nhóm `docker`, thư mục triển khai (`TEST_DEPLOY_PATH*`).

### 4.1 File `.env` (tạo tay trong thư mục triển khai, không commit)
`run.sh` dừng với thông báo "Thiếu file .env" nếu chưa có. Mẫu đầy đủ: `BE/.env.example`. Lưu ý riêng:

| Biến | Ghi chú |
|---|---|
| `BASE_POSTGRES_CONNECTION_STRING` | Trỏ Postgres remote |
| `BASE_REDIS_CONNECTION_STRING` | Nếu Redis dùng chung với app khác, thêm **`,defaultDatabase=<số>`** (ví dụ 9) để khóa không lẫn nhau. Kênh pub/sub không phụ thuộc số DB |
| `MONGO_CONNECTION`, `MONGO_DB` | App **chỉ đọc `MONGO_CONNECTION`**. `authSource=admin` là DB lưu tài khoản root, không phải tên DB dữ liệu |
| `MINIO_*` | Cần ở **cả hai VPS** để App xem được log các lần chạy đã xong khi Runner ở máy khác |
| `AI_SERVER_URL`, `AI_SERVER_API_KEY`, `AI_UNK_CONCEPT_ID`, `AI_VOCAB_SIZE` | Cấu hình suy luận |
| `INFERENCE_SOURCE` | `auto` (Mongo nếu có `MONGO_CONNECTION`), `mongo` hoặc `postgres` |
| `JOB_CRON_TIMEZONE` | Múi giờ của cron (IANA, ví dụ `Asia/Bangkok`) |
| `TRUST_FORWARDED_HEADERS=true` | **Chỉ VPS chính**, khi chạy sau nginx, để lấy IP thật từ `X-Forwarded-For` |
| `APP_PORT` | **Chỉ VPS chính**, cổng nginx proxy vào (ví dụ 8001) |
| `RUNNER_NAME` | **Chỉ VPS worker**, đặt tên riêng để phân biệt host trên trang "Host tác vụ" |
| `SIM_BACKEND_URL` | **Chỉ VPS worker**, URL công khai của App (ví dụ `https://art.hoangcn.com`) |
| `SIM_REPLICAS` | **Chỉ VPS worker**; `0` = không chạy Simulator (server thật), mặc định `1` |
| `SIM_ADMIN_ACCOUNT`, `SIM_ADMIN_PASSWORD`, `SIM_PORT` | **Chỉ VPS worker**; tài khoản admin chỉ để Simulator tạo thiết bị và cấp khóa API |
| `SIM_UI_USER`, `SIM_UI_PASSWORD` | **Chỉ VPS worker, bắt buộc khi bật Simulator**; tài khoản đăng nhập giao diện Simulator (thiếu thì `run.sh` dừng). File dữ liệu phát lại `sim-2025-12-21.json.gz` không còn đóng vào image: đặt vào `./data/simulator/` một lần |

> `env_file` chỉ được đọc **khi container được tạo**. Sửa `.env` xong phải tạo lại container: `docker compose -p <project> -f <file> up -d --force-recreate`. `docker restart` không nạp lại biến.

### 4.2 Nginx cho VPS chính
Cần header WebSocket cho SignalR (`/hubs/monitor`, `/hubs/jobs`). Khai báo `map` ở cấp `http`:
```nginx
map $http_upgrade $connection_upgrade { default upgrade; '' close; }

server {
    listen 443 ssl;
    server_name art.hoangcn.com;
    # ssl_certificate ... (Let's Encrypt)
    client_max_body_size 300m;                     # mặc định 1m không đủ để tải tệp mô hình lên

    location / {
        proxy_pass http://127.0.0.1:8001;          # trùng APP_PORT
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $connection_upgrade;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_read_timeout 3600s;
        proxy_send_timeout 3600s;
        proxy_buffering off;
    }
}
```
Thiếu `Upgrade`/`Connection` hoặc `proxy_read_timeout` quá ngắn thì hub báo lỗi kết nối. Kiểm tra bằng tab Network (lọc `WS`): `/hubs/monitor` phải trả `101 Switching Protocols`. Áp dụng: `sudo nginx -t && sudo systemctl reload nginx`.

### 4.3 Mở cổng cho VPS worker
Các dịch vụ dùng chung phải cho phép IP của VPS worker: Postgres, Redis, RabbitMQ, MongoDB, MinIO, AI server, và URL công khai của App.

AI server chạy riêng, cách cài đặt và thêm mô hình: `logTransformer/deploy-art-ai/README.md`.

### 4.4 Giao diện FE (tĩnh) trên VPS chính
Workflow `.github/workflows/deploy-fe-test.yml` (chạy khi đẩy `FE/**` lên `deploy_test`, hoặc chạy tay `workflow_dispatch`): build FE bằng Vite với `VITE_API_BASE_URL` để trống (FE gọi `/api` và `/hubs` cùng origin), nén `dist`, `scp` lên VPS chính, giải nén vào `$FE/releases/<tag>` rồi đổi symlink `$FE/current`. Giữ 3 bản gần nhất để quay lui (`ln -sfn $FE/releases/<tag-cũ> $FE/current`). Dùng chung các secret `TEST_SSH_*`, `TEST_DEPLOY_PATH`; thư mục `$FE` mặc định `/var/www/art-fe`, đổi bằng secret tùy chọn `TEST_FE_PATH`.

Chuẩn bị một lần trên VPS chính (thay `deploy` bằng user SSH của secret `TEST_SSH_USER`):
```bash
sudo mkdir -p /var/www/art-fe && sudo chown deploy: /var/www/art-fe
```
Nginx: FE ở `/`, các đường dẫn của BE đi qua proxy. Dùng cùng origin nên cookie đăng nhập hoạt động mà không cần CORS.
```nginx
map $http_upgrade $connection_upgrade { default upgrade; '' close; }

server {
    listen 443 ssl;
    server_name art.hoangcn.com;
    # ssl_certificate ... (Let's Encrypt)

    root /var/www/art-fe/current;
    index index.html;

    # FE: file băm tên trong /assets giữ cache lâu, index.html không cache
    location /assets/ { expires 1y; add_header Cache-Control "public, immutable"; try_files $uri =404; }
    location = /index.html { add_header Cache-Control "no-store"; }
    location / { try_files $uri $uri/ /index.html; }     # vue-router (history mode)

    # BE: API, SignalR, health, swagger, trang quản trị (/admin, gồm /admin/login) và tài nguyên của nó
    location ~ ^/(api|hubs|health|swagger|admin|css|js|uploads|forbidden|favicon.ico) {
        proxy_pass http://127.0.0.1:8001;          # trùng APP_PORT
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $connection_upgrade;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_read_timeout 3600s;
        proxy_send_timeout 3600s;
        proxy_buffering off;
    }
}
```
Lưu ý: `/assets` của FE trùng tên với thư mục `wwwroot/assets` của BE, nên không proxy `/assets` về BE; trang Razor của BE (Admin/Monitor, `/css`, `/js`) không còn ở gốc, nếu cần thì thêm `location` riêng cho chúng. `/uploads/public` cũng thêm vào regex nếu dùng. Kiểm tra: `curl -I https://art.hoangcn.com/` trả `200` và `text/html`, mở thẳng `/dashboard` không bị `404`, `/health` trả `Healthy`.

## 5. Hoạt động của `run.sh`

Cách dùng: `./run.sh <image-tag> [app|worker]` (mặc định `app`).

| Vai trò | Project compose | File compose | Image | Container |
|---|---|---|---|---|
| `app` | `art-be-test` | `docker-compose.test.yml` | `art-be-app` | `art-be-app` |
| `worker` | `art-be-worker` | `docker-compose.worker.yml` | `art-be-runner`, `art-be-sim` | `art-be-runner`, `art-be-sim` |

Trình tự:
1. Kiểm tra `.env` và tạo thư mục dữ liệu (`data/...`).
2. **Kiểm tra an toàn**: nếu đã có container trùng tên nhưng thuộc project compose khác thì **dừng hẳn**, không động vào container đó.
3. `docker load` các file `tar.gz` rồi xóa file.
4. `docker compose -p <project> up -d` (chỉ tạo lại container của project này).
5. Chờ khỏe tối đa ~120 giây:
   - `app`: `GET http://127.0.0.1:${APP_PORT}/health` trả 200 (200 gồm cả `Degraded`, khi AI server tạm tắt).
   - `worker`: `GET http://127.0.0.1:${SIM_PORT}/healthz` trả "ok", sau đó runner và simulator cùng ở trạng thái `running` sau 10 giây. Với `SIM_REPLICAS=0`: runner chạy liên tục 10 giây không khởi động lại.
6. Thành công: ghi tag vào `.current_tag` (`.current_tag.worker` cho worker), giữ lại tag hiện tại và tag trước để quay lui, xóa image cũ **của chính project này**. In `BUILD SUCCESS`.
7. Thất bại: in log container, **tự quay về tag trước** nếu image còn, in `BUILD FAILED`, thoát mã 1 (job CD đỏ).

Cam kết an toàn: không dùng `--remove-orphans`, không `docker image prune`, không dừng container ngoài project của mình.

### Rollback thủ công
```bash
./run.sh <tag-cũ> app        # hoặc worker; image cũ còn trên máy (giữ tag hiện tại + tag trước)
```

## 6. Kiểm tra sau triển khai

| Việc | Lệnh / cách làm |
|---|---|
| App sống | `curl -s https://<domain>/health` (trả JSON `postgres`, `redis`, `aiServer`) |
| Container đang chạy | `docker ps --filter name=art-be` |
| Log container | `docker logs --tail 100 art-be-app` / `art-be-runner` / `art-be-sim` |
| Runner đăng ký | Trang admin **Host tác vụ** thấy host runner |
| Job suy luận | Trang admin **Tác vụ**: job `InferenceWorker`, cron `*/5` hoặc `1-59/5` |
| Hub | Trang **Theo dõi demo** (`/admin/monitor`) nhận được sự kiện sau mỗi chu kỳ |
| Múi giờ Simulator | `docker exec art-be-sim date` ra giờ +07 |

## 7. Xử lý sự cố thường gặp

| Triệu chứng | Nguyên nhân và cách xử lý |
|---|---|
| `ssh: unable to authenticate ... publickey` | Khóa riêng trong secret không khớp khóa công khai trong `authorized_keys`, hoặc sai `USER`/`PORT` |
| `Thiếu file .env` | Chưa tạo `.env` trong `TEST_DEPLOY_PATH*` |
| `Container '...' đã tồn tại nhưng thuộc project '...'` | Có container ART cũ chạy ngoài project compose. Kiểm tra rồi tự `docker rm -f <tên>` nếu chắc chắn đó là bản cũ |
| `BUILD FAILED` nhưng container vẫn chạy (worker) | Bước chờ khỏe không gọi được `/healthz`. Xem dòng `curl cuối` và `cổng=` trong log; kiểm tra `SIM_PORT` trong `.env`, `docker port art-be-sim`, `ss -ltnp \| grep <cổng>` |
| Sửa `.env` nhưng hành vi không đổi | Dùng `up -d --force-recreate`, `restart` không nạp lại `.env` |
| Thống kê lẫn với app khác dùng chung Redis | Thêm `defaultDatabase=<số>` vào `BASE_REDIS_CONNECTION_STRING` rồi tạo lại container |
| Thống kê IP luôn là IP nginx | Bật `TRUST_FORWARDED_HEADERS=true` và nginx phải gửi `X-Forwarded-For` |
| Hub `/hubs/monitor` lỗi kết nối | Thiếu header WebSocket trong nginx (mục 4.2), hoặc Redis không truy cập được từ VPS |
| Runner lỗi `23505 ... IX_LogWindows_DeviceId_WindowEndUtc` | Hai job cùng chạy một chu kỳ (ví dụ `*/5` và `*/2` trùng phút). Tắt job thừa; code đã bỏ qua bản sao trùng ở bước ghi `LogWindows` |
| Chỉ ít thiết bị có log trong cửa sổ | Kiểm tra Simulator đã bật đủ thiết bị, khóa API còn hạn, log không bị App từ chối (lệch giờ quá −2 giờ / +5 phút) |
| Giờ trên Simulator lệch 7 tiếng | Container chạy UTC; đã đặt `TZ=Asia/Ho_Chi_Minh` cho `art-be-sim` trong `docker-compose.worker.yml`. Gửi log vẫn dùng UTC, đừng đổi |

## 8. Việc nên làm trước mỗi lần phát hành
- [ ] `dotnet build` và `dotnet test` pass trên `build_be`.
- [ ] Nếu thêm biến môi trường mới: cập nhật `BE/.env.example` **và** `.env` trên cả hai VPS (nếu cần), rồi `--force-recreate`.
- [ ] Nếu thêm migration: App tự migrate khi khởi động; kiểm tra log `art-be-app`.
- [ ] Nếu đổi cổng hoặc tên container: cập nhật compose, nginx và tài liệu này.
