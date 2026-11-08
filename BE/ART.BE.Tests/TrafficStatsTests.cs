using ART.BE.IL.Traffic;

namespace ART.BE.Tests;

public class TrafficStatsTests
{
    [Theory]
    [InlineData("/api/users", true)]
    [InlineData("/API/Users", true)]
    [InlineData("/admin/traffic", false)]
    [InlineData("/", false)]
    [InlineData("/js/site.js", null)]
    [InlineData("/css/site.css", null)]
    [InlineData("/favicon.ico", null)]
    public void Classify_SeparatesApiPageAndStatic(string path, bool? expected)
    {
        Assert.Equal(expected, TrafficStats.Classify(path));
    }
}
