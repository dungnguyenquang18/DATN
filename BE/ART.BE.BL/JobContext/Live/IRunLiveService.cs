namespace ART.BE.BL.JobContext.Live
{
    public interface IRunLiveService
    {
        Task SetAsync(RunLiveState state);
        Task RemoveAsync(Guid runId);
        Task<Dictionary<Guid, RunLiveState>> GetManyAsync(IEnumerable<Guid> runIds);
        Task PublishStatusAsync(RunStatusEvent ev);
    }
}
