namespace ART.BE.BL.SystemContext.DTOs
{
    public record TrafficIpRow(string Ip, long Visits, long Requests, long Blocked, bool IsBlocked, bool IsWhitelisted, bool IsMe);
    public record TrafficPathRow(string Path, long Requests);
    public record BlockedIpRow(Guid Id, string Ip, string? Reason, string Source, DateTime? ExpiresAtUtc, DateTime CreatedAt);
    public record TrafficConfigDto(string? MyIp, bool TrackingEnabled, int RatePerMin, int AutoBlockMinutes, string Whitelist);
    public record TrafficConfigUpdate(bool TrackingEnabled, int RatePerMin, int AutoBlockMinutes, string? Whitelist);

    public record PingResult(string Name, long? Ms);
    public record SystemStatusDto(string? Machine, double? Cpu, double? MemPercent, double? DiskFreePercent, IReadOnlyList<PingResult> Pings);
    public record DashboardCountsDto(long Requests, long Errors5xx, int Users, int RunningJobs);
    public record TrafficPoint(DateTime TsUtc, long Total);
    public record TopIpDto(string Ip, long Requests, long Visits);
    public record DashboardTrafficDto(string Bucket, IReadOnlyList<TrafficPoint> Series, IReadOnlyList<TopIpDto> TopIps);
}
