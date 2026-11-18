using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.InferenceContext.Services;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.Inference
{
    /// <summary>
    /// Nguồn = các cửa sổ lịch sử (WindowEndUtc &lt; mốc nguồn), cách nhau 5 phút. Cửa sổ nguồn được chọn theo
    /// vị trí của thời điểm hiện tại trong vòng lặp, nên không cần lưu trạng thái và chạy lại cùng nhịp không ghi trùng.
    /// </summary>
    public sealed class DemoReplayService(AppDbContext db, InferenceOptions opt) : IDemoReplayService
    {
        private static readonly TimeSpan Step = TimeSpan.FromMinutes(5);
        private static readonly DateTime DefaultSourceBefore = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public async Task<(int Inserted, DateTime WindowEndUtc)> ReplayOnceAsync(
            DateTime? nowUtc, DateTime? sourceBeforeUtc, Action<string>? log, CancellationToken ct)
        {
            log ??= _ => { };
            var before = sourceBeforeUtc ?? DefaultSourceBefore;
            var now = nowUtc ?? DateTime.UtcNow;
            var tau = new DateTime(now.Ticks - now.Ticks % Step.Ticks, DateTimeKind.Utc);

            var set = db.Set<LogWindow>();
            var min = await set.Where(w => w.WindowEndUtc < before).MinAsync(w => (DateTime?)w.WindowEndUtc, ct);
            var max = await set.Where(w => w.WindowEndUtc < before).MaxAsync(w => (DateTime?)w.WindowEndUtc, ct);
            if (min is null || max is null)
                throw new InvalidOperationException("Không có dữ liệu nguồn để phát lại (cần cửa sổ log lịch sử trong CSDL)");

            var slots = (long)((max.Value - min.Value).Ticks / Step.Ticks) + 1;
            var k = (tau.Ticks / Step.Ticks) % slots;
            var srcEnd = min.Value.AddTicks(k * Step.Ticks);

            var sources = await set.AsNoTracking().Where(w => w.WindowEndUtc == srcEnd)
                .Select(w => new { w.DeviceId, w.Tokens, w.Label }).ToListAsync(ct);

            var existing = await set.Where(w => w.WindowEndUtc == tau).Select(w => w.DeviceId).ToListAsync(ct);
            var have = existing.ToHashSet();

            var start = tau.AddMinutes(-opt.WindowMinutes);
            var now2 = DateTime.UtcNow;
            var inserted = 0;
            foreach (var s in sources)
            {
                if (have.Contains(s.DeviceId)) continue;
                db.Add(new LogWindow
                {
                    GuidId = Guid.NewGuid(),
                    CreatedAt = now2, LastModifiedAt = now2, CreatedBy = "replay", LastModifiedBy = "replay",
                    DeviceId = s.DeviceId,
                    WindowStartUtc = start,
                    WindowEndUtc = tau,
                    Tokens = s.Tokens,
                    TokenCount = s.Tokens.Length,
                    Label = s.Label
                });
                inserted++;
            }
            await db.SaveChangesAsync(ct);

            var pos = sources.Count(s => s.Label == true);
            log($"Phát lại cửa sổ nguồn {srcEnd:O} -> {tau:O}: ghi {inserted}/{sources.Count} thiết bị, {pos} thiết bị có nhãn sự cố");
            return (inserted, tau);
        }
    }
}
