using ART.BE.BL.Base;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.BL.ModelContext.Requests;

namespace ART.BE.BL.ModelContext.Services
{
    public interface IModelVersionService : ICRUDService<ModelVersion>
    {
        /// <summary>
        /// Yêu cầu AI server nạp mô hình rồi mới đổi bản đang kích hoạt (mỗi lúc chỉ một bản). AI server nạp lỗi thì giữ nguyên bản cũ.
        /// Gọi lại với bản đang kích hoạt để buộc AI server nạp lại.
        /// </summary>
        Task<ModelActivateResultDto> ActivateAsync(Guid id, CancellationToken ct = default);

        /// <summary>Đẩy tệp mô hình lên AI server. Sau đó đăng ký bằng CreateAsync với ModelKey là tên vừa đẩy.</summary>
        Task<AiServerModelDto> UploadAsync(string? name, IReadOnlyList<ModelUploadFile> files, CancellationToken ct = default);

        /// <summary>Quay về bản chạy ngay trước bản đang kích hoạt</summary>
        Task<ModelActivateResultDto> RollbackAsync(CancellationToken ct = default);

        /// <summary>Cho AI server nạp thử, không đổi bản đang phục vụ</summary>
        Task CheckAsync(Guid id, CancellationToken ct = default);

        /// <summary>Sửa tên, mô tả, chỉ số. Không đổi được mô hình và từ điển.</summary>
        Task<ModelVersionDto> UpdateInfoAsync(Guid id, ModelVersionUpdateRequest request);

        Task<ModelVersionDto> SetArchivedAsync(Guid id, bool isArchived);

        /// <summary>Xóa bản đăng ký nhầm: chỉ khi chưa từng kích hoạt và chưa có chu kỳ nào dùng</summary>
        Task RemoveAsync(Guid id);

        /// <summary>AI server đang chạy mô hình nào, có những mô hình nào, có khớp bản đang kích hoạt không</summary>
        Task<AiServerStatusDto> GetServerStatusAsync(CancellationToken ct = default);

        Task<List<ModelActivationDto>> GetActivationsAsync();

        /// <summary>Số mã trong từ điển của mô hình đang kích hoạt; null nếu chưa kích hoạt bản nào</summary>
        Task<int?> GetActiveConceptCountAsync();

        /// <summary>Tên mô hình đang kích hoạt trên AI server; null nếu chưa kích hoạt hoặc là bản ghi kiểu cũ</summary>
        Task<string?> GetActiveModelKeyAsync();
    }

    public interface ILogDictionaryService
    {
        Task<List<LogDictionaryDto>> GetAllAsync();

        /// <summary>Nhập một phiên bản từ điển mới. Từ điển đã nhập không sửa được vì dự báo cũ tra nội dung mẫu log qua nó.</summary>
        Task<LogDictionaryDto> CreateAsync(LogDictionaryCreateRequest request);
    }
}
