using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.Shared.Exceptions;
using Mapster;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.ModelContext.Services.Impl
{
    public class ModelVersionService : CRUDService<ModelVersion>, IModelVersionService
    {
        private const int MaxActivationHistory = 50;
        private readonly IAiInferenceClient _ai;

        public ModelVersionService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork, IAiInferenceClient ai) : base(loggerFactory, unitOfWork)
        {
            _ai = ai;
        }

        protected override async Task BeforeCreateAsync<TCreateRequest>(ModelVersion entity, TCreateRequest request)
        {
            if (request is not ModelVersionCreateRequest r) return;

            var dictionary = await _unitOfWork.Repository<LogDictionary>().GetFirstAsync(d => d.Version == r.DictionaryVersion)
                ?? throw CustomException.BadRequest($"Không có phiên bản từ điển '{r.DictionaryVersion}'");

            entity.DictionaryId = dictionary.Id;
            entity.IsActive = false; // tạo xong phải gọi kích hoạt riêng
            entity.IsArchived = false;
            entity.ModelKey = string.IsNullOrWhiteSpace(r.ModelKey) ? null : r.ModelKey.Trim();

            if (entity.ModelKey == null)
            {
                if (string.IsNullOrWhiteSpace(r.ArtPath))
                    throw CustomException.BadRequest("Hãy chọn mô hình trên AI server hoặc nhập đường dẫn trọng số");
                return;
            }

            var info = await FindUsableModelAsync(entity.ModelKey, dictionary, null, CancellationToken.None);
            var duplicate = await _unitOfWork.Repository<ModelVersion>()
                .GetFirstAsync(m => m.ModelKey == entity.ModelKey && m.Sha256 == info.Sha256 && !m.IsArchived);
            if (duplicate != null)
                throw CustomException.BadRequest($"Mô hình này đã được đăng ký với tên '{duplicate.Name}'");

            entity.ModelType = info.Type;
            entity.Sha256 = info.Sha256;
            entity.ArtPath = $"{info.Name}/{info.ModelFile}";
            entity.Description ??= info.Description;
            entity.RecommendedThreshold ??= InUnitRange(info.RecommendedThreshold);
            entity.Precision ??= Metric(info, "precision");
            entity.Recall ??= Metric(info, "recall");
            entity.F1 ??= Metric(info, "f1");
            entity.AucRoc ??= Metric(info, "auc_roc");
        }

        public async Task<AiServerModelDto> UploadAsync(string? name, IReadOnlyList<ModelUploadFile> files, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(name)) throw CustomException.BadRequest("Hãy nhập tên mô hình");
            if (files.Count == 0) throw CustomException.BadRequest("Hãy chọn các tệp của mô hình");
            if (files.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != files.Count)
                throw CustomException.BadRequest("Có hai tệp trùng tên");
            if (!_ai.IsConfigured) throw CustomException.BadRequest("Chưa cấu hình AI_SERVER_URL");
            var info = await CallAiAsync(() => _ai.UploadModelAsync(name.Trim(), files, ct));
            _logger.LogInformation("Đã đẩy mô hình {Name} lên AI server", info.Name);
            return ToDto(info);
        }

        public Task<ModelActivateResultDto> ActivateAsync(Guid id, CancellationToken ct = default) => ActivateCoreAsync(id, false, ct);

        public async Task<ModelActivateResultDto> RollbackAsync(CancellationToken ct = default)
        {
            var current = await _unitOfWork.Repository<ModelVersion>().GetFirstAsync(m => m.IsActive)
                ?? throw CustomException.BadRequest("Chưa có phiên bản mô hình nào được kích hoạt");
            var last = (await _unitOfWork.Repository<ModelActivation>().GetAllAsync(
                a => a.ModelVersionId == current.Id && a.PreviousModelVersionId != null, 1, 1, a => a.Id, false)).FirstOrDefault()
                ?? throw CustomException.BadRequest("Không có phiên bản trước để quay về");
            var previous = await _unitOfWork.Repository<ModelVersion>().GetFirstAsync(m => m.Id == last.PreviousModelVersionId)
                ?? throw CustomException.BadRequest("Phiên bản trước không còn tồn tại");
            return await ActivateCoreAsync(previous.GuidId, true, ct);
        }

        private async Task<ModelActivateResultDto> ActivateCoreAsync(Guid id, bool isRollback, CancellationToken ct)
        {
            var repo = _unitOfWork.Repository<ModelVersion>();
            var target = await GetRequiredAsync(id);
            if (target.IsArchived)
                throw CustomException.BadRequest($"Phiên bản '{target.Name}' đã lưu trữ, hãy bỏ lưu trữ trước khi kích hoạt");

            var dictionary = await _unitOfWork.Repository<LogDictionary>().GetFirstAsync(d => d.Id == target.DictionaryId)
                ?? throw CustomException.BadRequest("Phiên bản mô hình không gắn với từ điển nào");

            var warnings = new List<string>();
            // Nạp trước, đổi cờ sau: mô hình hỏng thì CSDL không đổi và bản cũ vẫn phục vụ.
            // Nếu bước ghi CSDL lỗi sau khi đã nạp, chu kỳ kế tiếp tự nạp lại bản đang kích hoạt.
            var loadWarning = await LoadOnServerAsync(target, dictionary, ct);
            if (loadWarning != null) warnings.Add(loadWarning);

            if (!target.IsActive)
            {
                var active = await repo.GetAllAsync(m => m.IsActive && m.Id != target.Id);
                var previous = active.FirstOrDefault();

                await _unitOfWork.BeginTransactionAsync();
                try
                {
                    // tắt các bản khác trước để không vi phạm unique index (chỉ một IsActive = true)
                    foreach (var m in active) m.IsActive = false;
                    if (active.Count > 0) repo.Update(active.ToArray());
                    await _unitOfWork.SaveChangesAsync();

                    target.IsActive = true;
                    repo.Update(target);
                    _unitOfWork.Repository<ModelActivation>().Add(new ModelActivation
                    {
                        ModelVersionId = target.Id,
                        PreviousModelVersionId = previous?.Id,
                        IsRollback = isRollback
                    });
                    await _unitOfWork.SaveChangesAsync();
                    await _unitOfWork.CommitTransactionAsync();
                }
                catch
                {
                    await _unitOfWork.RollbackTransactionAsync();
                    throw;
                }
                _logger.LogInformation("Đã kích hoạt phiên bản mô hình {Name} (trước đó: {Previous})", target.Name, previous?.Name);
            }

            return new ModelActivateResultDto(ToDto(target, dictionary.Version), warnings.Count == 0 ? null : string.Join(". ", warnings));
        }

        /// <summary>Yêu cầu AI server nạp mô hình; trả về cảnh báo khi không điều khiển được AI server, ném lỗi khi nạp không thành công.</summary>
        private async Task<string?> LoadOnServerAsync(ModelVersion target, LogDictionary dictionary, CancellationToken ct)
        {
            if (!_ai.IsConfigured) return "Chưa cấu hình AI_SERVER_URL nên chưa nạp mô hình";

            var info = await CallAiAsync(() => _ai.GetInfoAsync(ct));
            if (!info.SupportsRegistry)
                return "AI server chưa bật quản lý nhiều mô hình (MODELS_DIR): hãy tự thay tệp mô hình và khởi động lại AI server";
            if (target.ModelKey == null)
                throw CustomException.BadRequest($"Phiên bản '{target.Name}' chưa gắn với mô hình nào trên AI server. Hãy đăng ký lại và chọn mô hình trong danh sách");

            await FindUsableModelAsync(target.ModelKey, dictionary, target.Sha256, ct);
            var loaded = await CallAiAsync(() => _ai.LoadModelAsync(target.ModelKey, ct));
            if (!loaded.Serves(target.ModelKey, target.Sha256))
                throw CustomException.BadRequest($"AI server chưa chuyển sang mô hình '{target.ModelKey}'");
            return null;
        }

        public async Task CheckAsync(Guid id, CancellationToken ct = default)
        {
            var model = await GetRequiredAsync(id);
            if (model.ModelKey == null)
                throw CustomException.BadRequest("Phiên bản này chưa gắn với mô hình trên AI server nên không kiểm tra được");
            var dictionary = await _unitOfWork.Repository<LogDictionary>().GetFirstAsync(d => d.Id == model.DictionaryId)
                ?? throw CustomException.BadRequest("Phiên bản mô hình không gắn với từ điển nào");
            await FindUsableModelAsync(model.ModelKey, dictionary, model.Sha256, ct);
            await CallAiAsync(async () => { await _ai.CheckModelAsync(model.ModelKey, ct); return true; });
        }

        /// <summary>Mô hình phải có trên AI server, không lỗi, cùng số mã với từ điển và (nếu đã đăng ký) chưa bị thay tệp</summary>
        private async Task<AiModelInfo> FindUsableModelAsync(string key, LogDictionary dictionary, string? expectedSha, CancellationToken ct)
        {
            if (!_ai.IsConfigured) throw CustomException.BadRequest("Chưa cấu hình AI_SERVER_URL");
            var models = await CallAiAsync(() => _ai.ListModelsAsync(ct));
            var info = models.FirstOrDefault(m => m.Name == key)
                ?? throw CustomException.BadRequest($"AI server không có mô hình '{key}'");
            if (info.Error != null)
                throw CustomException.BadRequest($"Mô hình '{key}' bị lỗi: {info.Error}");
            if (info.VocabSize != null && info.VocabSize != dictionary.ConceptCount)
                throw CustomException.BadRequest($"Mô hình '{key}' dùng {info.VocabSize} mã, từ điển '{dictionary.Version}' có {dictionary.ConceptCount} mã");
            if (!string.IsNullOrEmpty(expectedSha) && !string.Equals(expectedSha, info.Sha256, StringComparison.OrdinalIgnoreCase))
                throw CustomException.BadRequest($"Tệp trọng số của '{key}' đã bị thay sau khi đăng ký. Hãy đăng ký thành phiên bản mới");
            return info;
        }

        private static async Task<T> CallAiAsync<T>(Func<Task<T>> call)
        {
            try { return await call(); }
            catch (AiServerException ex) { throw CustomException.BadRequest("AI server: " + ex.Message); }
        }

        public async Task<ModelVersionDto> UpdateInfoAsync(Guid id, ModelVersionUpdateRequest request)
        {
            var model = await GetRequiredAsync(id);
            var name = request.Name!.Trim();
            if (await _unitOfWork.Repository<ModelVersion>().ExistsAsync(m => m.Name == name && m.Id != model.Id))
                throw CustomException.BadRequest($"Tên phiên bản '{name}' đã tồn tại");

            model.Name = name;
            model.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            model.Precision = request.Precision;
            model.Recall = request.Recall;
            model.F1 = request.F1;
            model.AucRoc = request.AucRoc;
            model.RecommendedThreshold = request.RecommendedThreshold;
            return await SaveAsync(model);
        }

        public async Task<ModelVersionDto> SetArchivedAsync(Guid id, bool isArchived)
        {
            var model = await GetRequiredAsync(id);
            if (isArchived && model.IsActive)
                throw CustomException.BadRequest("Không thể lưu trữ phiên bản đang kích hoạt");
            model.IsArchived = isArchived;
            return await SaveAsync(model);
        }

        public async Task RemoveAsync(Guid id)
        {
            var model = await GetRequiredAsync(id);
            if (model.IsActive)
                throw CustomException.BadRequest("Không thể xóa phiên bản đang kích hoạt");
            if (await _unitOfWork.Repository<InferenceRun>().ExistsAsync(r => r.ModelVersionId == model.Id)
                || await _unitOfWork.Repository<ModelActivation>().ExistsAsync(a => a.ModelVersionId == model.Id || a.PreviousModelVersionId == model.Id))
                throw CustomException.BadRequest("Phiên bản này đã được sử dụng nên không xóa được để giữ truy vết. Hãy chuyển sang lưu trữ");

            _unitOfWork.Repository<ModelVersion>().Delete(model);
            await _unitOfWork.SaveChangesAsync();
            _logger.LogInformation("Đã xóa phiên bản mô hình {Name}", model.Name);
        }

        public async Task<AiServerStatusDto> GetServerStatusAsync(CancellationToken ct = default)
        {
            var status = new AiServerStatusDto { Configured = _ai.IsConfigured };
            if (!status.Configured)
            {
                status.Message = "Chưa cấu hình AI_SERVER_URL";
                return status;
            }

            try
            {
                var info = await _ai.GetInfoAsync(ct);
                status.Reachable = true;
                status.SupportsRegistry = info.SupportsRegistry;
                status.LoadedModel = info.ModelName;
                status.LoadedFile = info.ModelFile;
                if (!info.SupportsRegistry)
                {
                    status.Message = "AI server chưa bật quản lý nhiều mô hình (MODELS_DIR), không đổi mô hình từ xa được";
                    return status;
                }

                status.Models = (await _ai.ListModelsAsync(ct)).Select(ToDto).ToList();

                var active = await _unitOfWork.Repository<ModelVersion>().GetFirstAsync(m => m.IsActive);
                if (active == null) return status;
                if (active.ModelKey == null)
                {
                    status.Message = $"Bản đang kích hoạt '{active.Name}' chưa gắn với mô hình trên AI server";
                    return status;
                }
                status.InSync = info.Serves(active.ModelKey, active.Sha256);
                if (status.InSync == false)
                    status.Message = $"AI server đang chạy '{info.ModelName ?? "chưa nạp mô hình"}', bản kích hoạt là '{active.ModelKey}'. Chu kỳ kế tiếp sẽ tự nạp lại";
            }
            catch (AiServerException ex)
            {
                status.Message = ex.Message;
            }
            return status;
        }

        public Task<List<ModelActivationDto>> GetActivationsAsync()
            => _unitOfWork.Repository<ModelActivation>().GetAllAsync(
                a => true,
                a => new ModelActivationDto(a.ModelVersion.Name, a.PreviousModelVersion != null ? a.PreviousModelVersion.Name : null,
                    a.IsRollback, a.CreatedAt, a.CreatedBy),
                1, MaxActivationHistory, a => a.Id, false);

        public async Task<int?> GetActiveConceptCountAsync()
            => await _unitOfWork.Repository<ModelVersion>().GetFirstAsync(m => m.IsActive, m => (int?)m.Dictionary.ConceptCount);

        public Task<string?> GetActiveModelKeyAsync()
            => _unitOfWork.Repository<ModelVersion>().GetFirstAsync(m => m.IsActive, m => m.ModelKey);

        private async Task<ModelVersion> GetRequiredAsync(Guid id)
            => await _unitOfWork.Repository<ModelVersion>().GetFirstAsync(m => m.GuidId == id)
               ?? throw CustomException.NotFound($"Không tìm thấy phiên bản mô hình với ID = {id}");

        private async Task<ModelVersionDto> SaveAsync(ModelVersion model)
        {
            _unitOfWork.Repository<ModelVersion>().Update(model);
            await _unitOfWork.SaveChangesAsync();
            var version = await _unitOfWork.Repository<LogDictionary>().GetFirstAsync(d => d.Id == model.DictionaryId, d => d.Version);
            return ToDto(model, version ?? string.Empty);
        }

        private static ModelVersionDto ToDto(ModelVersion m, string dictionaryVersion) => new()
        {
            Id = m.GuidId,
            Name = m.Name,
            ModelKey = m.ModelKey,
            ModelType = m.ModelType,
            Sha256 = m.Sha256,
            ArtPath = m.ArtPath,
            LgbmPath = m.LgbmPath,
            CombineWeight = m.CombineWeight,
            DictionaryVersion = dictionaryVersion,
            Description = m.Description,
            Precision = m.Precision,
            Recall = m.Recall,
            F1 = m.F1,
            AucRoc = m.AucRoc,
            RecommendedThreshold = m.RecommendedThreshold,
            IsActive = m.IsActive,
            IsArchived = m.IsArchived,
            CreatedAt = m.CreatedAt
        };

        private static AiServerModelDto ToDto(AiModelInfo m) => new()
        {
            Name = m.Name,
            Type = m.Type,
            ModelFile = m.ModelFile,
            Sha256 = m.Sha256,
            VocabSize = m.VocabSize,
            HasConceptStats = m.HasConceptStats,
            DictionaryVersion = m.DictionaryVersion,
            Description = m.Description,
            RecommendedThreshold = InUnitRange(m.RecommendedThreshold),
            Precision = Metric(m, "precision"),
            Recall = Metric(m, "recall"),
            F1 = Metric(m, "f1"),
            AucRoc = Metric(m, "auc_roc"),
            Error = m.Error
        };

        private static double? Metric(AiModelInfo info, string key) => InUnitRange(info.Metrics.GetValueOrDefault(key));

        private static double? InUnitRange(double? v) => v is >= 0 and <= 1 ? v : null;
    }
}
