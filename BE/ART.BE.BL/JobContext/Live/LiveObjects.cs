namespace ART.BE.BL.JobContext.Live
{
    public record ProcessMetrics(double CpuPercent, double WorkingSetMb, int Threads);
    public record RunLiveState(
        Guid RunId,
        Guid JobId,
        string? RunnerId,
        string? Message,
        Dictionary<string, double>? Metrics,    // chỉ số do worker tự báo
        ProcessMetrics? Process,                // chỉ số của process runner
        DateTime TsUtc);
    public record RunStatusEvent(Guid RunId, Guid JobId, string Status, DateTime TsUtc);
}
