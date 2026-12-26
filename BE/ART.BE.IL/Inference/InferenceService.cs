using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.InferenceContext.Services.Impl;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.DL;
using ART.BE.Shared.Base;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.Inference
{
    /// <summary>
    /// Chu kỳ suy luận: với mỗi thiết bị đang giám sát lấy cửa sổ log mới nhất trong (τ - độ dài cửa sổ, τ],
    /// gọi AI server, ghi dự báo, áp chính sách cảnh báo và ghi chỉ số chất lượng dữ liệu.
    /// Khoá duy nhất là τ (InferenceRun.WindowEndUtc) nên chạy lại cùng cửa sổ không tạo bản ghi trùng.
    /// </summary>
    public sealed class InferenceService(AppDbContext db, IAiInferenceClient ai, InferenceOptions opt, ILogEventStore store) : IInferenceService
    {
        private const int DeviceChunk = 50;
        private const double HighUnkRate = 0.2;

        /// <summary>Đọc cửa sổ từ MongoDB (luồng realtime) khi đã cấu hình; ngược lại đọc bảng LogWindows (dữ liệu nạp từ dataset).</summary>
        private bool UseMongo => store.IsConfigured && !string.Equals(opt.Source, "postgres", StringComparison.OrdinalIgnoreCase);

        public async Task<InferenceRunResultDto> RunCycleAsync(DateTime? windowEndUtc, Action<string>? log, CancellationToken ct)
        {
            log ??= _ => { };

            var model = await db.Set<ModelVersion>().AsNoTracking().Include(m => m.Dictionary).FirstOrDefaultAsync(m => m.IsActive, ct)
                ?? throw new InvalidOperationException("Chưa có phiên bản mô hình nào được kích hoạt");

            DateTime tau;
            if (windowEndUtc.HasValue)
            {
                tau = AsUtc(windowEndUtc.Value);
            }
            else if (UseMongo)
            {
                // Luồng realtime: cửa sổ kết thúc ở mốc 5 phút gần nhất (cron chạy lệch sau mốc 1 phút để dữ liệu kịp về)
                var n = DateTime.UtcNow;
                tau = new DateTime(n.Ticks - n.Ticks % TimeSpan.FromMinutes(5).Ticks, DateTimeKind.Utc);
            }
            else
            {
                var latest = await db.Set<LogWindow>().MaxAsync(w => (DateTime?)w.WindowEndUtc, ct)
                    ?? throw new InvalidOperationException("Chưa có cửa sổ log nào trong CSDL");
                tau = latest;
            }
            var start = tau - TimeSpan.FromMinutes(opt.WindowMinutes);

            // Khóa tư vấn Postgres theo τ: mỗi chu kỳ chỉ một tiến trình xử lý (hai job/runner trùng lịch không giẫm lên nhau).
            // Khóa gắn với kết nối nên giữ kết nối mở suốt chu kỳ; tự nhả khi kết nối đóng nếu tiến trình chết.
            await db.Database.OpenConnectionAsync(ct);
            var locked = false;
            try
            {
                locked = await TryAdvisoryLockAsync(tau, ct);
                if (!locked)
                {
                    log($"Chu kỳ {tau:O} đang được tiến trình khác xử lý, bỏ qua");
                    // Trả mã chu kỳ đang được xử lý để dashboard không chọn nhầm một ID rỗng (Guid.Empty chỉ khi bản ghi chưa kịp tạo)
                    var existing = await db.Set<InferenceRun>().AsNoTracking()
                        .Where(r => r.WindowEndUtc == tau).Select(r => (Guid?)r.GuidId).FirstOrDefaultAsync(ct);
                    return new InferenceRunResultDto(existing ?? Guid.Empty, tau, true, 0, 0, 0, 0);
                }
                return await RunLockedAsync(model, tau, start, log, ct);
            }
            finally
            {
                if (locked) await AdvisoryUnlockAsync(tau);
                await db.Database.CloseConnectionAsync();
            }
        }

        private readonly Lazy<Dictionary<int, double>?> _psiReference = new(() => null);

        /// <summary>
        /// Phân tích nguyên nhân cho các thiết bị đã cảnh báo: xếp hạng các mẫu log trong cửa sổ theo xác suất sự cố có điều kiện
        /// P(sự cố | mẫu log) của chính mô hình đang chạy và giữ tối đa INFERENCE_CAUSE_TOPK mẫu đứng đầu.
        /// Mẫu không có trong thống kê thì bỏ qua. Số thiết bị theo Top N của chính sách cảnh báo, giới hạn 90 giây mỗi chu kỳ.
        /// </summary>
        private async Task EstimateCausesAsync(ModelVersion model, long runId, Dictionary<long, (int[] Tokens, int[] DeviceIds)> tokenMap, Action<string> log, CancellationToken ct)
        {
            if (opt.CauseTopK <= 0) return;
            if (opt.UnkConceptId < 0) { log("Bỏ qua gợi ý nguyên nhân: chưa đặt AI_UNK_CONCEPT_ID"); return; }

            var alerted = await db.Set<Prediction>().AsNoTracking()
                .Where(p => p.RunId == runId && p.IsAlert)
                .OrderByDescending(p => p.PCombined)
                .Select(p => new { p.Id, p.DeviceId, p.PArt }).ToListAsync(ct);
            if (alerted.Count == 0) return;

            var stats = await GetConceptStatsAsync(model, log, ct);
            if (stats.Count == 0) return;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var budget = TimeSpan.FromSeconds(90);
            int devicesDone = 0, causes = 0;
            foreach (var a in alerted)
            {
                if (sw.Elapsed > budget) { log("Hết thời gian ước lượng nguyên nhân, bỏ qua các thiết bị còn lại"); break; }
                if (!tokenMap.TryGetValue(a.DeviceId, out var seq)) continue;

                // Mã không có trong thống kê thì bỏ qua (không bịa điểm)
                var scored = seq.Tokens.Where(t => t != opt.UnkConceptId)
                    .GroupBy(t => t)
                    .Select(g => new
                    {
                        Ok = stats.TryGetValue(g.Key, out var p),
                        Concept = g.Key,
                        Count = g.Count(),
                        Prob = p
                    })
                    .Where(x => x.Ok && x.Prob > 0)
                    .OrderByDescending(x => x.Prob)
                    .ThenByDescending(x => x.Count)
                    .Take(opt.CauseTopK)
                    .ToList();
                if (scored.Count == 0) continue;

                short rank = 1;
                foreach (var s in scored)
                    db.Add(Stamp(new PredictionCause { PredictionId = a.Id, Rank = rank++, ConceptId = s.Concept, Ct = s.Prob, Occurrences = s.Count }));
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
                devicesDone++; causes += scored.Count;
            }
            log($"Phân tích nguyên nhân (xác suất có điều kiện): {causes} mã cho {devicesDone}/{alerted.Count} thiết bị cảnh báo");
        }

        /// <summary>Thống kê theo (mô hình, mã băm). Dùng chung cho mọi chu kỳ vì tệp trong một phiên bản không đổi.</summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyDictionary<int, double>> _statsByModel = new();

        /// <summary>
        /// Mã khái niệm chỉ có nghĩa trong từ điển của mô hình, nên thống kê phải lấy từ chính mô hình đó (AI server giữ cùng trọng số).
        /// Bản ghi kiểu cũ (không có ModelKey) dùng tệp concept_stats.json đi kèm ứng dụng.
        /// </summary>
        private async Task<IReadOnlyDictionary<int, double>> GetConceptStatsAsync(ModelVersion model, Action<string> log, CancellationToken ct)
        {
            if (model.ModelKey == null) return ConceptIncidentStatistics.All;

            var key = $"{model.ModelKey}|{model.Sha256}";
            if (_statsByModel.TryGetValue(key, out var cached)) return cached;

            var stats = await ai.GetConceptStatsAsync(model.ModelKey, ct);
            if (stats.Count == 0)
            {
                // Không nhớ kết quả rỗng: bổ sung tệp sau thì chu kỳ kế tiếp dùng được ngay
                log($"Mô hình '{model.ModelKey}' không kèm concept_stats.json, bỏ qua gợi ý mẫu log");
                return stats;
            }
            return _statsByModel[key] = stats;
        }

        private const long LockNamespace = 0x4152540000000000L; // "ART" để khác khóa của ứng dụng khác dùng chung Postgres

        private async Task<bool> TryAdvisoryLockAsync(DateTime tau, CancellationToken ct)
        {
            var key = LockNamespace ^ tau.Ticks;
            return await db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({key}) AS \"Value\"").SingleAsync(ct);
        }

        private async Task AdvisoryUnlockAsync(DateTime tau)
        {
            var key = LockNamespace ^ tau.Ticks;
            try { await db.Database.SqlQuery<bool>($"SELECT pg_advisory_unlock({key}) AS \"Value\"").SingleAsync(CancellationToken.None); }
            catch { /* kết nối đóng sẽ tự nhả khóa */ }
        }

        private async Task<InferenceRunResultDto> RunLockedAsync(ModelVersion model, DateTime tau, DateTime start, Action<string> log, CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var run = await db.Set<InferenceRun>().FirstOrDefaultAsync(r => r.WindowEndUtc == tau, ct);
            if (run is { Status: InferenceRunStatus.Done })
            {
                log($"Chu kỳ {tau:O} đã hoàn thành trước đó, bỏ qua");
                var done = await db.Set<Prediction>().Where(p => p.RunId == run.Id).CountAsync(ct);
                var alerts = await db.Set<Prediction>().Where(p => p.RunId == run.Id && p.IsAlert).CountAsync(ct);
                return new InferenceRunResultDto(run.GuidId, tau, true, 0, done, alerts, 0);
            }

            if (run != null)
            {
                // chu kỳ Failed/Running bỏ dở: xóa kết quả dở dang rồi làm lại
                await db.Set<Prediction>().Where(p => p.RunId == run.Id).ExecuteDeleteAsync(ct);
                await db.Set<DeviceQuality>().Where(q => q.RunId == run.Id).ExecuteDeleteAsync(ct);
                await db.Set<RunQuality>().Where(q => q.RunId == run.Id).ExecuteDeleteAsync(ct);
                run.WindowStartUtc = start;
                run.Status = InferenceRunStatus.Running;
                run.Error = null;
                run.ModelVersionId = model.Id;
                run.StartedAtUtc = now;
                run.FinishedAtUtc = null;
                run.LastModifiedAt = now;
            }
            else
            {
                run = Stamp(new InferenceRun
                {
                    WindowStartUtc = start,
                    WindowEndUtc = tau,
                    StartedAtUtc = now,
                    Status = InferenceRunStatus.Running,
                    ModelVersionId = model.Id
                });
                db.Add(run);
            }
            await db.SaveChangesAsync(ct);
            log($"Chu kỳ {tau:O}, mô hình '{model.Name}'");

            try
            {
                var served = opt.VerifyModel ? await VerifyModelMatchesAsync(model, log, ct) : null;
                return await ExecuteAsync(model, run, start, tau, ConceptLimit(model.Dictionary?.ConceptCount, served), log, ct);
            }
            catch (Exception ex)
            {
                run.Status = InferenceRunStatus.Failed;
                run.Error = ex.Message.Length > 4000 ? ex.Message[..4000] : ex.Message;
                run.FinishedAtUtc = DateTime.UtcNow;
                run.LastModifiedAt = run.FinishedAtUtc.Value;
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }
        }

        /// <summary>Bảo đảm AI server đang chạy mô hình của phiên bản này, yêu cầu nạp lại nếu chạy bản khác; trả về thông tin sau cùng</summary>
        internal static async Task<AiServerInfo> EnsureServingAsync(IAiInferenceClient ai, ModelVersion model, Action<string> log, CancellationToken ct)
        {
            var info = await ai.GetInfoAsync(ct);
            if (info.SupportsRegistry && model.ModelKey != null && !info.Serves(model.ModelKey, model.Sha256))
            {
                log($"AI server đang chạy '{info.ModelName ?? "(chưa nạp)"}', yêu cầu nạp '{model.ModelKey}'");
                info = await ai.LoadModelAsync(model.ModelKey, ct);
                if (!info.Serves(model.ModelKey, model.Sha256))
                    throw new InvalidOperationException(
                        $"Tệp trọng số của '{model.ModelKey}' trên AI server khác với lúc đăng ký phiên bản '{model.Name}'");
            }
            if (!info.ModelLoaded)
                throw new InvalidOperationException("AI server chưa nạp mô hình");
            return info;
        }

        /// <summary>
        /// NFR03: tệp trọng số AI server đã nạp phải đúng bản ghi phiên bản đang kích hoạt, để kết quả không bị ghi nhầm tên mô hình.
        /// Log không hợp với mô hình thì KHÔNG chặn: mã lạ thành [UNK], dự báo vẫn chạy và chỉ kém chính xác hơn.
        /// AI server quản lý nhiều mô hình: chạy sai bản (vừa khởi động lại, hoặc bị đổi bên ngoài) thì tự nạp lại đúng bản.
        /// AI server một mô hình: không tự nạp được nên chu kỳ bị chặn thay vì âm thầm dự báo bằng mô hình cũ.
        /// Trường nào AI server không báo (bản cũ) thì không đối chiếu được, chỉ ghi cảnh báo.
        /// Trả về số mã của mô hình AI server đang chạy.
        /// </summary>
        private async Task<int?> VerifyModelMatchesAsync(ModelVersion model, Action<string> log, CancellationToken ct)
        {
            var info = await EnsureServingAsync(ai, model, log, ct);

            var conceptCount = model.Dictionary?.ConceptCount
                ?? await db.Set<LogDictionary>().AsNoTracking().Where(d => d.Id == model.DictionaryId).Select(d => (int?)d.ConceptCount).FirstOrDefaultAsync(ct);

            var warnings = new List<string>();
            var errors = FindModelMismatches(model.Name, model.ArtPath, conceptCount, info, warnings);
            foreach (var w in warnings) log("Cảnh báo: " + w);
            if (errors.Count > 0)
                throw new InvalidOperationException("AI server không khớp phiên bản mô hình đang kích hoạt: " + string.Join("; ", errors));
            return info.VocabSize;
        }

        /// <summary>Số mã dùng được: nhỏ hơn trong từ điển đã khai báo và mô hình AI server đang chạy; 0 = không giới hạn</summary>
        internal static int ConceptLimit(int? dictionary, int? served)
            => new[] { dictionary, served }.Where(v => v > 0).Min() ?? 0;

        /// <summary>So thông tin AI server báo với bản ghi phiên bản; trả về các điểm không khớp, điểm không đối chiếu được đưa vào warnings.</summary>
        internal static List<string> FindModelMismatches(string modelName, string artPath, int? conceptCount, AiServerInfo info, List<string> warnings)
        {
            var errors = new List<string>();
            var expectedFile = Path.GetFileName((artPath ?? string.Empty).Replace('\\', '/'));
            if (info.ModelFile == null)
                warnings.Add("AI server không báo tên tệp trọng số, không đối chiếu được (cần cập nhật AI server)");
            else if (!string.Equals(info.ModelFile, expectedFile, StringComparison.OrdinalIgnoreCase))
                errors.Add($"trọng số AI server đang nạp là '{info.ModelFile}', bản ghi '{modelName}' khai báo '{expectedFile}'");

            if (info.VocabSize == null)
                warnings.Add("AI server không báo kích thước từ điển, không đối chiếu được (cần cập nhật AI server)");
            else if (conceptCount != null && info.VocabSize != conceptCount)
                warnings.Add($"từ điển AI server có {info.VocabSize} mã, bản ghi '{modelName}' khai báo {conceptCount} mã; mã vượt quá được đổi thành [UNK]");
            return errors;
        }

        private async Task<InferenceRunResultDto> ExecuteAsync(ModelVersion model, InferenceRun run, DateTime start, DateTime tau, int conceptCount, Action<string> log, CancellationToken ct)
        {
            var devices = await db.Set<Device>().AsNoTracking().Where(d => d.IsMonitored)
                .Select(d => new { d.Id, d.ExternalId }).OrderBy(d => d.Id).ToListAsync(ct);
            log($"{devices.Count} thiết bị đang giám sát");

            long totalLogs = 0, totalUnk = 0;
            var hist = new Dictionary<int, long>();                           // phân phối mã khái niệm của cả chu kỳ (để tính PSI)
            var tokenMap = new Dictionary<long, (int[] Tokens, int[] DeviceIds)>(); // chuỗi đã gửi AI, để ước lượng nguyên nhân cho thiết bị cảnh báo
            int predicted = 0, missing = 0;

            var mongo = UseMongo;
            var mongoWindows = mongo ? await store.ReadWindowsAsync(start, tau, ct) : null;
            if (mongo) log($"Đọc cửa sổ từ MongoDB: {mongoWindows!.Count} thiết bị có log trong ({start:HH:mm}, {tau:HH:mm}] UTC");

            foreach (var chunk in devices.Chunk(DeviceChunk))
            {
                ct.ThrowIfCancellationRequested();
                var ids = chunk.Select(d => d.Id).ToList();

                Dictionary<long, (int[] Tokens, int TokenCount)> latestByDevice;
                if (mongo)
                {
                    latestByDevice = chunk.Where(d => mongoWindows!.ContainsKey(d.Id))
                        .ToDictionary(d => d.Id, d => (mongoWindows![d.Id], mongoWindows[d.Id].Length));

                    // Lưu bản sao cửa sổ vào LogWindows để tra cứu/RCA về sau (bỏ qua cửa sổ đã có)
                    var have = await db.Set<LogWindow>().Where(w => w.WindowEndUtc == tau && ids.Contains(w.DeviceId))
                        .Select(w => w.DeviceId).ToListAsync(ct);
                    foreach (var (devId, win) in latestByDevice.Where(kv => !have.Contains(kv.Key)))
                        db.Add(Stamp(new LogWindow { DeviceId = devId, WindowStartUtc = start, WindowEndUtc = tau, Tokens = win.Tokens, TokenCount = win.TokenCount }));

                    // Hai runner cùng chạy một τ: runner kia đã ghi trước giữa lúc kiểm tra và lưu => trùng khoá (23505).
                    // Bản sao cửa sổ chỉ để tra cứu nên bỏ qua; các bản ghi khác vẫn được lưu ở lần SaveChanges kế.
                    try { await db.SaveChangesAsync(ct); }
                    catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("23505") == true)
                    {
                        log("Cửa sổ log đã được runner khác ghi, bỏ qua bản sao trùng");
                        foreach (var e in db.ChangeTracker.Entries<LogWindow>().Where(e => e.State == EntityState.Added).ToList())
                            e.State = EntityState.Detached;
                    }
                }
                else
                {
                    var windows = await db.Set<LogWindow>().AsNoTracking()
                        .Where(w => w.WindowEndUtc > start && w.WindowEndUtc <= tau && ids.Contains(w.DeviceId))
                        .Select(w => new { w.DeviceId, w.WindowEndUtc, w.Tokens, w.TokenCount })
                        .ToListAsync(ct);
                    latestByDevice = windows.GroupBy(w => w.DeviceId)
                        .ToDictionary(g => g.Key, g => { var w = g.OrderByDescending(x => x.WindowEndUtc).First(); return (w.Tokens, w.TokenCount); });
                }

                var inputs = new List<(long DeviceId, int[] Tokens, int[] DeviceIds)>();
                foreach (var d in chunk)
                {
                    if (!latestByDevice.TryGetValue(d.Id, out var w) || w.Tokens.Length == 0)
                    {
                        missing++;
                        db.Add(Stamp(new DeviceQuality { RunId = run.Id, DeviceId = d.Id, LogCount = 0, UnkRate = 0, Status = DeviceQualityStatus.MissingLog }));
                        continue;
                    }

                    var tokens = opt.MaxTokens > 0 && w.Tokens.Length > opt.MaxTokens
                        ? w.Tokens[^opt.MaxTokens..]
                        : w.Tokens;
                    tokens = MapUnknown(tokens, conceptCount, opt.UnkConceptId);

                    var unk = opt.UnkConceptId >= 0 ? tokens.Count(t => t == opt.UnkConceptId) : 0;
                    var unkRate = (double)unk / tokens.Length;
                    foreach (var t in tokens) hist[t] = hist.GetValueOrDefault(t) + 1;
                    totalLogs += w.TokenCount;
                    totalUnk += unk;
                    db.Add(Stamp(new DeviceQuality
                    {
                        RunId = run.Id,
                        DeviceId = d.Id,
                        LogCount = w.TokenCount,
                        UnkRate = unkRate,
                        Status = unkRate > HighUnkRate ? DeviceQualityStatus.HighUnk : DeviceQualityStatus.Ok
                    }));

                    var devIds = Enumerable.Repeat(d.ExternalId, tokens.Length).ToArray();
                    inputs.Add((d.Id, tokens, devIds));
                    tokenMap[d.Id] = (tokens, devIds);
                }

                // AI server không nhận mặt nạ đệm: chỉ gộp các chuỗi cùng độ dài vào một lần gọi
                foreach (var sameLength in inputs.GroupBy(i => i.Tokens.Length))
                {
                    foreach (var batch in sameLength.Chunk(opt.BatchSize))
                    {
                        var logits = await ai.ForwardAsync(
                            batch.Select(b => new AiForwardItem(b.Tokens, b.DeviceIds)).ToList(), ct, model.ModelKey);

                        for (int i = 0; i < batch.Length; i++)
                        {
                            var p = SoftmaxPositive(logits[i]);
                            db.Add(Stamp(new Prediction
                            {
                                RunId = run.Id,
                                DeviceId = batch[i].DeviceId,
                                PArt = p,
                                PLgbm = null,
                                PCombined = p
                            }));
                            predicted++;
                        }
                    }
                }

                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear(); // giữ bộ nhớ thấp khi có nhiều thiết bị
                log($"Đã xử lý {Math.Min(devices.Count, (predicted + missing))}/{devices.Count} thiết bị");
            }

            var alerts = await ApplyAlertPolicyAsync(run.Id, ct);

            // Gợi ý nguyên nhân (xấp xỉ): lỗi ở bước này không được làm hỏng chu kỳ
            try { await EstimateCausesAsync(model, run.Id, tokenMap, log, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                db.ChangeTracker.Clear();
                log($"Bỏ qua gợi ý nguyên nhân do lỗi: {ex.Message}");
            }

            // Ghi kết quả vào log: các thiết bị có xác suất cao nhất (cảnh báo luôn nằm đầu danh sách)
            var top = await (from p in db.Set<Prediction>().AsNoTracking()
                             join d in db.Set<Device>().AsNoTracking() on p.DeviceId equals d.Id
                             where p.RunId == run.Id
                             orderby p.PCombined descending
                             select new { d.Hostname, d.Ip, p.PCombined, p.IsAlert })
                            .Take(Math.Max(10, alerts)).ToListAsync(ct);
            if (top.Count > 0)
            {
                log($"Kết quả suy luận (xác suất sự cố cao nhất, {alerts} cảnh báo):");
                foreach (var t in top)
                    log($"  {(t.IsAlert ? "[CẢNH BÁO]" : "[bình thường]")} {t.Hostname} ({t.Ip}): {t.PCombined:P2}");
            }

            db.Add(Stamp(new RunQuality
            {
                RunId = run.Id,
                TotalLogs = totalLogs,
                UnkRate = totalLogs > 0 ? (double)totalUnk / totalLogs : 0,
                Psi = null // Bỏ tính PSI theo thiết kế mới
            }));

            var finished = DateTime.UtcNow;
            await db.Set<InferenceRun>().Where(r => r.Id == run.Id).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, InferenceRunStatus.Done)
                .SetProperty(r => r.FinishedAtUtc, finished)
                .SetProperty(r => r.LastModifiedAt, finished), ct);
            await db.SaveChangesAsync(ct);

            log($"Hoàn tất: {predicted} dự báo, {alerts} cảnh báo, {missing} thiết bị mất log");
            return new InferenceRunResultDto(run.GuidId, tau, false, devices.Count, predicted, alerts, missing);
        }

        private async Task<int> ApplyAlertPolicyAsync(long runId, CancellationToken ct)
        {
            var policy = await db.Set<AlertPolicy>().AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
            var threshold = AlertPolicyService.EffectiveThreshold(policy);

            var saved = await db.Set<Setting>().AsNoTracking().Where(s => s.Key == AlertPolicyService.TopNKey)
                .Select(s => s.Value).FirstOrDefaultAsync(ct);
            var topN = AlertPolicyService.ParseTopN(saved);

            // Cảnh báo tối đa N thiết bị có xác suất cao nhất trong số thiết bị đạt ngưỡng
            var alertIds = await db.Set<Prediction>().Where(p => p.RunId == runId && p.PCombined >= threshold)
                .OrderByDescending(p => p.PCombined).ThenBy(p => p.Id)
                .Take(topN).Select(p => p.Id).ToListAsync(ct);
            return await db.Set<Prediction>().Where(p => alertIds.Contains(p.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsAlert, true), ct);
        }

        /// <summary>
        /// Đổi mã nằm ngoài từ điển của mô hình về [UNK]. Log nhận trước khi đổi sang mô hình có từ điển nhỏ hơn
        /// vẫn còn trong cửa sổ, gửi thẳng sẽ làm AI server lỗi.
        /// </summary>
        internal static int[] MapUnknown(int[] tokens, int conceptCount, int unkConceptId)
            => conceptCount > 0 && unkConceptId >= 0 && tokens.Any(t => t >= conceptCount)
                ? tokens.Select(t => t >= conceptCount ? unkConceptId : t).ToArray()
                : tokens;

        /// <summary>Xác suất lớp 1 (có sự cố) từ logits hai lớp</summary>
        internal static double SoftmaxPositive(double[] logits)
        {
            if (logits.Length < 2) throw new InvalidOperationException("Logits phải có ít nhất 2 phần tử");
            var max = Math.Max(logits[0], logits[1]);
            var e0 = Math.Exp(logits[0] - max);
            var e1 = Math.Exp(logits[1] - max);
            return e1 / (e0 + e1);
        }

        private static DateTime AsUtc(DateTime d) => d.Kind switch
        {
            DateTimeKind.Utc => d,
            DateTimeKind.Local => d.ToUniversalTime(),
            _ => DateTime.SpecifyKind(d, DateTimeKind.Utc)
        };

        /// <summary>DbContext thô (JobRunner) không có interceptor audit nên phải tự gán các trường nền</summary>
        private static T Stamp<T>(T e) where T : BaseEntity
        {
            var now = DateTime.UtcNow;
            e.GuidId = Guid.NewGuid();
            e.CreatedAt = now;
            e.LastModifiedAt = now;
            e.CreatedBy = "system";
            e.LastModifiedBy = "system";
            return e;
        }
    }
}
