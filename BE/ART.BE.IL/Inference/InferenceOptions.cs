namespace ART.BE.IL.Inference
{
    /// <summary>Cấu hình suy luận đọc từ biến môi trường (xem .env.example)</summary>
    public sealed class InferenceOptions
    {
        public string BaseUrl { get; init; } = string.Empty;
        public string ApiKey { get; init; } = string.Empty;
        public int TimeoutSeconds { get; init; } = 60;

        /// <summary>Số chuỗi tối đa trong một lần gọi</summary>
        public int BatchSize { get; init; } = 32;

        /// <summary>Cắt chuỗi dài hơn giá trị này (giữ phần cuối). 0 = không cắt.</summary>
        public int MaxTokens { get; init; }

        /// <summary>Mã khái niệm của [UNK]. Âm = chưa cấu hình (không tính tỉ lệ UNK).</summary>
        public int UnkConceptId { get; init; } = -1;

        /// <summary>Độ dài cửa sổ log (phút)</summary>
        public int WindowMinutes { get; init; } = 15;

        /// <summary>Số mã khái niệm của từ điển mô hình (kể cả token đặc biệt). Concept >= giá trị này được đổi về [UNK]. 0 = không kiểm tra.</summary>
        public int VocabSize { get; init; }

        /// <summary>
        /// Trước mỗi chu kỳ, đối chiếu trọng số và từ điển AI server đang nạp với bản ghi phiên bản đang kích hoạt (NFR03);
        /// không khớp thì chu kỳ Failed. Đặt AI_VERIFY_MODEL=false để tắt (chỉ dùng khi chưa kịp cập nhật AI server).
        /// </summary>
        public bool VerifyModel { get; init; } = true;

        /// <summary>Nguồn cửa sổ log: "auto" (MongoDB nếu đã cấu hình), "mongo" hoặc "postgres" (bảng LogWindows).</summary>
        public string Source { get; init; } = "auto";

        /// <summary>File JSON phân phối mã khái niệm của tập huấn luyện để tính PSI. Bỏ trống = không tính PSI.</summary>
        public string PsiReferencePath { get; init; } = string.Empty;

        /// <summary>
        /// Số mã khái niệm tối đa được lưu làm nguyên nhân cho mỗi thiết bị cảnh báo, xếp theo P(Sự cố | mã) từ thống kê 21/11 - 10/12.
        /// 0 = tắt. Cần đặt AI_UNK_CONCEPT_ID.
        /// </summary>
        public int CauseTopK { get; init; } = 5;

        public static InferenceOptions FromEnvironment() => new()
        {
            PsiReferencePath = Env("PSI_REFERENCE_PATH") ?? string.Empty,
            CauseTopK = Int("INFERENCE_CAUSE_TOPK", 5, 0),
            VocabSize = Int("AI_VOCAB_SIZE", 0, 0),
            VerifyModel = !string.Equals(Env("AI_VERIFY_MODEL"), "false", StringComparison.OrdinalIgnoreCase),
            Source = Env("INFERENCE_SOURCE") is { Length: > 0 } s ? s : "auto",
            BaseUrl = Env("AI_SERVER_URL") ?? string.Empty,
            ApiKey = Env("AI_SERVER_API_KEY") ?? string.Empty,
            TimeoutSeconds = Int("AI_SERVER_TIMEOUT_SECONDS", 60, 1),
            BatchSize = Int("AI_BATCH_SIZE", 32, 1),
            MaxTokens = Int("AI_MAX_TOKENS", 0, 0),
            UnkConceptId = Int("AI_UNK_CONCEPT_ID", -1, int.MinValue),
            WindowMinutes = Int("INFERENCE_WINDOW_MINUTES", 15, 1),
        };

        private static string? Env(string name) => Environment.GetEnvironmentVariable(name);

        private static int Int(string name, int fallback, int min)
            => int.TryParse(Env(name), out var v) && v >= min ? v : fallback;
    }
}
