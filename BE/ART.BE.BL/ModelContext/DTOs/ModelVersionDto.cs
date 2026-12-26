namespace ART.BE.BL.ModelContext.DTOs
{
    public class ModelVersionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ModelKey { get; set; }
        public string? ModelType { get; set; }
        public string? Sha256 { get; set; }
        public string ArtPath { get; set; } = string.Empty;
        public string? LgbmPath { get; set; }
        public double CombineWeight { get; set; }
        public string DictionaryVersion { get; set; } = string.Empty;
        public string? Description { get; set; }
        public double? Precision { get; set; }
        public double? Recall { get; set; }
        public double? F1 { get; set; }
        public double? AucRoc { get; set; }
        public double? RecommendedThreshold { get; set; }
        public bool IsActive { get; set; }
        public bool IsArchived { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Kết quả kích hoạt. Warning khác null = đã kích hoạt nhưng có điều quản trị viên cần biết.</summary>
    public record ModelActivateResultDto(ModelVersionDto Model, string? Warning);

    /// <summary>
    /// Tình trạng AI server so với bản đang kích hoạt. InSync null = không đối chiếu được
    /// (chưa cấu hình, không kết nối được, hoặc AI server chưa bật quản lý mô hình).
    /// </summary>
    public class AiServerStatusDto
    {
        public bool Configured { get; set; }
        public bool Reachable { get; set; }
        public bool SupportsRegistry { get; set; }
        public string? LoadedModel { get; set; }
        public string? LoadedFile { get; set; }
        public bool? InSync { get; set; }
        public string? Message { get; set; }
        public List<AiServerModelDto> Models { get; set; } = [];
    }

    public class AiServerModelDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Type { get; set; }
        public string? ModelFile { get; set; }
        public string? Sha256 { get; set; }
        public int? VocabSize { get; set; }
        public bool HasConceptStats { get; set; }
        public string? DictionaryVersion { get; set; }
        public string? Description { get; set; }
        public double? RecommendedThreshold { get; set; }
        public double? Precision { get; set; }
        public double? Recall { get; set; }
        public double? F1 { get; set; }
        public double? AucRoc { get; set; }
        public string? Error { get; set; }
    }

    public record ModelActivationDto(string ModelName, string? PreviousModelName, bool IsRollback, DateTime ActivatedAt, string? ActivatedBy);

    public record LogDictionaryDto(string Version, int ConceptCount, DateTime CreatedAt);
}
