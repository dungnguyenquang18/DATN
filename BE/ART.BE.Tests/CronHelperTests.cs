using Cronos;
using ART.BE.IL.BackgroundJob;

namespace ART.BE.Tests;

public class CronHelperTests
{
    // Không đặt JOB_CRON_TIMEZONE trong test => múi giờ UTC (CronHelper đọc biến này một lần khi nạp)
    [Fact]
    public void GetNextUtc_FiveFields_FindsNextMinuteBoundary()
    {
        var from = new DateTime(2026, 1, 1, 10, 0, 30, DateTimeKind.Utc);
        var next = CronHelper.GetNextUtc("*/15 * * * *", from);
        Assert.Equal(new DateTime(2026, 1, 1, 10, 15, 0, DateTimeKind.Utc), next);
    }

    [Fact]
    public void GetNextUtc_SixFields_IncludesSeconds()
    {
        var from = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var next = CronHelper.GetNextUtc("*/30 * * * * *", from);
        Assert.Equal(new DateTime(2026, 1, 1, 10, 0, 30, DateTimeKind.Utc), next);
    }

    [Fact]
    public void GetNextUtc_ExtraSpaces_AreIgnored()
    {
        var from = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        Assert.NotNull(CronHelper.GetNextUtc("  0   12  *  *  * ", from));
    }

    [Fact]
    public void GetNextUtcList_ReturnsAscendingRequestedCount()
    {
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var list = CronHelper.GetNextUtcList("0 * * * *", from, 5);
        Assert.Equal(5, list.Count);
        Assert.Equal(list.OrderBy(x => x).ToList(), list);
        Assert.All(list, d => Assert.Equal(0, d.Minute));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a cron")]
    [InlineData("99 * * * *")]
    public void Parse_Invalid_Throws(string expr)
    {
        Assert.ThrowsAny<Exception>(() => CronHelper.Parse(expr));
    }
}
