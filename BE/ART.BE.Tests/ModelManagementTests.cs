using ART.BE.BL.Base;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.BL.ModelContext.Services.Impl;
using ART.BE.IL.Inference;
using ART.BE.Shared.Base;
using ART.BE.Shared.DTOs;
using ART.BE.Shared.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq.Expressions;
using System.Net;
using System.Text;

namespace ART.BE.Tests;

/// <summary>Quản lý mô hình: đăng ký, kích hoạt, quay về, lưu trữ, xóa và đồng bộ với AI server</summary>
public class ModelManagementTests
{
    private readonly FakeUow _db = new();
    private readonly FakeAi _ai = new();
    private readonly ModelVersionService _service;
    private readonly LogDictionary _v1;

    public ModelManagementTests()
    {
        _service = new ModelVersionService(NullLoggerFactory.Instance, _db, _ai);
        _v1 = _db.Seed(new LogDictionary { Version = "v1", ConceptCount = 100 });
        _ai.Add("art", "sha-art", 100);
        _ai.Add("logreg", "sha-lr", 100);
    }

    private ModelVersion Model(string name, string? key, string? sha, bool active = false, LogDictionary? dict = null)
    {
        dict ??= _v1;
        return _db.Seed(new ModelVersion { Name = name, ModelKey = key, Sha256 = sha, ArtPath = "x", IsActive = active, DictionaryId = dict.Id, Dictionary = dict });
    }

    private ModelVersion Active => Assert.Single(_db.All<ModelVersion>(), m => m.IsActive);

    private static async Task<string> Rejected(Func<Task> act)
        => (await Assert.ThrowsAnyAsync<CustomException>(act)).UserMsg;

    [Fact]
    public async Task KichHoat_NapTrenAiServer_DoiCo_GhiLichSu()
    {
        var a = Model("A", "art", "sha-art", active: true);
        var b = Model("B", "logreg", "sha-lr");
        var result = await _service.ActivateAsync(b.GuidId);

        Assert.Null(result.Warning);
        Assert.Equal("logreg", _ai.Loaded);
        Assert.Equal(b.Id, Active.Id);
        var h = Assert.Single(_db.All<ModelActivation>());
        Assert.Equal((b.Id, (long?)a.Id, false), (h.ModelVersionId, h.PreviousModelVersionId, h.IsRollback));
    }

    [Fact]
    public async Task KichHoat_NapLoi_GiuNguyenBanCu()
    {
        var a = Model("A", "art", "sha-art", active: true);
        var b = Model("B", "logreg", "sha-lr");
        _ai.LoadError = new AiServerException("tệp hỏng", 422);
        Assert.Contains("tệp hỏng", await Rejected(() => _service.ActivateAsync(b.GuidId)));
        Assert.Equal(a.Id, Active.Id);
        Assert.Empty(_db.All<ModelActivation>());
    }

    [Fact]
    public async Task KichHoat_AiServerKhongPhanHoi_KhongDoiCo()
    {
        var a = Model("A", "art", "sha-art", active: true);
        var b = Model("B", "logreg", "sha-lr");
        _ai.InfoError = new AiServerException("không kết nối được");
        await Rejected(() => _service.ActivateAsync(b.GuidId));
        Assert.Equal(a.Id, Active.Id);
    }

    [Theory]
    [InlineData("logreg", "sha-khac", "đã bị thay")]
    [InlineData("khong-co", null, "không có mô hình")]
    [InlineData("hong", null, "bị lỗi")]
    [InlineData("nho", null, "50 mã")]
    [InlineData(null, null, "chưa gắn")]
    public async Task KichHoat_MoHinhKhongDungDuoc_BiChan(string? key, string? sha, string message)
    {
        _ai.Add("hong", null, null, error: "Thiếu tệp trọng số");
        _ai.Add("nho", "s", 50);
        var b = Model("B", key, sha);
        Assert.Contains(message, await Rejected(() => _service.ActivateAsync(b.GuidId)));
        Assert.DoesNotContain(_db.All<ModelVersion>(), m => m.IsActive);
        Assert.Null(_ai.Loaded);
    }

    [Fact]
    public async Task KichHoat_AiServerCu_VanDoiCo_KemCanhBao()
    {
        _ai.Registry = false;
        var b = Model("B", null, null);
        Assert.Contains("MODELS_DIR", (await _service.ActivateAsync(b.GuidId)).Warning);
        Assert.Equal(b.Id, Active.Id);
    }

    [Fact]
    public async Task KichHoat_DoiTuDien_KhongCanhBao()
    {
        Model("A", "art", "sha-art", active: true);
        var v2 = _db.Seed(new LogDictionary { Version = "v2", ConceptCount = 100 });
        var b = Model("B", "logreg", "sha-lr", dict: v2);
        Assert.Null((await _service.ActivateAsync(b.GuidId)).Warning);
    }

    [Fact]
    public async Task KichHoatLai_BanDangChay_ChiNapLai_KhongThemLichSu()
    {
        var a = Model("A", "art", "sha-art", active: true);
        await _service.ActivateAsync(a.GuidId);
        Assert.Equal("art", _ai.Loaded);
        Assert.Empty(_db.All<ModelActivation>());
    }

    [Fact]
    public async Task QuayVe_BanTruoc()
    {
        var a = Model("A", "art", "sha-art", active: true);
        var b = Model("B", "logreg", "sha-lr");
        await _service.ActivateAsync(b.GuidId);
        await _service.RollbackAsync();
        Assert.Equal(a.Id, Active.Id);
        Assert.Equal("art", _ai.Loaded);
        Assert.True(_db.All<ModelActivation>().Last().IsRollback);
    }

    [Fact]
    public async Task QuayVe_ChuaCoLichSu_BaoLoi()
    {
        Model("A", "art", "sha-art", active: true);
        Assert.Contains("Không có phiên bản trước", await Rejected(() => _service.RollbackAsync()));
    }

    [Fact]
    public async Task LuuTru_ChanBanDangChay_VaChanKichHoatBanDaLuuTru()
    {
        var a = Model("A", "art", "sha-art", active: true);
        var b = Model("B", "logreg", "sha-lr");
        await Rejected(() => _service.SetArchivedAsync(a.GuidId, true));
        Assert.True((await _service.SetArchivedAsync(b.GuidId, true)).IsArchived);
        Assert.Contains("lưu trữ", await Rejected(() => _service.ActivateAsync(b.GuidId)));
    }

    [Fact]
    public async Task Xoa_ChiBanChuaDung()
    {
        var a = Model("A", "art", "sha-art", active: true);
        var used = Model("B", "logreg", "sha-lr");
        var fresh = Model("C", "logreg", "sha-lr");
        _db.Seed(new InferenceRun { ModelVersionId = used.Id });
        await Rejected(() => _service.RemoveAsync(a.GuidId));
        await Rejected(() => _service.RemoveAsync(used.GuidId));
        await _service.RemoveAsync(fresh.GuidId);
        Assert.Equal(2, _db.All<ModelVersion>().Count);
    }

    [Fact]
    public async Task Sua_TrungTen_BiChan()
    {
        Model("A", "art", "sha-art");
        var b = Model("B", "logreg", "sha-lr");
        await Rejected(() => _service.UpdateInfoAsync(b.GuidId, new ModelVersionUpdateRequest { Name = "A" }));
        Assert.Equal(0.4, (await _service.UpdateInfoAsync(b.GuidId, new ModelVersionUpdateRequest { Name = "B", RecommendedThreshold = 0.4 })).RecommendedThreshold);
    }

    [Fact]
    public async Task DangKy_LayThongTinTuAiServer()
    {
        _ai.Models[1] = _ai.Models[1] with { RecommendedThreshold = 0.35, Metrics = new Dictionary<string, double?> { ["f1"] = 0.5, ["recall"] = 7 } };
        var m = await _service.CreateAsync(new ModelVersionCreateRequest { Name = "LR", ModelKey = "logreg", DictionaryVersion = "v1", CombineWeight = 1 });
        Assert.Equal(("logreg", "sha-lr", "logreg/w.bin", false), (m.ModelType, m.Sha256, m.ArtPath, m.IsActive));
        Assert.Equal((0.35, 0.5, (double?)null), (m.RecommendedThreshold, m.F1, m.Recall)); // 7 không phải tỉ lệ nên bỏ
        Assert.Contains("đã được đăng ký", await Rejected(() => _service.CreateAsync(
            new ModelVersionCreateRequest { Name = "LR2", ModelKey = "logreg", DictionaryVersion = "v1" })));
    }

    [Fact]
    public async Task DangKy_ThieuCaMoHinhLanDuongDan_BaoLoi()
        => await Rejected(() => _service.CreateAsync(new ModelVersionCreateRequest { Name = "X", DictionaryVersion = "v1" }));

    [Fact]
    public async Task TrangThai_BaoLechVaKhop()
    {
        Model("A", "art", "sha-art", active: true);
        _ai.Loaded = "logreg";
        Assert.False((await _service.GetServerStatusAsync()).InSync);
        _ai.Loaded = "art";
        Assert.True((await _service.GetServerStatusAsync()).InSync);
        _ai.InfoError = new AiServerException("mất mạng");
        var down = await _service.GetServerStatusAsync();
        Assert.Equal((false, (bool?)null, "mất mạng"), (down.Reachable, down.InSync, down.Message));
    }

    [Fact]
    public async Task ChuKy_AiServerChaySaiBan_TuNapLai()
    {
        var a = Model("A", "art", "sha-art", active: true);
        _ai.Loaded = "logreg";
        var log = new List<string>();
        var info = await InferenceService.EnsureServingAsync(_ai, a, log.Add, default);
        Assert.Equal("art", info.ModelName);
        Assert.Single(log);
        await InferenceService.EnsureServingAsync(_ai, a, log.Add, default);
        Assert.Equal(1, _ai.LoadCalls); // đã đúng bản thì không nạp lại
    }

    [Fact]
    public async Task ChuKy_TepBiThay_DungLai()
        => await Assert.ThrowsAsync<InvalidOperationException>(
            () => InferenceService.EnsureServingAsync(_ai, Model("A", "art", "sha-cu", active: true), _ => { }, default));

    [Fact]
    public async Task ChuKy_AiServerCu_KhongYeuCauNap()
    {
        _ai.Registry = false;
        await InferenceService.EnsureServingAsync(_ai, Model("A", "art", "sha-art", active: true), _ => { }, default);
        Assert.Equal(0, _ai.LoadCalls);
    }

    [Fact]
    public void MaNgoaiTuDien_DoiVeUnk()
    {
        Assert.Equal([5, 1, 99], InferenceService.MapUnknown([5, 100, 99], 100, 1));
        Assert.Equal([5, 100], InferenceService.MapUnknown([5, 100], 0, 1));
    }

    [Fact]
    public async Task DayMoHinhLenAiServer_KiemTraDauVao_VaBaoLoiAiServer()
    {
        ModelUploadFile File(string n) => new(n, new MemoryStream([1]));
        Assert.Equal("moi", (await _service.UploadAsync(" moi ", [File("model.npz"), File("manifest.json")])).Name);
        await Assert.ThrowsAnyAsync<CustomException>(() => _service.UploadAsync("moi", [File("model.npz")])); // AI server từ chối
        await Assert.ThrowsAnyAsync<CustomException>(() => _service.UploadAsync("", [File("model.npz")]));
        await Assert.ThrowsAnyAsync<CustomException>(() => _service.UploadAsync("x", []));
        await Assert.ThrowsAnyAsync<CustomException>(() => _service.UploadAsync("x", [File("a.npz"), File("A.npz")]));
    }

    [Fact]
    public async Task TuDien_NhapMoi_KhongDeBanCu()
    {
        var svc = new LogDictionaryService(NullLoggerFactory.Instance, _db);
        var templates = Enumerable.Range(0, 8).Select(i => i == 7 ? "a\0b" : $"t{i}").ToList();
        var dto = await svc.CreateAsync(new LogDictionaryCreateRequest { Version = " v2 ", Templates = templates });
        Assert.Equal(("v2", 8), (dto.Version, dto.ConceptCount));
        var saved = _db.All<LogDictionary>().Single(d => d.Version == "v2");
        Assert.Equal(Enumerable.Range(0, 8), saved.Templates.Select(t => t.ConceptId));
        Assert.Equal("ab", saved.Templates.Last().Content);
        await Rejected(() => svc.CreateAsync(new LogDictionaryCreateRequest { Version = "v1", Templates = templates }));
        await Rejected(() => svc.CreateAsync(new LogDictionaryCreateRequest { Version = "v3", Templates = ["a"] }));
    }

    // ---- HTTP client nói chuyện với AI server ----

    private static AiInferenceClient Client(Func<HttpRequestMessage, string, (int, string)> reply)
        => new(new InferenceOptions { BaseUrl = "http://ai/", ApiKey = "k" }, new StubHandler(reply));

    [Fact]
    public async Task Client_DocHealthMoiVaCu()
    {
        var info = await Client((_, _) => (200, """{"status":"ok","model_loaded":true,"registry":true,"model_name":"art","model_sha256":"AB","vocab_size":9}""")).GetInfoAsync(default);
        Assert.True(info.SupportsRegistry && info.Serves("art", "ab"));
        Assert.False(info.Serves("art", "cd"));
        var old = await Client((_, _) => (200, """{"status":"ok"}""")).GetInfoAsync(default);
        Assert.True(old.ModelLoaded && !old.SupportsRegistry);
    }

    [Fact]
    public async Task Client_LoiTuAiServer_GiuNguyenLyDo()
    {
        var ex = await Assert.ThrowsAsync<AiServerException>(() => Client((_, _) => (422, """{"detail":"tệp hỏng"}""")).LoadModelAsync("a", default));
        Assert.Equal((422, "tệp hỏng"), (ex.StatusCode, ex.Message));
        ex = await Assert.ThrowsAsync<AiServerException>(() => Client((_, _) => (502, "<html>")).ListModelsAsync(default));
        Assert.Equal(502, ex.StatusCode);
        Assert.DoesNotContain("html", ex.Message);
    }

    [Fact]
    public async Task Client_Forward_GuiTenMoHinh_ChiKhiCo()
    {
        var bodies = new List<string>();
        var client = Client((r, body) => { bodies.Add(body); return (200, """{"logits":[[0,1]]}"""); });
        await client.ForwardAsync([new AiForwardItem([5], [1])], default, "art");
        await client.ForwardAsync([new AiForwardItem([5], [1])], default);
        Assert.Contains("\"model\":\"art\"", bodies[0]);
        Assert.DoesNotContain("model", bodies[1]);
    }

    [Fact]
    public async Task Client_DocDanhSachVaThongKe()
    {
        var client = Client((r, _) => r.RequestUri!.AbsolutePath.EndsWith("concept-stats")
            ? (200, """{"7":0.9,"x":0.1}""")
            : (200, """{"active":null,"models":[{"name":"a","sha256":"s","vocab_size":9,"metrics":{"f1":0.5,"note":"x"},"error":null}]}"""));
        var m = Assert.Single(await client.ListModelsAsync(default));
        Assert.Equal((0.5, null), (m.Metrics["f1"], m.Metrics["note"]));
        Assert.Equal(0.9, Assert.Single(await client.GetConceptStatsAsync("a", default)).Value);
    }

    // ---- Đồ giả ----

    private sealed class StubHandler(Func<HttpRequestMessage, string, (int, string)> reply) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("k", Assert.Single(request.Headers.GetValues("x-api-key")));
            var (code, text) = reply(request, request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct));
            return new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FakeAi : IAiInferenceClient
    {
        public List<AiModelInfo> Models { get; } = [];
        public string? Loaded { get; set; }
        public bool Registry { get; set; } = true;
        public int LoadCalls { get; private set; }
        public Exception? LoadError { get; set; }
        public Exception? InfoError { get; set; }
        public bool IsConfigured => true;

        public void Add(string name, string? sha, int? vocab, string? error = null)
            => Models.Add(new AiModelInfo(name, name, "w.bin", sha, vocab, false, "v1", null, null, new Dictionary<string, double?>(), error));

        public Task<AiServerInfo> GetInfoAsync(CancellationToken ct)
            => InfoError != null ? Task.FromException<AiServerInfo>(InfoError)
                : Task.FromResult(new AiServerInfo(!Registry || Loaded != null, "w.bin", 100, Loaded, Models.FirstOrDefault(m => m.Name == Loaded)?.Sha256, Registry));

        public Task<IReadOnlyList<AiModelInfo>> ListModelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<AiModelInfo>>(Models);
        public Task CheckModelAsync(string name, CancellationToken ct) => Task.CompletedTask;

        public Task<AiModelInfo> UploadModelAsync(string name, IReadOnlyList<ModelUploadFile> files, CancellationToken ct)
        {
            if (Models.Any(m => m.Name == name)) return Task.FromException<AiModelInfo>(new AiServerException("đã có mô hình khác", 409));
            Add(name, "sha-" + name, 100);
            return Task.FromResult(Models[^1]);
        }

        public Task<AiServerInfo> LoadModelAsync(string name, CancellationToken ct)
        {
            LoadCalls++;
            if (LoadError != null) return Task.FromException<AiServerInfo>(LoadError);
            Loaded = name;
            return GetInfoAsync(ct);
        }

        public Task<IReadOnlyDictionary<int, double>> GetConceptStatsAsync(string name, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<int>> ParseLogsAsync(string name, IReadOnlyList<RawLogMessage> messages, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<double[]>> ForwardAsync(IReadOnlyList<AiForwardItem> items, CancellationToken ct, string? expectedModel = null) => throw new NotSupportedException();
    }

    private sealed class FakeUow : IUnitOfWork
    {
        private readonly Dictionary<Type, object> _repos = [];
        private long _nextId = 1;

        public IBaseRepository<T> Repository<T>() where T : BaseEntity => Repo<T>();
        private FakeRepo<T> Repo<T>() where T : BaseEntity
        {
            if (!_repos.TryGetValue(typeof(T), out var r)) _repos[typeof(T)] = r = new FakeRepo<T>(() => _nextId++);
            return (FakeRepo<T>)r;
        }

        public T Seed<T>(T entity) where T : BaseEntity { Repo<T>().Add(entity); return entity; }
        public List<T> All<T>() where T : BaseEntity => Repo<T>().Rows;

        public Task<int> SaveChangesAsync() => Task.FromResult(1);
        public Task BeginTransactionAsync() => Task.CompletedTask;
        public Task CommitTransactionAsync() => Task.CompletedTask;
        public Task RollbackTransactionAsync() => Task.CompletedTask;
        public void Dispose() { }
    }

    private sealed class FakeRepo<T>(Func<long> nextId) : IBaseRepository<T> where T : BaseEntity
    {
        public List<T> Rows { get; } = [];

        public void Add(params T[] entities)
        {
            foreach (var e in entities)
            {
                if (e.Id == 0) e.Id = nextId();
                if (e.GuidId == Guid.Empty) e.GuidId = Guid.NewGuid();
                Rows.Add(e);
            }
        }
        public void Update(params T[] entities) => Assert.All(entities, e => Assert.Contains(e, Rows));
        public void Delete(params T[] entities) { foreach (var e in entities) Rows.Remove(e); }

        private IEnumerable<T> Query(Expression<Func<T, bool>> p, Expression<Func<T, object>>? orderBy, bool? asc, int? index, int? size)
        {
            var q = Rows.Where(p.Compile());
            if (orderBy != null) q = asc == false ? q.OrderByDescending(orderBy.Compile()) : q.OrderBy(orderBy.Compile());
            return size == null ? q : q.Skip(((index ?? 1) - 1) * size.Value).Take(size.Value);
        }

        public Task<T?> GetFirstAsync(Expression<Func<T, bool>> predicate, params Expression<Func<T, object>>[] includes)
            => Task.FromResult(Rows.FirstOrDefault(predicate.Compile()));
        public Task<TResult?> GetFirstAsync<TResult>(Expression<Func<T, bool>> predicate, Expression<Func<T, TResult>>? selector = null)
            => Task.FromResult(Rows.Where(predicate.Compile()).Select(selector!.Compile()).FirstOrDefault());
        public Task<List<T>> GetAllAsync(Expression<Func<T, bool>> predicate, int? pageIndex = null, int? pageSize = null,
            Expression<Func<T, object>>? orderBy = null, bool? asc = null, params Expression<Func<T, object>>[] includes)
            => Task.FromResult(Query(predicate, orderBy, asc, pageIndex, pageSize).ToList());
        public Task<List<TResult>> GetAllAsync<TResult>(Expression<Func<T, bool>> predicate, Expression<Func<T, TResult>>? selector = null,
            int? pageIndex = null, int? pageSize = null, Expression<Func<T, object>>? orderBy = null, bool? asc = null)
            => Task.FromResult(Query(predicate, orderBy, asc, pageIndex, pageSize).Select(selector!.Compile()).ToList());
        public Task<Paginated<TResult>> GetPagingAsync<TResult>(Expression<Func<T, bool>> predicate, int pageIndex, int pageSize,
            Expression<Func<T, object>>? orderBy = null, bool asc = false, Expression<Func<T, TResult>>? selector = null) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate) => Task.FromResult(Rows.Any(predicate.Compile()));
        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null) => Task.FromResult(Rows.Count);
    }
}
