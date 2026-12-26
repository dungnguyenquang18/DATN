namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>Một chuỗi đầu vào gửi tới dịch vụ suy luận (AI server)</summary>
    public record AiForwardItem(IReadOnlyList<int> InputIds, IReadOnlyList<int> DeviceIds);

    /// <summary>
    /// Thông tin AI server báo qua GET /health. Trường null = bản AI server cũ không báo.
    /// SupportsRegistry = AI server quản lý nhiều mô hình (đặt MODELS_DIR) nên BE có thể yêu cầu đổi mô hình khi đang chạy.
    /// </summary>
    public record AiServerInfo(bool ModelLoaded, string? ModelFile, int? VocabSize,
        string? ModelName = null, string? Sha256 = null, bool SupportsRegistry = false)
    {
        /// <summary>AI server có đang chạy đúng mô hình này không. Bản ghi không có mã băm thì chỉ so tên.</summary>
        public bool Serves(string modelKey, string? sha256)
            => ModelLoaded && ModelName == modelKey
               && (string.IsNullOrEmpty(sha256) || string.Equals(Sha256, sha256, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Một mô hình có trên AI server. Error khác null = thư mục mô hình lỗi, không nạp được.</summary>
    public record AiModelInfo(string Name, string? Type, string? ModelFile, string? Sha256, int? VocabSize,
        bool HasConceptStats, string? DictionaryVersion, string? Description, double? RecommendedThreshold,
        IReadOnlyDictionary<string, double?> Metrics, string? Error);

    /// <summary>Một tệp của mô hình cần đẩy lên AI server</summary>
    public record ModelUploadFile(string Name, Stream Content);

    /// <summary>Một dòng log thô. Severity theo thang syslog 0 (nặng nhất) đến 7, null nếu không biết.</summary>
    public record RawLogMessage(string Message, int? Severity);

    /// <summary>AI server từ chối hoặc không phản hồi. StatusCode null = không kết nối được hoặc quá thời gian chờ.</summary>
    public class AiServerException(string message, int? statusCode = null, Exception? inner = null) : Exception(message, inner)
    {
        public int? StatusCode { get; } = statusCode;
    }

    /// <summary>Gọi dịch vụ suy luận. Các phần tử trong một lần gọi phải cùng độ dài (server không nhận mặt nạ đệm).</summary>
    public interface IAiInferenceClient
    {
        /// <summary>Đã cấu hình AI_SERVER_URL hay chưa</summary>
        bool IsConfigured { get; }

        /// <summary>
        /// Trả về logits của từng phần tử, theo đúng thứ tự đầu vào. expectedModel khác null thì AI server từ chối
        /// khi đang chạy mô hình khác, để một chu kỳ không trộn kết quả của hai mô hình.
        /// </summary>
        Task<IReadOnlyList<double[]>> ForwardAsync(IReadOnlyList<AiForwardItem> items, CancellationToken ct, string? expectedModel = null);

        /// <summary>Hỏi trọng số và từ điển AI server đang nạp (GET /health)</summary>
        Task<AiServerInfo> GetInfoAsync(CancellationToken ct);

        /// <summary>Các mô hình có trên AI server</summary>
        Task<IReadOnlyList<AiModelInfo>> ListModelsAsync(CancellationToken ct);

        /// <summary>Đẩy các tệp mô hình lên kho của AI server; AI server nạp thử đạt mới lưu</summary>
        Task<AiModelInfo> UploadModelAsync(string name, IReadOnlyList<ModelUploadFile> files, CancellationToken ct);

        /// <summary>Nạp thử một mô hình, không thay bản đang phục vụ</summary>
        Task CheckModelAsync(string name, CancellationToken ct);

        /// <summary>Chuyển AI server sang mô hình khác; lỗi thì bản cũ vẫn phục vụ</summary>
        Task<AiServerInfo> LoadModelAsync(string name, CancellationToken ct);

        /// <summary>Xác suất P(sự cố | mã khái niệm) đi kèm mô hình; rỗng nếu mô hình không có</summary>
        Task<IReadOnlyDictionary<int, double>> GetConceptStatsAsync(string name, CancellationToken ct);

        /// <summary>Đổi log thô thành mã khái niệm theo từ điển đi kèm mô hình, đúng thứ tự đầu vào</summary>
        Task<IReadOnlyList<int>> ParseLogsAsync(string name, IReadOnlyList<RawLogMessage> messages, CancellationToken ct);
    }
}
