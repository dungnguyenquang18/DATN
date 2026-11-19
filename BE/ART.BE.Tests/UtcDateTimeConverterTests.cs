using System.Text.Json;
using ART.BE.App.Converters;

namespace ART.BE.Tests;

public class UtcDateTimeConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new UtcDateTimeConverter() } };

    [Fact]
    public void Write_UnspecifiedKind_IsTreatedAsUtcWithZ()
    {
        var json = JsonSerializer.Serialize(new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Unspecified), Options);
        Assert.Equal("\"2026-11-07T12:00:00Z\"", json);
    }

    [Fact]
    public void Write_UtcKind_KeepsInstant()
    {
        var json = JsonSerializer.Serialize(new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc), Options);
        Assert.Equal("\"2026-11-07T12:00:00Z\"", json);
    }

    [Fact]
    public void Read_NoOffset_IsUtc()
    {
        var dt = JsonSerializer.Deserialize<DateTime>("\"2026-11-07T12:00:00\"", Options);
        Assert.Equal(DateTimeKind.Utc, dt.Kind);
        Assert.Equal(12, dt.Hour);
    }

    [Fact]
    public void Read_WithZ_IsUtcSameInstant()
    {
        var dt = JsonSerializer.Deserialize<DateTime>("\"2026-11-07T12:00:00Z\"", Options);
        Assert.Equal(new DateTime(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc), dt);
    }
}
