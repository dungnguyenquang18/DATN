using ART.BE.BL.JobContext.Entities;
using ART.BE.BL.JobContext.Enums;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;
using System.Text.Json.Serialization;

namespace ART.BE.BL.JobContext.Requests
{
    public class JobUpdateRequest : UpdateRequest<Job>
    {
        [AppDisplayName("Tên tác vụ")]
        [AppLength(1, 200)]
        [AppRequired]
        public string? Name { get; set; }

        [AppDisplayName("Mô tả")]
        public string? Description { get; set; }

        [AppDisplayName("Loại tác vụ (tên worker)")]
        [AppLength(1, 100)]
        [AppRequired]
        public string? JobType { get; set; }

        [AppDisplayName("Tham số")]
        public string? PayloadJson { get; set; }

        [AppDisplayName("Biểu thức Cron")]
        public string? CronExpression { get; set; }

        [AppDisplayName("Bật chạy tự động")]
        [AppRequired]
        public bool? IsEnabled { get; set; }

        [AppDisplayName("Cho phép chạy chồng")]
        [AppRequired]
        public bool? AllowConcurrent { get; set; }

        [AppDisplayName("Thời gian timeout (giây)")]
        public int? TimeoutSeconds { get; set; }

        [AppDisplayName("Số lần thử lại tối đa")]
        public int MaxRetries { get; set; } = 0;

        [AppDisplayName("Độ trễ thử lại (giây)")]
        public int RetryDelaySeconds { get; set; } = 30;
    }
}
