namespace ART.BE.BL.DeviceContext.Services
{
    /// <summary>Một sự kiện log đã gán mã khái niệm.</summary>
    public readonly record struct LogEvent(DateTime TsUtc, int Concept);

    public class DeviceIngestDto
    {
        public long DeviceId { get; set; }
        public long Events15Min { get; set; }
        public DateTime? LastEventUtc { get; set; }
    }

    public class IngestStatsDto
    {
        public bool Configured { get; set; }
        public long Total { get; set; }
        public long Last1Min { get; set; }
        public long Last5Min { get; set; }
        public long Last15Min { get; set; }
        public DateTime? LatestEventUtc { get; set; }
        public List<DeviceIngestDto> Devices { get; set; } = new();
    }

    /// <summary>
    /// Kho sự kiện log đã xử lý (MongoDB). Đóng vai Insights zone của báo cáo: BE ghi sự kiện thiết bị gửi lên,
    /// bộ lập lịch đọc lại theo cửa sổ 15 phút để suy luận.
    /// </summary>
    public interface ILogEventStore
    {
        bool IsConfigured { get; }

        Task<int> AppendAsync(long deviceId, IReadOnlyList<LogEvent> events, CancellationToken ct = default);

        /// <summary>Chuỗi concept của mọi thiết bị trong (startUtc, endUtc], theo thứ tự thời gian rồi thứ tự ghi.</summary>
        Task<IReadOnlyDictionary<long, int[]>> ReadWindowsAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct = default);

        Task<IngestStatsDto> GetStatsAsync(CancellationToken ct = default);

        /// <summary>Sự kiện của một thiết bị trong [fromUtc, toUtc], mới nhất trước, tối đa limit phần tử</summary>
        Task<IReadOnlyList<LogEvent>> ReadDeviceEventsAsync(long deviceId, DateTime fromUtc, DateTime toUtc, int limit, CancellationToken ct = default);

        /// <summary>Kiểm tra kết nối (ping). Ném lỗi nếu không kết nối được.</summary>
        Task PingAsync(CancellationToken ct = default);
    }
}
