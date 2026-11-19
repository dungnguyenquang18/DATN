using ART.BE.BL.JobContext.Worker;

namespace ART.BE.Tests;

public class WorkerDurationTests
{
    [Theory]
    [InlineData("90m", 90)]
    [InlineData("12h", 720)]
    [InlineData("7d", 10080)]
    [InlineData("1d12h", 2160)]
    [InlineData("2h30m", 150)]
    [InlineData(" 5M ", 5)]
    public void TryParse_ValidText_ReturnsMinutes(string text, int minutes)
    {
        Assert.True(WorkerDuration.TryParse(text, out var v));
        Assert.Equal(TimeSpan.FromMinutes(minutes), v);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("10")]
    [InlineData("10x")]
    [InlineData("0m")]
    [InlineData("5m abc")]
    [InlineData("99999999999d")]
    public void TryParse_InvalidText_ReturnsFalse(string? text)
    {
        Assert.False(WorkerDuration.TryParse(text, out _));
    }

    [Theory]
    [InlineData(0, "0m")]
    [InlineData(45, "45m")]
    [InlineData(60, "1h")]
    [InlineData(1440, "1d")]
    [InlineData(2190, "1d12h30m")]
    public void Format_PrintsOnlyNonZeroParts(int minutes, string expected)
    {
        Assert.Equal(expected, WorkerDuration.Format(TimeSpan.FromMinutes(minutes)));
    }

    [Theory]
    [InlineData("1d12h30m")]
    [InlineData("45m")]
    public void Format_ThenParse_RoundTrips(string text)
    {
        Assert.True(WorkerDuration.TryParse(text, out var v));
        Assert.Equal(text, WorkerDuration.Format(v));
    }
}
