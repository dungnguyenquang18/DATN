using ART.BE.BL.Base;
using ART.BE.BL.JobContext.Entities;

namespace ART.BE.BL.JobContext.Services
{
    public interface IJobRunnerHostService : ICRUDService<JobRunnerHost>
    {
        Task<JobRunnerHost> ToggleStatusAsync(Guid id);
    }
}
