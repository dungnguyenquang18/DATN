using ART.BE.BL.DeviceContext.Entities;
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
    public sealed class PredictionQueryService(AppDbContext db) : IPredictionQueryService
    {
        private const int MaxPageSize = 200;

        public async Task<RunDto?> GetLatestRunAsync()
        {
            var id = await db.Set<InferenceRun>().AsNoTracking()
                .Where(r => r.Status == InferenceRunStatus.Done)
                .OrderByDescending(r => r.WindowEndUtc).Select(r => (Guid?)r.GuidId).FirstOrDefaultAsync();
            return id == null ? null : await GetRunAsync(id.Value);
        }

        public async Task<AlertListDto> GetAlertsAsync(Guid? runId)
        {
            var run = runId.HasValue ? await GetRunAsync(runId.Value) : await GetLatestRunAsync();
            if (run == null && runId.HasValue)
                throw CustomException.NotFound($"Không tìm thấy chu kỳ với ID = {runId}");
            if (run == null) return new AlertListDto(null, []);

            var items = await db.Set<Prediction>().AsNoTracking()
                .Where(p => p.Run.GuidId == run.Id && p.IsAlert)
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
