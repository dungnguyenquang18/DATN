# API giám sát và dự báo sự cố

Mọi API yêu cầu đăng nhập. Action mới tự được quét vào bảng quyền (`{Controller}.{Action}`), mặc định chỉ Admin: cần cấp quyền cho vai trò `Noc` ở trang Vai trò và quyền để kỹ sư NOC dùng được. Thời gian trong request và response là UTC.

## Đọc kết quả (vai trò Noc)
| Phương thức | Đường dẫn | Mô tả |
|---|---|---|
| GET | `/api/runs/latest` | Chu kỳ hoàn thành gần nhất (null nếu chưa có) |
| GET | `/api/alerts?runId=` | Cảnh báo của chu kỳ chỉ định, mặc định chu kỳ gần nhất; xác suất giảm dần |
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
| GET | `/api/models` | Danh sách phiên bản mô hình |
| POST | `/api/models` | Đăng ký phiên bản (chưa kích hoạt); `dictionaryVersion` phải có trong `LogDictionaries` |
| POST | `/api/models/{id}/activate` | Kích hoạt phiên bản, các bản khác bị tắt |
| GET / PUT | `/api/alert-policy` | Chính sách cảnh báo: `{ "mode": "Threshold" \| "TopN", "value": 0.5 }` |
| POST | `/api/inference/run?windowEnd=` | Chạy tay một chu kỳ (để thử); bỏ trống = cửa sổ log mới nhất |

Id trả về là `GuidId` của entity, không phải `Id` số.

## Chu kỳ suy luận
Worker `InferenceWorker` (JobRunner) gọi `IInferenceService.RunCycleAsync`. Tạo một Job loại `InferenceWorker` trên trang quản trị tác vụ, đặt cron `*/5 * * * *`.

Mỗi chu kỳ: lấy phiên bản mô hình đang kích hoạt, chọn τ (tham số `windowEnd` hoặc cửa sổ log mới nhất), với mỗi thiết bị đang giám sát lấy cửa sổ mới nhất trong (τ − 15 phút, τ], gọi AI server, ghi `Predictions`, áp chính sách cảnh báo, ghi `DeviceQualities` và `RunQualities`. Chạy lại cùng τ: chu kỳ đã `Done` thì bỏ qua, `Failed`/`Running` thì làm lại.

## Cấu hình (biến môi trường, xem `.env.example`)
`AI_SERVER_URL`, `AI_SERVER_API_KEY`, `AI_SERVER_TIMEOUT_SECONDS`, `AI_BATCH_SIZE`, `AI_MAX_TOKENS`, `AI_UNK_CONCEPT_ID`, `INFERENCE_WINDOW_MINUTES`. Biến này cần có cả ở App (chạy tay) lẫn JobRunner.

## Giới hạn hiện tại
- **Nguyên nhân** (`PredictionCause`): AI server `/forward` chỉ trả `logits`, chưa có điểm Ct theo mẫu log, nên `causes` đang rỗng.
- **LightGBM / xác suất kết hợp:** chưa có SNMP, `PLgbm` null, `PCombined = PArt`.
- **PSI:** null. **Tỉ lệ UNK:** chỉ tính khi đặt `AI_UNK_CONCEPT_ID`, ngược lại là 0.
- AI server không nhận mặt nạ đệm nên các chuỗi chỉ được gộp lô khi cùng độ dài; chuỗi rất dài có thể chậm trên CPU (dùng `AI_MAX_TOKENS` để cắt, nếu mô hình cho phép).
- Chưa có seed `LogDictionary`/`ModelVersion` và chưa có script nạp dataset, nên chu kỳ chưa chạy được cho đến khi có dữ liệu.
