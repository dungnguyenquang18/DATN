# AI server: quản lý nhiều mô hình

Lớp mỏng trên image `dungnq57/logbert-fastapi-full`: giữ nguyên kiến trúc ART và thư viện, thay phần API để đổi mô hình khi đang chạy.

| Tệp | Vai trò |
|---|---|
| `fastapi_infer.py` | API |
| `model_registry.py` | Đọc thư mục mô hình, mã băm, thống kê gợi ý log |
| `runtimes.py` | Cách chạy từng loại mô hình (`art`, `logreg`). Thêm loại mới: viết một lớp có `forward()` rồi khai báo trong `RUNTIMES` |
| `tools/train_logreg.py` | Huấn luyện và đóng gói mô hình thử nghiệm Hồi quy logistic |

## Cấu hình
| Biến | Ý nghĩa |
|---|---|
| `API_KEY` | Bắt buộc, trùng `AI_SERVER_API_KEY` của BE |
| `MODELS_DIR` | Thư mục chứa các mô hình. Không đặt thì chỉ chạy một mô hình ở `MODEL_DIR` như trước |
| `MODEL_DIR` | Mô hình dựng sẵn trong image; được liệt kê cùng kho và nạp mặc định lúc khởi động |
| `MODEL_NAME` | Đổi mô hình nạp lúc khởi động. Không bắt buộc: đầu mỗi chu kỳ BE tự yêu cầu nạp bản đang kích hoạt |
| `RATE_LIMIT_HEALTH`, `RATE_LIMIT_FORWARD`, `RATE_LIMIT_ADMIN` | Giới hạn tần suất |

## Thư mục mô hình
```
models/
  art-v2.5/      config.json, model.safetensors, concept_stats.json, manifest.json (tùy chọn)
  logreg-test/   manifest.json, model.npz, concept_stats.json
```
- Tên thư mục: chữ, số, `.`, `_`, `-`, tối đa 100 ký tự. Mỗi phiên bản một thư mục, **không sửa tệp sau khi đã đăng ký**: BE đối chiếu mã băm và sẽ từ chối.
- `manifest.json`: `type`, `vocab_size`, `dictionary_version`, `description`, `recommended_threshold`, `metrics` (`precision`, `recall`, `f1`, `auc_roc`). Các chỉ số được điền sẵn khi đăng ký.
- `concept_stats.json`: P(sự cố | mã khái niệm). Thiếu thì hệ thống vẫn dự báo nhưng không gợi ý mẫu log. Tạo cho ART bằng `BE/tools/pkl/export_concept_stats.py`.

## Triển khai trên máy Windows đang chạy container `art-ai`
Chạy `rebuild-art-ai.bat`: build image, gắn thư mục `models` cạnh tệp này vào `/models`, giữ container cũ tên `art-ai-old` và tự quay lại nếu bản mới không lên.

Mô hình ART dựng sẵn hiện ngay trong danh sách nhưng không kèm `concept_stats.json`. Để giữ chức năng gợi ý mẫu log, chép nó ra kho một lần:
```bat
docker exec art-ai printenv MODEL_DIR
docker cp art-ai:<MODEL_DIR> models\art-v2.5
copy ..\..\BE\ART.BE.IL\Inference\concept_stats.json models\art-v2.5\
```

## Thêm và đổi mô hình
1. Chép thư mục mô hình vào `models/` (không cần build lại hay khởi động lại).
2. Trang **Phiên bản mô hình** → "Mô hình có trên AI server" → **Đăng ký**.
3. **Nạp thử**, rồi **Kích hoạt**. Có vấn đề thì **Quay về bản trước**.

## API
Mọi API trừ `/health` cần header `x-api-key`.

| Method | Path | Mô tả |
|---|---|---|
| GET | `/health` | Mô hình đang chạy, mã băm, số mã |
| POST | `/forward` | `input_ids`, `device_ids`, `model` (tùy chọn; khác bản đang chạy thì 409) |
| GET | `/models` | Các mô hình trong kho, kèm lý do nếu lỗi |
| POST | `/models/{name}/check` | Nạp thử, không đổi bản đang chạy |
| POST | `/models/{name}/load` | Nạp xong mới thay bản đang chạy; lỗi 422 thì giữ bản cũ |
| GET | `/models/{name}/concept-stats` | Thống kê gợi ý log |

Nạp mô hình mới khi bản cũ còn phục vụ nên bộ nhớ phải đủ cho hai mô hình cùng lúc. Chạy một tiến trình uvicorn (mặc định): nhiều worker sẽ giữ mô hình khác nhau.

## Mô hình thử nghiệm Hồi quy logistic
```
pip install numpy scipy scikit-learn pandas pytz
python -I tools/train_logreg.py <thư mục dữ liệu .pkl theo ngày> --out models/logreg-test
```
Cùng thiết lập với mô hình trong báo cáo (chuẩn hóa, tham số, cách chia thời gian, cách chọn ngưỡng) nhưng khác đầu vào: báo cáo dùng vector đặc trưng dạng bảng, còn ở đây là số lần xuất hiện mã khái niệm vì đó là thứ hệ thống có khi vận hành. **Không dùng kết quả này thay số trong báo cáo.**

## Kiểm thử
```
pip install fastapi slowapi httpx pytest numpy python-dotenv scikit-learn
pytest tests
```
