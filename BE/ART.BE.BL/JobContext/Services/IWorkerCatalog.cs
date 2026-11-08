using ART.BE.BL.JobContext.DTOs;

namespace ART.BE.BL.JobContext.Services
{
    /// <summary>
    /// Danh mục worker do các runner khai báo lúc chạy. Runner ghi (kèm hạn sử dụng, làm mới theo nhịp tim),
    /// App đọc để hiển thị danh sách chọn. Runner chết thì danh mục của nó tự hết hạn.
    /// </summary>
    public interface IWorkerCatalog
    {
        Task PublishAsync(string host, IEnumerable<WorkerInfoDto> workers);

        /// <summary>Gộp danh mục của mọi host còn sống, theo tên worker</summary>
        Task<List<WorkerInfoDto>> GetAsync();
    }
}
