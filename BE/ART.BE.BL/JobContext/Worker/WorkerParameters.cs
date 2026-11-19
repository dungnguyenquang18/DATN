using ART.BE.BL.JobContext.Live;

namespace ART.BE.BL.JobContext.Worker
{
    public record RunContext(string? Payload, IRunReporter Reporter);
}
