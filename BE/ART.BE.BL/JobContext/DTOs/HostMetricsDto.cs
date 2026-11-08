namespace ART.BE.BL.JobContext.DTOs
{
    /// <summary>Thông số vật lý của máy chạy runner, runner đo mỗi nhịp tim và đẩy lên Redis (không lưu DB)</summary>
    public class HostMetricsDto
    {
        public string Machine { get; set; } = "";
        public string Os { get; set; } = "";
        public string Runtime { get; set; } = "";
        public int Cores { get; set; }

        /// <summary>CPU của cả máy (%), null nếu hệ điều hành không hỗ trợ đo</summary>
        public double? CpuPercent { get; set; }
        /// <summary>CPU của tiến trình runner (%, tính trên toàn bộ lõi)</summary>
        public double? ProcessCpuPercent { get; set; }

        public long? MemTotalBytes { get; set; }
        public long? MemAvailableBytes { get; set; }
        public long ProcessMemBytes { get; set; }
        public int ProcessThreads { get; set; }

        /// <summary>Ổ đĩa chứa thư mục log của runner</summary>
        public long? DiskTotalBytes { get; set; }
        public long? DiskFreeBytes { get; set; }
        public string? DiskPath { get; set; }

        public DateTime? ProcessStartUtc { get; set; }
        public DateTime SampledAtUtc { get; set; }
    }
}
