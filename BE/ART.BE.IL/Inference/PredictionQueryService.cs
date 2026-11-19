using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.InferenceContext.DTOs;
using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.DL;
using ART.BE.Shared.DTOs;
using ART.BE.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.Inference
{
    public sealed class PredictionQueryService(AppDbContext db, ILogEventStore logStore) : IPredictionQueryService
    {
        private const int MaxPageSize = 200;
        private const int MaxLogLimit = 1000;

        public async Task<List<DeviceLogDto>> GetDeviceLogsAsync(Guid deviceId, DateTime? fromUtc, DateTime? toUtc, int limit)
        {
            var deviceDbId = await db.Set<Device>().AsNoTracking().Where(d => d.GuidId == deviceId)
                .Select(d => (long?)d.Id).FirstOrDefaultAsync()
                ?? throw CustomException.NotFound($"Không tìm thấy thiết bị với ID = {deviceId}");
            if (!logStore.IsConfigured)
                throw CustomException.BadRequest("Hệ thống chưa cấu hình MongoDB (MONGO_CONNECTION)");

            var to = toUtc.HasValue ? ToUtc(toUtc.Value) : DateTime.UtcNow;
            var from = fromUtc.HasValue ? ToUtc(fromUtc.Value) : to.AddMinutes(-15);
            if (from > to) throw CustomException.BadRequest("Khoảng thời gian không hợp lệ: from phải trước to");
            limit = Math.Clamp(limit, 1, MaxLogLimit);

            var events = await logStore.ReadDeviceEventsAsync(deviceDbId, from, to, limit);

            var dictId = await db.Set<ModelVersion>().AsNoTracking().Where(m => m.IsActive)
                .Select(m => (long?)m.DictionaryId).FirstOrDefaultAsync();
            var templates = new Dictionary<int, string>();
            if (dictId.HasValue && events.Count > 0)
            {
                var ids = events.Select(e => e.Concept).Distinct().ToList();
                templates = await db.Set<LogTemplate>().AsNoTracking()
                    .Where(t => t.DictionaryId == dictId.Value && ids.Contains(t.ConceptId))
                    .ToDictionaryAsync(t => t.ConceptId, t => t.Content);
            }
            return events.Select(e => new DeviceLogDto(e.TsUtc, e.Concept, templates.GetValueOrDefault(e.Concept))).ToList();
        }

        public async Task<RunDto?> GetLatestRunAsync()
        {
            var id = await db.Set<InferenceRun>().AsNoTracking()
                .Where(r => r.Status == InferenceRunStatus.Done)
                .OrderByDescending(r => r.WindowEndUtc).Select(r => (Guid?)r.GuidId).FirstOrDefaultAsync();
            return id == null ? null : await GetRunAsync(id.Value);
        }

        public async Task<Paginated<RunDto>> GetRunsAsync(DateTime? fromUtc, DateTime? toUtc, string? status, int pageIndex, int pageSize)
        {
            pageIndex = Math.Max(1, pageIndex);
            pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

            var q = db.Set<InferenceRun>().AsNoTracking().AsQueryable();
            if (fromUtc.HasValue) { var f = ToUtc(fromUtc.Value); q = q.Where(r => r.WindowEndUtc >= f); }
            if (toUtc.HasValue) { var t = ToUtc(toUtc.Value); q = q.Where(r => r.WindowEndUtc <= t); }
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<InferenceRunStatus>(status, true, out var st))
                    throw CustomException.BadRequest($"Trạng thái không hợp lệ: {status} (Running, Done, Failed)");
                q = q.Where(r => r.Status == st);
            }

            var total = await q.CountAsync();
            var rows = await q.OrderByDescending(r => r.WindowEndUtc)
                .Skip((pageIndex - 1) * pageSize).Take(pageSize)
                .Select(r => new
                {
                    r.GuidId, r.WindowStartUtc, r.WindowEndUtc, r.StartedAtUtc, r.FinishedAtUtc, r.Status, r.Error,
                    ModelName = r.ModelVersion.Name,
                    Count = r.Predictions.Count(),
                    Alerts = r.Predictions.Count(p => p.IsAlert)
                })
                .ToListAsync();

            var items = rows.Select(r => new RunDto(r.GuidId, r.WindowStartUtc, r.WindowEndUtc, r.StartedAtUtc,
                r.FinishedAtUtc, r.Status.ToString(), r.Error, r.ModelName, r.Count, r.Alerts)).ToList();
            return new Paginated<RunDto> { TotalItems = total, PageIndex = pageIndex, PageSize = pageSize, Items = items };
        }

        public async Task<DeviceSummaryDto> GetDeviceSummaryAsync(Guid deviceId)
        {
            var d = await db.Set<Device>().AsNoTracking().Where(x => x.GuidId == deviceId)
                .Select(x => new { x.Id, x.GuidId, x.ExternalId, x.Hostname, x.Ip, x.IsMonitored })
                .FirstOrDefaultAsync()
                ?? throw CustomException.NotFound($"Không tìm thấy thiết bị với ID = {deviceId}");

            var last = await db.Set<Prediction>().AsNoTracking()
                .Where(p => p.DeviceId == d.Id && p.Run.Status == InferenceRunStatus.Done)
                .OrderByDescending(p => p.Run.WindowEndUtc)
                .Select(p => new LastPredictionDto(p.GuidId, p.Run.GuidId, p.Run.WindowEndUtc, p.PCombined, p.IsAlert))
                .FirstOrDefaultAsync();

            var since = DateTime.UtcNow.AddHours(-24);
            var alerts = await db.Set<Prediction>().AsNoTracking()
                .CountAsync(p => p.DeviceId == d.Id && p.IsAlert && p.Run.WindowEndUtc >= since);

            var q = await db.Set<DeviceQuality>().AsNoTracking()
                .Where(x => x.DeviceId == d.Id)
                .OrderByDescending(x => x.Run.WindowEndUtc)
                .Select(x => new { RunGuid = x.Run.GuidId, x.Run.WindowEndUtc, x.LogCount, x.UnkRate, x.Status })
                .FirstOrDefaultAsync();

            return new DeviceSummaryDto(d.GuidId, d.ExternalId, d.Hostname, d.Ip, d.IsMonitored, last, alerts,
                q == null ? null : new LastQualityDto(q.RunGuid, q.WindowEndUtc, q.LogCount, q.UnkRate, q.Status.ToString()));
        }

        public async Task<AlertListDto> GetAlertsAsync(Guid? runId, bool onlyAlerts = true, string? search = null)
        {
            var run = runId.HasValue ? await GetRunAsync(runId.Value) : await GetLatestRunAsync();
            if (run == null && runId.HasValue)
                throw CustomException.NotFound($"Không tìm thấy chu kỳ với ID = {runId}");
            if (run == null) return new AlertListDto(null, []);

            var q = db.Set<Prediction>().AsNoTracking().Where(p => p.Run.GuidId == run.Id);
            if (onlyAlerts) q = q.Where(p => p.IsAlert);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                q = q.Where(p => p.Device.Hostname.ToLower().Contains(s) || p.Device.Ip.ToLower().Contains(s));
            }

            var items = await q
                .OrderByDescending(p => p.PCombined)
                .Select(p => new AlertItemDto(p.GuidId, p.Device.GuidId, p.Device.Hostname, p.Device.Ip,
                    p.PArt, p.PLgbm, p.PCombined, p.IsAlert))
                .ToListAsync();
            return new AlertListDto(run, items);
        }

        public async Task<PredictionDetailDto> GetPredictionAsync(Guid predictionId)
        {
            var p = await db.Set<Prediction>().AsNoTracking()
                .Where(x => x.GuidId == predictionId)
                .Select(x => new
                {
                    x.Id, x.GuidId, x.PArt, x.PLgbm, x.PCombined, x.IsAlert,
                    RunGuid = x.Run.GuidId,
                    DictionaryId = x.Run.ModelVersion.DictionaryId,
                    DeviceGuid = x.Device.GuidId, x.Device.Hostname, x.Device.Ip
                })
                .FirstOrDefaultAsync()
                ?? throw CustomException.NotFound($"Không tìm thấy dự báo với ID = {predictionId}");

            var run = await GetRunAsync(p.RunGuid)!;

            var causes = await db.Set<PredictionCause>().AsNoTracking()
                .Where(c => c.PredictionId == p.Id).OrderBy(c => c.Rank).ToListAsync();
            var conceptIds = causes.Select(c => c.ConceptId).ToList();
            var templates = await db.Set<LogTemplate>().AsNoTracking()
                .Where(t => t.DictionaryId == p.DictionaryId && conceptIds.Contains(t.ConceptId))
                .ToDictionaryAsync(t => t.ConceptId, t => t.Content);

            return new PredictionDetailDto(
                p.GuidId, run!, p.DeviceGuid, p.Hostname, p.Ip, p.PArt, p.PLgbm, p.PCombined, p.IsAlert,
                causes.Select(c => new CauseDto(c.Rank, c.ConceptId,
                    templates.GetValueOrDefault(c.ConceptId), c.Ct, c.Occurrences)).ToList());
        }

        public async Task<Paginated<DevicePredictionDto>> GetDevicePredictionsAsync(
            Guid deviceId, DateTime? fromUtc, DateTime? toUtc, int pageIndex, int pageSize)
        {
            if (!await db.Set<Device>().AnyAsync(d => d.GuidId == deviceId))
                throw CustomException.NotFound($"Không tìm thấy thiết bị với ID = {deviceId}");

            pageIndex = Math.Max(1, pageIndex);
            pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

            var q = db.Set<Prediction>().AsNoTracking().Where(p => p.Device.GuidId == deviceId);
            if (fromUtc.HasValue) { var f = ToUtc(fromUtc.Value); q = q.Where(p => p.Run.WindowEndUtc >= f); }
            if (toUtc.HasValue) { var t = ToUtc(toUtc.Value); q = q.Where(p => p.Run.WindowEndUtc <= t); }

            var total = await q.CountAsync();
            var items = await q.OrderByDescending(p => p.Run.WindowEndUtc)
                .Skip((pageIndex - 1) * pageSize).Take(pageSize)
                .Select(p => new DevicePredictionDto(p.GuidId, p.Run.GuidId, p.Run.WindowStartUtc, p.Run.WindowEndUtc,
                    p.PArt, p.PLgbm, p.PCombined, p.IsAlert))
                .ToListAsync();

            return new Paginated<DevicePredictionDto> { TotalItems = total, PageIndex = pageIndex, PageSize = pageSize, Items = items };
        }

        public async Task<List<RunQualityDto>> GetQualityAsync(DateTime? fromUtc, DateTime? toUtc)
        {
            var q = db.Set<RunQuality>().AsNoTracking().AsQueryable();
            if (fromUtc.HasValue) { var f = ToUtc(fromUtc.Value); q = q.Where(x => x.Run.WindowEndUtc >= f); }
            if (toUtc.HasValue) { var t = ToUtc(toUtc.Value); q = q.Where(x => x.Run.WindowEndUtc <= t); }

            return await q.OrderByDescending(x => x.Run.WindowEndUtc).Take(1000)
                .Select(x => new RunQualityDto(x.Run.GuidId, x.Run.WindowEndUtc, x.TotalLogs, x.UnkRate, x.Psi))
                .ToListAsync();
        }

        public async Task<List<DeviceQualityDto>> GetDeviceQualityAsync(Guid runId)
        {
            if (!await db.Set<InferenceRun>().AnyAsync(r => r.GuidId == runId))
                throw CustomException.NotFound($"Không tìm thấy chu kỳ với ID = {runId}");

            var rows = await db.Set<DeviceQuality>().AsNoTracking()
                .Where(x => x.Run.GuidId == runId)
                .OrderBy(x => x.Status == DeviceQualityStatus.Ok).ThenBy(x => x.Device.Hostname)
                .Select(x => new { x.Device.GuidId, x.Device.Hostname, x.LogCount, x.UnkRate, x.Status })
                .ToListAsync();
            return rows.Select(x => new DeviceQualityDto(x.GuidId, x.Hostname, x.LogCount, x.UnkRate, x.Status.ToString())).ToList();
        }

        private async Task<RunDto?> GetRunAsync(Guid id)
        {
            var r = await db.Set<InferenceRun>().AsNoTracking()
                .Where(x => x.GuidId == id)
                .Select(x => new
                {
                    x.GuidId, x.WindowStartUtc, x.WindowEndUtc, x.StartedAtUtc, x.FinishedAtUtc, x.Status, x.Error,
                    ModelName = x.ModelVersion.Name,
                    Count = x.Predictions.Count(),
                    Alerts = x.Predictions.Count(p => p.IsAlert)
                })
                .FirstOrDefaultAsync();
            return r == null ? null : new RunDto(r.GuidId, r.WindowStartUtc, r.WindowEndUtc, r.StartedAtUtc,
                r.FinishedAtUtc, r.Status.ToString(), r.Error, r.ModelName, r.Count, r.Alerts);
        }

        private static DateTime ToUtc(DateTime d) => d.Kind switch
        {
            DateTimeKind.Utc => d,
            DateTimeKind.Local => d.ToUniversalTime(),
            _ => DateTime.SpecifyKind(d, DateTimeKind.Utc)
        };
    }
}
