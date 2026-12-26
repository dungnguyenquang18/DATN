using ART.BE.App.Controllers.Api;
using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.Services;
using ART.BE.IL.Inference;
using ART.BE.Shared.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using System.Reflection;

namespace ART.BE.Tests;

/// <summary>Nhận log thô, và bảo đảm luồng gửi mã khái niệm có sẵn không bị ảnh hưởng</summary>
public class RawIngestTests
{
    private readonly List<LogEvent> _saved = [];
    private readonly List<string> _aiCalls = [];
    private Func<IReadOnlyList<RawLogMessage>, IReadOnlyList<int>> _parse = m => m.Select((_, i) => i == 0 ? 1 : 10 + i).ToList();
    private string? _modelKey = "bgl";

    private T Fake<T>(Func<string, object?[], object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, Proxy>();
        ((Proxy)(object)proxy).Handler = handler;
        return proxy;
    }

    public class Proxy : DispatchProxy
    {
        public Func<string, object?[], object?> Handler { get; set; } = null!;
        protected override object? Invoke(MethodInfo? m, object?[]? args) => Handler(m!.Name, args ?? []);
    }

    private IDeviceApiKeyService Keys => Fake<IDeviceApiKeyService>((_, a) =>
        Task.FromResult((string?)a[0] == "ok" ? new AuthenticatedDevice(7, Guid.NewGuid(), "10.0.0.1", true) : null));

    private ILogEventStore Store => Fake<ILogEventStore>((name, a) =>
    {
        if (name == "get_IsConfigured") return true;
        var events = (IReadOnlyList<LogEvent>)a[1]!;
        _saved.AddRange(events);
        return Task.FromResult(events.Count);
    });

    private IModelVersionService Models => Fake<IModelVersionService>((name, _) =>
        name == "GetActiveModelKeyAsync" ? Task.FromResult(_modelKey) : Task.FromResult((int?)100));

    private IAiInferenceClient Ai => Fake<IAiInferenceClient>((name, a) =>
    {
        _aiCalls.Add(name);
        try { return Task.FromResult(_parse((IReadOnlyList<RawLogMessage>)a[1]!)); }
        catch (AiServerException ex) { return Task.FromException<IReadOnlyList<int>>(ex); }
    });

    private RawIngestController Raw => new(NullLoggerFactory.Instance, Keys, Store, Models, Ai);

    private static RawIngestController.RawIngestRequest Request(params (int SecondsAgo, string? Message, int? Severity)[] rows) => new()
    {
        Events = rows.Select(r => new RawIngestController.RawEvent { Ts = DateTime.UtcNow.AddSeconds(-r.SecondsAgo), Message = r.Message, Severity = r.Severity }).ToList()
    };

    [Fact]
    public async Task LogTho_GanMa_SapTheoThoiGian_BoDongHong()
    {
        IReadOnlyList<RawLogMessage>? sent = null;
        _parse = m => { sent = m; return [1, 11]; };
        var res = Assert.IsType<OkObjectResult>(await Raw.Logs(Request((5, "link down", 3), (60, "link up", 99), (5, " ", null), (3 * 3600, "cũ", null)), "ok", default));
        Assert.Equal([11, 1], _saved.Select(e => e.Concept)); // dòng cũ hơn đứng trước
        Assert.Equal([3, null], sent!.Select(m => m.Severity)); // mức không hợp lệ coi như không biết
        Assert.Equal((2, 2, 1), (Get(res, "accepted"), Get(res, "rejected"), Get(res, "unk")));
    }

    [Fact]
    public async Task LogTho_AiServerTamNgung_Tra503_KhongLuu()
    {
        _parse = _ => throw new AiServerException("mất mạng");
        Assert.Equal(503, Assert.IsType<ObjectResult>(await Raw.Logs(Request((5, "a", null)), "ok", default)).StatusCode);
        Assert.Empty(_saved);
    }

    [Fact]
    public async Task LogTho_TuDienMoHinhHong_BaoLoi()
    {
        _parse = _ => throw new AiServerException("dictionary.json không hợp lệ", 422);
        await Assert.ThrowsAnyAsync<CustomException>(() => Raw.Logs(Request((5, "a", null)), "ok", default));
        Assert.Empty(_saved);
    }

    [Fact]
    public async Task LogTho_MoHinhKhongCoTuDien_VanNhan_ThanhUnk()
    {
        _modelKey = null;
        var res = Assert.IsType<OkObjectResult>(await Raw.Logs(Request((9, "a", null), (5, "b", null)), "ok", default));
        Assert.Equal([1, 1], _saved.Select(e => e.Concept));
        Assert.Equal((2, 2), (Get(res, "accepted"), Get(res, "unk")));
        Assert.Empty(_aiCalls);
    }

    [Fact]
    public async Task LogTho_SaiKhoa_BiTuChoi()
        => await Assert.ThrowsAnyAsync<CustomException>(() => Raw.Logs(Request((5, "a", null)), "sai", default));

    [Fact]
    public async Task LuongCu_GuiMaKhaiNiem_KhongGoiAiServer()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var old = new IngestController(NullLoggerFactory.Instance, Keys, Store, new InferenceOptions { VocabSize = 8120, UnkConceptId = 1 }, Models, cache);
        var now = DateTime.UtcNow;
        var res = Assert.IsType<OkObjectResult>(await old.Logs(new IngestController.IngestRequest
        {
            Events = [new() { Ts = now, Concept = 7 }, new() { Ts = now.AddMinutes(-1), Concept = 5000 }]
        }, "ok", default));
        Assert.Equal([1, 7], _saved.Select(e => e.Concept)); // 5000 nằm ngoài từ điển 100 mã của mô hình đang kích hoạt
        Assert.Equal((2, 0, 1), (Get(res, "accepted"), Get(res, "rejected"), Get(res, "unk")));
        Assert.Empty(_aiCalls);
    }

    private static int Get(OkObjectResult r, string name) => (int)r.Value!.GetType().GetProperty(name)!.GetValue(r.Value)!;
}
