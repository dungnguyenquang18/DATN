using ART.BE.BL.JobContext.Worker;

namespace ART.BE.BL.JobContext.DTOs
{
    /// <summary>Một worker mà runner khai báo (hoặc loại worker đã dùng trong job nhưng hiện không có runner nào khai báo)</summary>
    public class WorkerInfoDto
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<WorkerParam> Parameters { get; set; } = [];

        /// <summary>Các host (runner) đang khai báo worker này</summary>
        public List<string> Hosts { get; set; } = [];

        /// <summary>Có ít nhất một runner đang sống khai báo worker này</summary>
        public bool Online { get; set; }
    }
}
