namespace ART.BE.BL.InferenceContext.DTOs
{
    public record RunDto(
        Guid Id,
        DateTime WindowStartUtc,
        DateTime WindowEndUtc,
        DateTime? StartedAtUtc,
        DateTime? FinishedAtUtc,
        string Status,
        string? Error,
        string ModelVersionName,
        int PredictionCount,
        int AlertCount);

    public record AlertItemDto(
        Guid PredictionId,
        Guid DeviceId,
        string Hostname,
        string Ip,
        double PArt,
        double? PLgbm,
        double PCombined,
        bool IsAlert);

    public record AlertListDto(RunDto? Run, List<AlertItemDto> Items);

    /// <summary>Một sự kiện log của thiết bị; Template tra từ từ điển của mô hình đang kích hoạt (null nếu không có)</summary>
    public record DeviceLogDto(DateTime TsUtc, int ConceptId, string? Template);

    /// <summary>Dự báo gần nhất của một thiết bị (null nếu chưa có)</summary>
    public record LastPredictionDto(Guid PredictionId, Guid RunId, DateTime WindowEndUtc, double PCombined, bool IsAlert);

    /// <summary>Chất lượng dữ liệu của thiết bị ở chu kỳ gần nhất có ghi nhận</summary>
    public record LastQualityDto(Guid RunId, DateTime WindowEndUtc, int LogCount, double UnkRate, string Status);

    public record DeviceSummaryDto(
        Guid Id,
        int ExternalId,
        string Hostname,
        string Ip,
        bool IsMonitored,
        LastPredictionDto? LastPrediction,
        int AlertsLast24h,
        LastQualityDto? LastQuality);

    public record CauseDto(short Rank, int ConceptId, string? Template, double Ct, int Occurrences);

    public record PredictionDetailDto(
        Guid Id,
        RunDto Run,
        Guid DeviceId,
        string Hostname,
        string Ip,
        double PArt,
        double? PLgbm,
        double PCombined,
        bool IsAlert,
        List<CauseDto> Causes);

    public record DevicePredictionDto(
        Guid PredictionId,
        Guid RunId,
        DateTime WindowStartUtc,
        DateTime WindowEndUtc,
        double PArt,
        double? PLgbm,
        double PCombined,
        bool IsAlert);

    public record RunQualityDto(Guid RunId, DateTime WindowEndUtc, long TotalLogs, double UnkRate, double? Psi);

    public record DeviceQualityDto(Guid DeviceId, string Hostname, int LogCount, double UnkRate, string Status);

    public record InferenceRunResultDto(
        Guid RunId,
        DateTime WindowEndUtc,
        bool Skipped,
        int MonitoredDevices,
        int Predicted,
        int Alerts,
        int MissingLog);
}
