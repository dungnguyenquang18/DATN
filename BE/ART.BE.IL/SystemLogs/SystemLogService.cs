using ART.BE.IL.BackgroundJob;
using ART.BE.Shared.Exceptions;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ART.BE.IL.SystemLogs
{
    public sealed record LogSource(string Id, string Name, string Kind, bool Remote);
    public sealed record LogFileInfo(string Name, long Size, DateTime ModifiedUtc);
    public sealed record LogEntry(string Time, string Level, string Source, string Message, string Raw);
    public sealed record LocateResult(string File, long Offset, string FocusKey, string? Note);
    public sealed record LogPage(List<LogEntry> Entries, long StartOffset, long NextOffset, long Length, bool HasMore);

    /// <summary>
    /// Đọc và quản lý log hệ thống từ ba nguồn: "app" (logs/app-*.log của App), "audit" (logs/audit-*.log)
    /// và "runner:{tên}" (log của runner đã được đẩy lên MinIO, thư mục system-logs/{tên}/).
    /// Tên nguồn và tên file được kiểm tra bằng regex nghiêm ngặt: client không chọn được đường dẫn tùy ý.
    /// </summary>
    public sealed class SystemLogService
    {
        private static readonly Regex FileNameRx = new(@"^(app|audit)-\d{8}(_\d{1,3})?\.log$", RegexOptions.Compiled);
        private static readonly Regex RunnerRx = new(@"^[A-Za-z0-9_.\-]{1,100}$", RegexOptions.Compiled);
        private static readonly Regex AppHeaderRx = new(@"^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}) \[([A-Z]{3})\] \[([^\]]*)\] (.*)$", RegexOptions.Compiled);
        private static readonly Regex AppHeaderStartRx = new(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} \[", RegexOptions.Compiled);

        private const int Chunk = 256 * 1024;
        private const int MaxScan = 8 * 1024 * 1024;
        private const int MaxAfterBytes = 256 * 1024;

        // ---------------- nguồn ----------------
        private readonly record struct Src(string Kind, string? Runner);

        private static Src Parse(string id)
        {
            if (id == "app") return new Src("app", null);
            if (id == "audit") return new Src("audit", null);
            if (id.StartsWith("runner:", StringComparison.Ordinal))
            {
                var name = id["runner:".Length..];
                if (RunnerRx.IsMatch(name)) return new Src("runner", name);
            }
            throw CustomException.BadRequest("Nguồn log không hợp lệ");
        }

        private static string Prefix(Src s) => s.Kind == "audit" ? "audit-" : "app-";

        private static string LocalDir(Src s) => s.Kind == "audit" ? LogDirs.Audit : LogDirs.App;

        private static string CheckFile(Src s, string file)
        {
            if (file == null || !FileNameRx.IsMatch(file) || !file.StartsWith(Prefix(s), StringComparison.Ordinal))
                throw CustomException.BadRequest("Tên file log không hợp lệ");
            return file;
        }

        public async Task<List<LogSource>> GetSourcesAsync()
        {
            var list = new List<LogSource>
            {
                new("app", "App (máy chủ web)", "app", false),
                new("audit", "Nhật ký thao tác", "audit", false)
            };
            if (S3LogStorage.Enabled)
            {
                try
                {
                    foreach (var r in await S3LogStorage.ListSystemSourcesAsync())
                        if (RunnerRx.IsMatch(r)) list.Add(new($"runner:{r}", $"Runner {r}", "runner", true));
                }
                catch { /* MinIO tạm thời không truy cập được: vẫn hiện hai nguồn cục bộ */ }
            }
            return list;
        }

        // ---------------- danh sách file ----------------
        public async Task<List<LogFileInfo>> ListFilesAsync(string sourceId)
        {
            var s = Parse(sourceId);
            if (s.Kind == "runner")
            {
                if (!S3LogStorage.Enabled) return [];
                return (await S3LogStorage.ListSystemFilesAsync(s.Runner!))
                    .Where(o => FileNameRx.IsMatch(o.Name))
                    .Select(o => new LogFileInfo(o.Name, o.Size, o.LastModifiedUtc))
                    .OrderByDescending(f => f.Name).ToList();
            }

            var dir = LocalDir(s);
            if (!Directory.Exists(dir)) return [];
            return Directory.EnumerateFiles(dir, Prefix(s) + "*.log")
                .Select(f => new FileInfo(f)).Where(f => FileNameRx.IsMatch(f.Name))
                .Select(f => new LogFileInfo(f.Name, f.Length, f.LastWriteTimeUtc))
                .OrderByDescending(f => f.Name).ToList();
        }

        // ---------------- đọc thô theo byte ----------------
        private interface IRaw
        {
            long Length { get; }
            Task<byte[]> ReadAsync(long start, int count, CancellationToken ct);
        }

        private sealed class LocalRaw(string path, long length) : IRaw
        {
            public long Length { get; } = length;
            public async Task<byte[]> ReadAsync(long start, int count, CancellationToken ct)
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                fs.Seek(start, SeekOrigin.Begin);
                var buf = new byte[count];
                var read = 0;
                while (read < count)
                {
                    var n = await fs.ReadAsync(buf.AsMemory(read, count - read), ct);
                    if (n == 0) break;
                    read += n;
                }
                return read == count ? buf : buf[..read];
            }
        }

        private sealed class RemoteRaw(string sub, long length) : IRaw
        {
            public long Length { get; } = length;
            public Task<byte[]> ReadAsync(long start, int count, CancellationToken ct) => S3LogStorage.ReadSystemRangeAsync(sub, start, count, ct);
        }

        private async Task<IRaw> OpenRawAsync(Src s, string file, CancellationToken ct)
        {
            CheckFile(s, file);
            if (s.Kind == "runner")
            {
                if (!S3LogStorage.Enabled) throw CustomException.NotFound("Chưa cấu hình MinIO");
                var sub = $"{s.Runner}/{file}";
                var size = await S3LogStorage.GetSystemSizeAsync(sub, ct) ?? throw CustomException.NotFound("Không tìm thấy file log");
                return new RemoteRaw(sub, size);
            }

            var path = Path.Combine(LocalDir(s), file);
            if (!File.Exists(path)) throw CustomException.NotFound("Không tìm thấy file log");
            return new LocalRaw(path, new FileInfo(path).Length);
        }

        // ---------------- đọc log ----------------
        /// <summary>
        /// before: đọc ngược một trang các bản ghi nằm trước offset này (null = từ cuối file).
        /// after: đọc xuôi các bản ghi mới ghi thêm sau offset này (dùng cho chế độ theo dõi trực tiếp).
        /// level: danh sách mức cách nhau bằng dấu phẩy (INF,WRN,ERR); q: từ khóa tìm trong bản ghi.
        /// </summary>
        public async Task<LogPage> ReadAsync(string sourceId, string file, string? level, string? q,
            long? before, long? after, int take, CancellationToken ct)
        {
            var s = Parse(sourceId);
            var raw = await OpenRawAsync(s, file, ct);
            var audit = s.Kind == "audit";
            var levels = string.IsNullOrWhiteSpace(level)
                ? null
                : level.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.ToUpperInvariant()).ToHashSet();
            q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
            take = Math.Clamp(take, 1, 1000);

            bool Keep(LogEntry e) =>
                (levels == null || levels.Contains(e.Level)) &&
                (q == null || e.Raw.Contains(q, StringComparison.OrdinalIgnoreCase));

            // ----- đọc xuôi (theo dõi trực tiếp) -----
            if (after != null)
            {
                var from = Math.Clamp(after.Value, 0, raw.Length);
                var count = (int)Math.Min(MaxAfterBytes, raw.Length - from);
                if (count <= 0) return new LogPage([], from, from, raw.Length, from > 0);

                var bytes = await raw.ReadAsync(from, count, ct);
                var lastNl = Array.LastIndexOf(bytes, (byte)'\n');
                if (lastNl < 0) return new LogPage([], from, from, raw.Length, from > 0);   // dòng chưa ghi xong

                var text = Encoding.UTF8.GetString(bytes, 0, lastNl + 1);
                var entries = Group(text.Split('\n').SkipLast(1).ToList(), audit).Where(Keep).ToList();
                return new LogPage(entries, from, from + lastNl + 1, raw.Length, from > 0);
            }

            // ----- đọc ngược theo trang -----
            var end = Math.Clamp(before ?? raw.Length, 0, raw.Length);
            var pos = end;
            var bodyStart = end;                         // offset đầu của vùng đã xử lý
            byte[] deferred = [];                        // phần đầu dòng dở của vùng trước, thuộc về cuối vùng hiện tại
            var acc = new List<LogEntry>();
            long scanned = 0;

            while (pos > 0 && acc.Count < take && scanned < MaxScan)
            {
                var start = Math.Max(0, pos - Chunk);
                var chunk = await raw.ReadAsync(start, (int)(pos - start), ct);
                scanned += chunk.Length;

                var data = new byte[chunk.Length + deferred.Length];
                Buffer.BlockCopy(chunk, 0, data, 0, chunk.Length);
                Buffer.BlockCopy(deferred, 0, data, chunk.Length, deferred.Length);

                // Dòng đầu tiên có thể bắt đầu trước vùng đọc: hoãn sang vòng sau
                var headLen = 0;
                if (start > 0)
                {
                    var nl = Array.IndexOf(data, (byte)'\n');
                    headLen = nl < 0 ? data.Length : nl + 1;
                }

                var text = Encoding.UTF8.GetString(data, headLen, data.Length - headLen);
                var lines = text.Split('\n').ToList();
                if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);

                // Các dòng nối tiếp (stack trace) ở đầu vùng thuộc về bản ghi nằm trước: hoãn luôn
                var skip = 0;
                if (start > 0)
                    while (skip < lines.Count && !IsHeader(lines[skip], audit)) skip++;
                var skipBytes = 0;
                for (var i = 0; i < skip; i++) skipBytes += Encoding.UTF8.GetByteCount(lines[i]) + 1;

                skipBytes = Math.Min(skipBytes, data.Length - headLen);
                var body = lines.Skip(skip).ToList();
                acc.InsertRange(0, Group(body, audit).Where(Keep));

                deferred = new byte[headLen + skipBytes];
                Buffer.BlockCopy(data, 0, deferred, 0, Math.Min(headLen, data.Length));
                if (skipBytes > 0) Buffer.BlockCopy(data, headLen, deferred, headLen, Math.Min(skipBytes, data.Length - headLen));

                bodyStart = start + headLen + skipBytes;
                if (start > 0 && deferred.Length == data.Length) bodyStart = start;   // cả vùng không có dòng hoàn chỉnh
                pos = start;
            }

            return new LogPage(acc, bodyStart, end, raw.Length, bodyStart > 0);
        }

        // ---------------- định vị theo thời điểm (liên kết từ các trang thống kê) ----------------
        private static readonly Regex AuditTimeRx = new(@"""at"":""(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2})", RegexOptions.Compiled);

        /// <summary>Khóa thời gian 19 ký tự của một dòng đầu bản ghi (app: giờ máy chủ "yyyy-MM-dd HH:mm:ss"; audit: UTC "yyyy-MM-ddTHH:mm:ss")</summary>
        private static string? TimeKeyOf(string line, bool audit)
        {
            if (audit) return AuditTimeRx.Match(line) is { Success: true } m ? m.Groups[1].Value : null;
            return AppHeaderStartRx.IsMatch(line) && line.Length >= 19 ? line[..19] : null;
        }

        private static async Task<string?> ProbeAsync(IRaw raw, long at, bool audit, CancellationToken ct)
        {
            var len = (int)Math.Min(16 * 1024, raw.Length - at);
            if (len <= 0) return null;
            var bytes = await raw.ReadAsync(at, len, ct);
            var from = 0;
            if (at > 0)
            {
                var nl = Array.IndexOf(bytes, (byte)'\n');
                if (nl < 0) return null;
                from = nl + 1;
            }
            foreach (var line in Encoding.UTF8.GetString(bytes, from, bytes.Length - from).Split('\n'))
                if (TimeKeyOf(line.TrimEnd('\r'), audit) is { } k) return k;
            return null;
        }

        /// <summary>Tìm vị trí (gần đúng) trong file nơi thời điểm key bắt đầu xuất hiện, bằng tìm kiếm nhị phân</summary>
        private static async Task<long> FindOffsetAsync(IRaw raw, string key, bool audit, CancellationToken ct)
        {
            long lo = 0, hi = raw.Length;
            while (hi - lo > 32 * 1024)
            {
                var mid = lo + (hi - lo) / 2;
                var t = await ProbeAsync(raw, mid, audit, ct);
                if (t == null) { hi = mid; continue; }
                if (string.CompareOrdinal(t, key) < 0) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>
        /// Chọn file log và vị trí đọc quanh một thời điểm (UTC). Kết quả mang tính gần đúng: lùi lại khoảng 64KB trước thời điểm đó
        /// để người xem thấy cả những dòng xảy ra ngay trước. Giờ của log app/runner là giờ máy chủ nên thời điểm được đổi sang giờ máy chủ của App.
        /// </summary>
        public async Task<LocateResult> LocateAsync(string sourceId, DateTime atUtc, CancellationToken ct)
        {
            var s = Parse(sourceId);
            var audit = s.Kind == "audit";
            // Model binding đổi "…Z" thành giờ địa phương (Kind=Local): phải đổi ngược về UTC, không chỉ gán nhãn
            atUtc = atUtc.Kind == DateTimeKind.Local ? atUtc.ToUniversalTime() : DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);
            var local = TimeZoneInfo.ConvertTimeFromUtc(atUtc, TimeZoneInfo.Local);
            var key = audit ? atUtc.ToString("yyyy-MM-dd'T'HH:mm:ss") : local.ToString("yyyy-MM-dd HH:mm:ss");
            var dateTag = (audit ? atUtc : local).ToString("yyyyMMdd");

            var all = (await ListFilesAsync(sourceId)).OrderBy(f => f.Name).ToList();
            if (all.Count == 0) throw CustomException.NotFound("Nguồn này chưa có file log nào");

            var files = all.Where(f => f.Name.Contains("-" + dateTag)).ToList();
            string? note = null;
            if (files.Count == 0)
            {
                // Không có log đúng ngày: lấy ngày gần nhất thay vì báo lỗi, và nói rõ cho người xem
                string DateOf(string n) => Regex.Match(n, @"\d{8}").Value;
                var near = all.OrderBy(f => Math.Abs(string.CompareOrdinal(DateOf(f.Name), dateTag))).ThenBy(f => f.Name).First();
                files = all.Where(f => DateOf(f.Name) == DateOf(near.Name)).ToList();
                note = $"Không có log của ngày {(audit ? atUtc : local):dd/MM/yyyy}, đang hiện file gần nhất ({near.Name}).";
            }

            var chosen = files[0].Name;
            if (files.Count > 1)
                foreach (var f in files)
                {
                    var r = await OpenRawAsync(s, f.Name, ct);
                    var first = await ProbeAsync(r, 0, audit, ct);
                    if (first != null && string.CompareOrdinal(first, key) <= 0) chosen = f.Name;
                }

            var raw = await OpenRawAsync(s, chosen, ct);
            var off = Math.Max(0, await FindOffsetAsync(raw, key, audit, ct) - 64 * 1024);
            if (off > 0)
            {
                var bytes = await raw.ReadAsync(off, (int)Math.Min(16 * 1024, raw.Length - off), ct);
                var nl = Array.IndexOf(bytes, (byte)'\n');
                off = nl < 0 ? 0 : off + nl + 1;
            }
            return new LocateResult(chosen, off, key, note);
        }

        private static bool IsHeader(string line, bool audit) =>
            audit ? line.TrimStart().StartsWith('{') : AppHeaderStartRx.IsMatch(line);

        /// <summary>Gom các dòng thành bản ghi: dòng không phải đầu bản ghi (stack trace...) nối vào bản ghi trước</summary>
        private static List<LogEntry> Group(List<string> lines, bool audit)
        {
            var result = new List<LogEntry>();
            StringBuilder? cur = null;
            void Flush()
            {
                if (cur == null) return;
                result.Add(ToEntry(cur.ToString(), audit));
                cur = null;
            }

            foreach (var l in lines)
            {
                var line = l.TrimEnd('\r');
                if (IsHeader(line, audit)) { Flush(); cur = new StringBuilder(line); }
                else if (cur == null) cur = new StringBuilder(line);
                else cur.Append('\n').Append(line);
            }
            Flush();
            return result;
        }

        private static LogEntry ToEntry(string raw, bool audit)
        {
            if (audit)
            {
                try
                {
                    using var doc = JsonDocument.Parse(raw);
                    var r = doc.RootElement;
                    string Str(string n) => r.TryGetProperty(n, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : "";
                    var status = int.TryParse(Str("status"), out var st) ? st : 0;
                    var level = status >= 500 ? "ERR" : status >= 400 ? "WRN" : "INF";
                    var who = Str("user");
                    var msg = $"{Str("method")} {Str("path")} → {status} ({Str("ms")} ms){(Str("action") is { Length: > 0 } a ? " · " + a : "")}";
                    return new LogEntry(Str("at"), level, who.Length > 0 ? who : Str("ip"), msg, raw);
                }
                catch (JsonException) { return new LogEntry("", "INF", "", raw, raw); }
            }

            var m = AppHeaderRx.Match(raw.Split('\n')[0]);
            if (!m.Success) return new LogEntry("", "INF", "", raw, raw);
            var rest = raw.Contains('\n') ? "\n" + string.Join('\n', raw.Split('\n').Skip(1)) : "";
            return new LogEntry(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value + rest, raw);
        }

        // ---------------- tải về, xóa ----------------
        public async Task<Stream> OpenDownloadAsync(string sourceId, string file, CancellationToken ct)
        {
            var s = Parse(sourceId);
            CheckFile(s, file);
            if (s.Kind == "runner")
            {
                if (!S3LogStorage.Enabled) throw CustomException.NotFound("Chưa cấu hình MinIO");
                return await S3LogStorage.OpenSystemReadAsync($"{s.Runner}/{file}", ct);
            }
            var path = Path.Combine(LocalDir(s), file);
            if (!File.Exists(path)) throw CustomException.NotFound("Không tìm thấy file log");
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }

        /// <summary>File vừa được ghi trong vòng 10 phút coi là đang dùng, không cho xóa</summary>
        private static bool IsActive(DateTime modifiedUtc) => (DateTime.UtcNow - modifiedUtc).TotalMinutes < 10;

        public async Task DeleteFileAsync(string sourceId, string file)
        {
            var s = Parse(sourceId);
            CheckFile(s, file);
            if (s.Kind == "runner")
            {
                var info = (await ListFilesAsync(sourceId)).FirstOrDefault(f => f.Name == file)
                    ?? throw CustomException.NotFound("Không tìm thấy file log");
                if (IsActive(info.ModifiedUtc)) throw CustomException.BadRequest("File đang được runner ghi, chưa thể xóa");
                await S3LogStorage.DeleteSystemAsync([$"{s.Runner}/{file}"]);
                return;
            }

            var path = Path.Combine(LocalDir(s), file);
            if (!File.Exists(path)) throw CustomException.NotFound("Không tìm thấy file log");
            if (IsActive(File.GetLastWriteTimeUtc(path))) throw CustomException.BadRequest("File đang được ghi, chưa thể xóa");
            File.Delete(path);
        }

        /// <summary>Xóa các file của một nguồn cũ hơn N ngày. Trả về số file đã xóa.</summary>
        public async Task<int> DeleteOlderAsync(string sourceId, DateTime beforeUtc)
        {
            // Model binding đổi "…Z" thành giờ địa phương: đổi ngược về UTC
            var cutoff = beforeUtc.Kind == DateTimeKind.Local ? beforeUtc.ToUniversalTime() : DateTime.SpecifyKind(beforeUtc, DateTimeKind.Utc);
            if (cutoff > DateTime.UtcNow) throw CustomException.BadRequest("Chỉ được dọn log đến ngày hôm nay trở về trước");
            var s = Parse(sourceId);
            var old = (await ListFilesAsync(sourceId)).Where(f => f.ModifiedUtc < cutoff && !IsActive(f.ModifiedUtc)).ToList();
            if (old.Count == 0) return 0;

            if (s.Kind == "runner")
            {
                await S3LogStorage.DeleteSystemAsync(old.Select(f => $"{s.Runner}/{f.Name}"));
                return old.Count;
            }

            var n = 0;
            foreach (var f in old)
            {
                try { File.Delete(Path.Combine(LocalDir(s), f.Name)); n++; } catch { }
            }
            return n;
        }

        // ---------------- thống kê dung lượng ----------------
        public async Task<object> GetStatsAsync()
        {
            var sources = new List<object>();
            foreach (var src in await GetSourcesAsync())
            {
                var files = await ListFilesAsync(src.Id);
                sources.Add(new { id = src.Id, name = src.Name, files = files.Count, bytes = files.Sum(f => f.Size),
                    oldestUtc = files.Count > 0 ? files.Min(f => f.ModifiedUtc) : (DateTime?)null });
            }

            long localBytes = 0, localCount = 0;
            try
            {
                if (Directory.Exists(JobLogStore.Root))
                    foreach (var f in Directory.EnumerateFiles(JobLogStore.Root, "*.log", SearchOption.AllDirectories))
                    {
                        localBytes += new FileInfo(f).Length;
                        if (++localCount >= 100000) break;
                    }
            }
            catch { }

            object? remote = null;
            if (S3LogStorage.Enabled)
            {
                try
                {
                    var u = await S3LogStorage.GetJobLogUsageAsync();
                    remote = new { bytes = u.Bytes, files = u.Count, partial = u.Partial, bucket = S3LogStorage.Bucket };
                }
                catch (Exception ex) { remote = new { error = ex.Message }; }
            }

            return new
            {
                sources,
                jobLogsLocal = new { bytes = localBytes, files = localCount, path = JobLogStore.Root },
                jobLogsRemote = remote,
                minioEnabled = S3LogStorage.Enabled
            };
        }
    }
}
