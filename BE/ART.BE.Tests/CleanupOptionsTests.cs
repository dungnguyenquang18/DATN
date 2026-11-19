using ART.BE.JobRunner.Workers;

namespace ART.BE.Tests;

public class CleanupOptionsTests
{
    private static readonly TimeSpan Default = TimeSpan.FromDays(30);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{}")]
    public void Read_EmptyPayload_UsesDefaults(string? payload)
    {
        var o = CleanupOptions.Read(payload, Default);
        Assert.Equal(Default, o.Keep);
        Assert.False(o.DryRun);
    }

    [Fact]
    public void Read_ParsesKeepAndDryRun()
    {
        var o = CleanupOptions.Read("{\"keep\":\"12h\",\"dryRun\":true}", Default);
        Assert.Equal(TimeSpan.FromHours(12), o.Keep);
        Assert.True(o.DryRun);
    }

    [Fact]
    public void Read_DryRunAsString_IsAccepted()
    {
        Assert.True(CleanupOptions.Read("{\"dryRun\":\"true\"}", Default).DryRun);
    }

    [Fact]
    public void Read_KeepBelowMinimum_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => CleanupOptions.Read("{\"keep\":\"1m\"}", Default));
    }

    [Fact]
    public void Read_InvalidKeep_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => CleanupOptions.Read("{\"keep\":\"abc\"}", Default));
    }

    [Fact]
    public void Read_InvalidJson_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => CleanupOptions.Read("not json", Default));
    }
}
