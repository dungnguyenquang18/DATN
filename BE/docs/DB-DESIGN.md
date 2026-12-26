# Thiết kế CSDL: miền giám sát và dự báo sự cố

Tài liệu mô tả các bảng của ba context giám sát (`DeviceContext`, `ModelContext`, `InferenceContext`), thêm bởi migration `AddMonitoringDomain`, bảng `DeviceApiKeys` thêm bởi `AddDeviceApiKeys`, và collection MongoDB `log_events`. Các bảng của Identity, Job, System, Resource nằm ngoài phạm vi tài liệu này.

Nơi lưu dữ liệu:
- **PostgreSQL**: toàn bộ bảng bên dưới (cấu hình, kết quả dự báo, bản sao cửa sổ log).
- **MongoDB** (`log_events`): log thô theo thời gian thực, giữ ngắn hạn.
- **Redis**: thống kê lưu lượng, trạng thái chạy job, kênh sự kiện `monitor:run`. Không lưu kết quả dự báo.

## Nguyên tắc chung
- Mọi entity kế thừa `BaseEntity`: `Id` (long, PK), `GuidId` (unique), `CreatedAt/By`, `LastModifiedAt/By`. Các cột "người và thời điểm cập nhật" đều dùng `LastModified*`.
- Thời gian lưu UTC (hậu tố `Utc`). Dataset gốc dùng UTC+7, phải đổi khi nạp.
- Enum lưu dạng `int`. Tên bảng ở số nhiều, PascalCase.
- Người dùng và vai trò (`Noc`, `Admin`; `Noc` được seed cùng `Admin`, `User`) dùng lại bảng `Users`/`Roles` của Identity, không tạo bảng mới.

## Quan hệ
```
Device 1─n LogWindow
Device 1─n DeviceApiKey
Device 1─n Prediction, DeviceQuality
LogDictionary 1─n LogTemplate
LogDictionary 1─n ModelVersion
ModelVersion 1─n InferenceRun
ModelVersion 1─n ModelActivation
InferenceRun 1─n Prediction ─ 1─n PredictionCause
InferenceRun 1─1 RunQuality
InferenceRun 1─n DeviceQuality
AlertPolicy (độc lập)
```

## DeviceContext
| Bảng | Cột chính | Ràng buộc |
|---|---|---|
| `Devices` | `ExternalId` (khớp `device_id` dataset), `Ip`, `Hostname`, `IsMonitored` | unique `Ip`, unique `ExternalId` |
| `LogWindows` | `DeviceId`, `WindowStartUtc`, `WindowEndUtc`, `Tokens` (`integer[]`), `TokenCount`, `Label` (nullable) | unique (`DeviceId`, `WindowEndUtc`); index `WindowEndUtc` |
| `DeviceApiKeys` | `DeviceId`, `Name`, `KeyHash` (SHA-256 hex, 64 ký tự), `Prefix` (≤16 ký tự để nhận biết), `ExpiresAtUtc`, `RevokedAtUtc`, `LastUsedAtUtc` | unique `KeyHash`; index `DeviceId` |

- `LogWindows` có hai nguồn ghi: (1) dữ liệu lịch sử nạp từ dataset hoặc `DemoReplayWorker`, và (2) bản sao cửa sổ lấy từ MongoDB do `InferenceService` ghi mỗi chu kỳ để tra cứu về sau. Khi `INFERENCE_SOURCE=postgres`, job suy luận đọc cửa sổ từ bảng này (thay cho Insights zone của nền tảng dữ liệu gốc). `Label` chỉ có ở dữ liệu lịch sử.
- `DeviceApiKeys` chỉ lưu hash của khóa; khóa gốc hiện một lần khi tạo. Một thiết bị có thể có nhiều khóa để xoay vòng; khóa bị thu hồi hoặc hết hạn thì không dùng được.

## MongoDB: `log_events`
Mỗi sự kiện log một document, do `POST /api/ingest/logs` ghi:
```json
{ "_id": "ObjectId", "d": 12, "t": "2026-11-19T03:29:41.230Z", "c": 17 }
```
| Trường | Ý nghĩa |
|---|---|
| `d` | `Devices.Id` (số) |
| `t` | Thời điểm UTC của sự kiện |
| `c` | Mã khái niệm (concept); mã ≥ `AI_VOCAB_SIZE` đã đổi thành `[UNK]` |

Index: `(d, t)` cho truy vấn theo thiết bị; index TTL trên `t` tự xóa sau `MONGO_EVENT_TTL_HOURS` giờ (mặc định 24). Cơ sở dữ liệu mặc định `art_logs` (`MONGO_DB`). `InferenceService` đọc các sự kiện trong (τ − 15 phút, τ] và gom theo thiết bị thành chuỗi mã.

## ModelContext
| Bảng | Cột chính | Ràng buộc |
|---|---|---|
| `LogDictionaries` | `Version`, `ConceptCount` | unique `Version` |
| `LogTemplates` | `DictionaryId`, `ConceptId`, `Content` | unique (`DictionaryId`, `ConceptId`); xoá từ điển thì xoá mẫu |
| `ModelVersions` | `Name`, `ModelKey` (thư mục trên AI server), `ModelType`, `Sha256`, `ArtPath`, `LgbmPath`, `CombineWeight`, `DictionaryId`, `Description`, `Precision`, `Recall`, `F1`, `AucRoc`, `RecommendedThreshold`, `IsActive`, `IsArchived` | unique `Name`; **chỉ một dòng `IsActive = true`** (unique index có điều kiện) |
| `ModelActivations` | `ModelVersionId`, `PreviousModelVersionId`, `IsRollback`; ai và lúc nào ở `CreatedBy`, `CreatedAt` | FK `Restrict`: bản đã từng chạy không xóa được |

`ModelActivations` và các cột mới của `ModelVersions` thêm bởi migration `AddModelManagement`. `ModelKey` null là bản ghi kiểu cũ: hệ thống chỉ đối chiếu tên tệp, không tự nạp mô hình được.

Tên entity là `LogDictionary` (không dùng `Dictionary` vì trùng `System.Collections.Generic`).

## InferenceContext
| Bảng | Cột chính | Ràng buộc |
|---|---|---|
| `InferenceRuns` | `WindowStartUtc`, `WindowEndUtc` (τ), `StartedAtUtc`, `FinishedAtUtc`, `Status`, `Error`, `ModelVersionId` | unique `WindowEndUtc` (chạy lại không tạo trùng); index (`Status`, `WindowEndUtc`) |
| `Predictions` | `RunId`, `DeviceId`, `PArt`, `PLgbm`, `PCombined`, `IsAlert` | unique (`RunId`, `DeviceId`); index (`RunId`, `PCombined`) |
| `PredictionCauses` | `PredictionId`, `Rank`, `ConceptId`, `Ct`, `Occurrences` | unique (`PredictionId`, `Rank`) |
| `RunQualities` | `RunId`, `TotalLogs`, `UnkRate`, `Psi` (nullable, chưa tính vì thiếu phân phối tham chiếu) | unique `RunId` (1-1) |
| `DeviceQualities` | `RunId`, `DeviceId`, `LogCount`, `UnkRate`, `Status` | unique (`RunId`, `DeviceId`) |
| `AlertPolicies` | `Mode` (`Threshold`), `Value` | Top N (số thiết bị cảnh báo tối đa) lưu ở `Settings`, khóa `ALERT_TOP_N` |

Enum: `InferenceRunStatus` (Running, Done, Failed), `AlertMode` (Threshold; TopN là chế độ cũ), `DeviceQualityStatus` (Ok, MissingLog, HighUnk).

Xoá `InferenceRuns` sẽ xoá theo `Predictions`, `PredictionCauses`, `RunQualities`, `DeviceQualities`. Xoá `Devices` hoặc `ModelVersions` bị chặn nếu còn dữ liệu tham chiếu (`Restrict`).

## Điểm cần lưu ý
- Truy vết: `Prediction` không lưu phiên bản mô hình, suy ra qua `InferenceRun.ModelVersionId`, rồi `ModelVersion.DictionaryId`.
- `PredictionCause.ConceptId` không có FK, nội dung mẫu tra qua `LogTemplates` của từ điển trong phiên bản mô hình của chu kỳ.
- `LogWindows`, `Predictions`, `PredictionCauses` tăng đều theo thời gian; dùng worker `InferenceDataCleanupWorker` để xóa dữ liệu cũ. Mongo tự dọn nhờ TTL.
- `PredictionCauses` do BE ước lượng xấp xỉ cho thiết bị cảnh báo (xem `API.md`), không phải Ct chính thức của mô hình.
- `RunQualities.Psi` null cho đến khi cấp `PSI_REFERENCE_PATH`.
- Khóa duy nhất `(DeviceId, WindowEndUtc)` của `LogWindows` và `WindowEndUtc` của `InferenceRuns` dùng cùng mốc τ: hai tiến trình xử lý cùng τ có thể va khóa (đã xử lý riêng cho `LogWindows`). Tránh bật nhiều job `InferenceWorker`/`DemoReplayWorker` trùng lịch.
- Cửa sổ dataset nhiều khả năng không chồng lấn (15 phút), trong khi chu kỳ chạy 5 phút. Chưa xác minh bằng dữ liệu thật.

## Tạo migration mới
`dotnet ef migrations add <Ten> -p ART.BE.DL -s ART.BE.DL`
(Project `ART.BE.App` không tham chiếu `Microsoft.EntityFrameworkCore.Design` nên không dùng làm startup project.)
