using ART.BE.BL.JobContext.Enums;

namespace ART.BE.Tests;

public class JobRunStatusTests
{
    [Theory]
    [InlineData(JobRunStatus.Queued, true)]
    [InlineData(JobRunStatus.Running, true)]
    [InlineData(JobRunStatus.Cancelling, true)]
    [InlineData(JobRunStatus.Succeeded, false)]
    [InlineData(JobRunStatus.Failed, false)]
    [InlineData(JobRunStatus.Cancelled, false)]
    [InlineData(JobRunStatus.TimedOut, false)]
    public void IsActive_OnlyForUnfinishedStatuses(JobRunStatus status, bool expected)
    {
        Assert.Equal(expected, status.IsActive());
    }

    [Fact]
    public void IsActive_CoversEveryStatus()
    {
        // Thêm trạng thái mới mà quên phân loại sẽ làm test này nhắc
        var known = new[] { JobRunStatus.Queued, JobRunStatus.Running, JobRunStatus.Cancelling,
            JobRunStatus.Succeeded, JobRunStatus.Failed, JobRunStatus.Cancelled, JobRunStatus.TimedOut };
        Assert.Equal(Enum.GetValues<JobRunStatus>().Length, known.Length);
    }
}
