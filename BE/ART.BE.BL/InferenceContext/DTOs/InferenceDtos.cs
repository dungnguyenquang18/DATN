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
