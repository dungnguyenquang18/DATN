# Kế hoạch chuyển đổi triển khai

Tài liệu có hai phần: đưa thay đổi này vào hệ thống đang chạy (phần A) và chuyển hệ thống sang server mới (phần B, C). Cấu hình chi tiết từng thành phần xem [DEPLOY.md](DEPLOY.md).

## 1. Trước và sau

| Nội dung | Trước | Sau |
|---|---|---|
| Nơi triển khai | CI chỉ đẩy lên môi trường `test` | Chạy tay và chọn môi trường; mỗi server hoặc doanh nghiệp một bộ secret |
| Thành phần | Luôn triển khai cả App và Runner | Chọn `all`, `app` hoặc `worker` |
| Simulator | Bắt buộc đi kèm Runner | Tắt bằng `SIM_REPLICAS=0` |
| Hạ tầng cho server mới | Dựng tay từng dịch vụ | `docker-compose.infra.yml`: Postgres, Redis, RabbitMQ, MongoDB |
| AI server | Script cho máy Windows | Thêm `docker-compose.yml` cho Linux, dùng CPU hoặc GPU |
| Cloudinary | Thiếu cấu hình thì App không khởi động | Để trống được, chỉ báo lỗi khi tải ảnh |

**Không đổi:** đẩy lên `deploy_test` vẫn triển khai lên môi trường `test` với các secret `TEST_*`; Simulator mặc định vẫn bật; `.env` trên hai VPS hiện tại không phải sửa; không có migration.

## 2. Phần A: đưa thay đổi vào hệ thống hiện tại

| Bước | Việc làm | Đạt khi |
|---|---|---|
| A1 | Trên VPS worker, kiểm tra `.env` có `SIM_BACKEND_URL`, `SIM_UI_USER`, `SIM_UI_PASSWORD` | Có đủ ba biến (trước đây cũng bắt buộc) |
| A2 | Merge vào `deploy_test` và push | Hai workflow `Deploy test`, `Deploy FE test` xanh |
| A3 | Kiểm tra hệ thống | `/health` trả `Healthy`, Simulator còn chạy, chu kỳ dự báo kế tiếp hoàn thành |
| A4 | Merge vào `master` | Nút **Run workflow** xuất hiện (GitHub chỉ hiện nút khi tệp workflow có trên nhánh mặc định) |

**Quay lui:** `./run.sh <tag-cũ> app` trên VPS chính, `./run.sh <tag-cũ> worker` trên VPS worker. Bản mới không khỏe thì `run.sh` tự quay về bản trước.

## 3. Phần B: dựng server mới

### B1. Chọn cách bố trí

| Quy mô | Bố trí |
|---|---|
| Thử nghiệm | Một server chạy tất cả. `SSH_HOST` và `SSH_HOST_2` cùng trỏ về server đó, cùng thư mục triển khai |
| Vận hành thật | Tách App, Runner, hạ tầng, AI server. Các server nối với nhau qua mạng LAN hoặc VPN |
| Đã có sẵn dịch vụ | Dùng Postgres, Redis, RabbitMQ, MongoDB của doanh nghiệp, bỏ qua bước B3 |

Mỗi server cần Docker Engine và Docker Compose plugin. AI server phải bật liên tục: AI server tắt thì các chu kỳ dự báo thất bại.

### B2. Tạo `.env`
Tạo thư mục triển khai, chép `BE/.env.example` thành `.env` rồi điền. Các biến phải để ý:

| Biến | Giá trị |
|---|---|
| `BASE_SECRETKEY` | Dựng mới: chuỗi ngẫu nhiên từ 32 ký tự. **Chuyển từ hệ thống cũ: giữ nguyên giá trị cũ**, vì mật khẩu tài khoản được băm bằng khóa này |
| `INFRA_BIND` | IP nội bộ của server hạ tầng. Không dùng `0.0.0.0` hay IP công khai |
| Các chuỗi kết nối | Dùng IP nội bộ ở trên, **không dùng `localhost`**: trong container, `localhost` là chính container đó |
| `SIM_REPLICAS` | `0` với server thật |
| `MINIO_ENDPOINT` | Để trống nếu App và Runner chung server và thư mục triển khai. Khác server thì trỏ tới kho tương thích S3 |

### B3. Dựng hạ tầng
Chép `BE/deploy/docker-compose.infra.yml` vào cạnh `.env`:
```bash
docker compose -p art-infra -f docker-compose.infra.yml up -d --wait
```
Dữ liệu nằm trong volume `art-infra_*`. Không chạy `down -v`: lệnh đó xóa hết dữ liệu.

### B4. Dựng AI server
Chép thư mục `logTransformer/deploy-art-ai` lên server AI, tạo `.env` gồm `API_KEY` và `AI_BIND`, rồi chạy `docker compose up -d --build --wait`. Đặt `AI_SERVER_URL`, `AI_SERVER_API_KEY` tương ứng trong `.env` của App và Runner. Có GPU thì xem README của thư mục đó.

### B5. Khai báo trên GitHub
1. **Settings → Environments → New environment**, ví dụ `doanh-nghiep-a`.
2. Thêm secret với tên **không có tiền tố `TEST_`**:

| Secret | Ý nghĩa |
|---|---|
| `SSH_HOST`, `SSH_USER`, `SSH_KEY`, `SSH_PORT`, `DEPLOY_PATH` | Server chạy App và FE |
| `SSH_HOST_2`, `SSH_USER_2`, `SSH_KEY_2`, `SSH_PORT_2`, `DEPLOY_PATH_2` | Server chạy Runner |
| `FE_PATH` (tùy chọn) | Thư mục FE, mặc định `/var/www/art-fe` |

Thiếu secret thì lần triển khai thất bại, không bao giờ rơi về server `test`.

### B6. Triển khai
1. Cấu hình nginx theo DEPLOY.md mục 4.2 và 4.4, đổi tên miền.
2. **Actions → Deploy test → Run workflow**: chọn nhánh, môi trường, `components = all`.
3. **Actions → Deploy FE test → Run workflow**: chọn cùng môi trường.

App tự tạo bảng và tài khoản `admin` (mật khẩu `BASE_ADMIN_PASSWORD`) ở lần chạy đầu.

### B7. Cấu hình lần đầu trên web (chỉ khi dựng mới, không chuyển dữ liệu)
1. **Phiên bản mô hình → Từ điển mẫu log:** nhập `dictionary.json`.
2. **Đăng ký phiên bản mới**, rồi **Kích hoạt**.
3. **Quản lý thiết bị:** thêm thiết bị và cấp khóa API.
4. Trang admin **Tác vụ:** tạo `InferenceWorker` và `InferenceDataCleanupWorker`, cron `1-59/5 * * * *`.

## 4. Phần C: chuyển dữ liệu từ hệ thống cũ

Làm B1 đến B5 trước trong lúc hệ thống cũ vẫn chạy, chỉ dừng hệ thống cũ ở bước C2.

| Dữ liệu | Có chuyển không |
|---|---|
| Postgres (thiết bị, tài khoản, mô hình, từ điển, dự báo) | **Bắt buộc** |
| Thư mục `models/` của AI server | **Bắt buộc**, giữ nguyên tên thư mục: hệ thống đối chiếu tên và mã băm |
| `data/uploads` trên VPS chính | Có, nếu dùng tải ảnh tại chỗ |
| MongoDB (log gần đây) | Tùy chọn. Bỏ qua thì chờ khoảng 15 phút để có đủ cửa sổ log mới |
| Redis, RabbitMQ | Không: chỉ có khóa, bộ đệm và hàng đợi tạm |
| Log tác vụ (MinIO) | Tùy chọn. Vẫn dùng kho cũ thì giữ nguyên `MINIO_*` |

Lệnh dưới chạy trong thư mục triển khai của server mới, với `<CŨ>` là máy chủ cũ. Phiên bản Postgres mới phải bằng hoặc cao hơn bản cũ (hiện tại là 16).

| Bước | Việc làm |
|---|---|
| C1 | Sao lưu thử và khôi phục thử một lần để biết mất bao lâu |
| C2 | **Dừng Runner và Simulator cũ trước, rồi dừng App cũ.** Hai Runner cùng ghi vào một DB sẽ trùng chu kỳ |
| C3 | Sao lưu và khôi phục Postgres, MongoDB (lệnh bên dưới) |
| C4 | Chép `models/`, `data/uploads` |
| C5 | Triển khai theo B6. App tự nâng cấp bảng nếu bản mới có migration |
| C6 | Kiểm tra theo mục 5, xong mới đổi DNS hoặc địa chỉ gửi log của thiết bị |

```bash
I="docker compose -p art-infra -f docker-compose.infra.yml"

# Postgres. Khôi phục vào DB trống, TRƯỚC khi chạy App lần đầu
$I exec -T postgres pg_dump "postgresql://<USER>:<MẬT_KHẨU>@<CŨ>:<CỔNG>/<DB>" -Fc --no-owner --no-acl > art.dump
$I exec -T postgres sh -c 'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --no-owner --no-acl --exit-on-error' < art.dump

# MongoDB (tùy chọn)
$I exec -T mongo mongodump --archive --gzip --uri "mongodb://<USER>:<MẬT_KHẨU>@<CŨ>:27017/?authSource=admin" -d art_logs > mongo.gz
$I exec -T mongo sh -c 'mongorestore --archive --gzip -u "$MONGO_INITDB_ROOT_USERNAME" -p "$MONGO_INITDB_ROOT_PASSWORD" --authenticationDatabase admin' < mongo.gz
```
Tệp sao lưu chứa toàn bộ dữ liệu, kể cả mã băm mật khẩu: không đưa vào git, xóa khi đã chuyển xong.

## 5. Kiểm tra sau khi chuyển

- [ ] `/health` trả `Healthy`, cả bốn mục `postgres`, `redis`, `mongo`, `aiServer` đều `ok`.
- [ ] Đăng nhập được bằng tài khoản cũ.
- [ ] Trang Phiên bản mô hình báo "AI server đang chạy đúng mô hình này".
- [ ] Trang Host tác vụ thấy Runner mới và **không còn** Runner cũ đang chạy.
- [ ] Ba chu kỳ dự báo liên tiếp hoàn thành, số thiết bị có dự báo tương đương trước khi chuyển.
- [ ] Bảng theo dõi cập nhật ngay sau mỗi chu kỳ (kết nối WebSocket hoạt động).

## 6. Quay lui khi chuyển server

Hệ thống cũ chỉ bị dừng, không bị xóa, nên quay lui là:
1. Dừng Runner mới, rồi App mới.
2. Trả DNS hoặc địa chỉ gửi log về server cũ.
3. Bật lại App cũ, rồi Runner và Simulator cũ.

Dữ liệu phát sinh trên server mới từ lúc chuyển sẽ không có ở server cũ. Giữ server cũ ít nhất một tuần sau khi chuyển rồi mới dọn.

## 7. Rủi ro

| Rủi ro | Cách tránh |
|---|---|
| Không ai đăng nhập được | Giữ nguyên `BASE_SECRETKEY` |
| Cơ sở dữ liệu lộ ra Internet | `INFRA_BIND`, `AI_BIND` là IP nội bộ. Cổng Docker mở ra không bị `ufw` chặn |
| Hai Runner chạy cùng lúc | Dừng Runner cũ trước khi bật Runner mới |
| AI server chạy sai mô hình | Chép đủ `models/`. Hệ thống đối chiếu mã băm đầu mỗi chu kỳ và tự nạp lại đúng bản |
| Không tải được mô hình lớn từ web | `client_max_body_size 300m` ở nginx trước App và trước AI server |
