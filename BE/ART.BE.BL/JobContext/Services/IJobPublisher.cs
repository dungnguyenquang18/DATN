using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ART.BE.BL.JobContext.Services
{
    public interface IJobPublisher
    {
        Task PublishStartAsync(long runId, CancellationToken ct = default);
        Task PublishCancelAsync(long runId, CancellationToken ct = default);

        /// Số message start đang chờ trong queue (không tính message runner đã nhận nhưng chưa ack).
        Task<int> GetPendingStartCountAsync(CancellationToken ct = default);
    }
}
