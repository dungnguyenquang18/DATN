using ART.BE.BL.JobContext.Worker;

namespace ART.BE.IL.BackgroundJob.Worker
{
    public interface IWorker
    {
        string Name { get; }

        /// <summary>Tên hiển thị trong danh sách chọn (mặc định là Name)</summary>
        string DisplayName => Name;

        /// <summary>Mô tả ngắn worker làm gì</summary>
        string? Description => null;

        /// <summary>Khai báo tham số để giao diện dựng form nhập (mặc định: không có)</summary>
        IReadOnlyList<WorkerParam> Parameters => Array.Empty<WorkerParam>();

        Task RunAsync(RunContext context, CancellationToken ct);
    }
}
