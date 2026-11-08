using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using System.Net;

namespace ART.BE.IL.BackgroundJob
{
    /// <summary>
    /// Lưu log run lên kho object tương thích S3 (MinIO/silo/...). Chỉ bật khi đặt MINIO_ENDPOINT.
    /// Runner đẩy file log lên khi run kết thúc; App đọc log đã xong từ đây (log đang chạy vẫn đọc từ file của runner,
    /// vì object store không ghi nối tiếp được). Khóa object = [JOB_LOG_PREFIX/]yyyyMMdd/run-{id}.log.
    ///
    /// Biến môi trường:
    ///   MINIO_ENDPOINT    host:port (vd hoangcn.com:9099), có thể kèm http:// hoặc https://
    ///   MINIO_USE_SSL     true/false (mặc định false; bỏ qua nếu endpoint đã có http(s)://)
    ///   MINIO_ACCESS_KEY, MINIO_SECRET_KEY  (nếu thiếu thì thử MINIO_ROOT_USER, MINIO_ROOT_PASSWORD)
    ///   MINIO_BUCKET      tên bucket (mặc định "job-logs"), tự tạo nếu chưa có
    ///   JOB_LOG_PREFIX    tiền tố trong bucket (tùy chọn), cho phép nhiều app dùng chung một bucket
    ///   JOB_LOG_KEEP_LOCAL  true để giữ file cục bộ sau khi đã upload (mặc định xóa)
    /// </summary>
    public static class S3LogStorage
    {
        private static readonly Lazy<AmazonS3Client?> ClientLazy = new(CreateClient);
        private static volatile bool _bucketReady;

        public static bool Enabled => ClientLazy.Value is not null;
        public static string Bucket { get; } = Env("MINIO_BUCKET") ?? "job-logs";
        public static bool KeepLocal { get; } = string.Equals(Env("JOB_LOG_KEEP_LOCAL"), "true", StringComparison.OrdinalIgnoreCase);

        private static string Prefix
        {
            get
            {
                var p = (Env("JOB_LOG_PREFIX") ?? "").Trim().Trim('/');
                return p.Length == 0 ? "" : p + "/";
            }
        }

        private static string? Env(string name)
        {
            var v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        private static AmazonS3Client? CreateClient()
        {
            var endpoint = Env("MINIO_ENDPOINT");
            if (endpoint is null) return null;

            var access = Env("MINIO_ACCESS_KEY") ?? Env("MINIO_ROOT_USER");
            var secret = Env("MINIO_SECRET_KEY") ?? Env("MINIO_ROOT_PASSWORD");
            if (access is null || secret is null) return null;

            var url = endpoint.Contains("://")
                ? endpoint
                : $"{(string.Equals(Env("MINIO_USE_SSL"), "true", StringComparison.OrdinalIgnoreCase) ? "https" : "http")}://{endpoint}";

            var config = new AmazonS3Config
            {
                ServiceURL = url,
                ForcePathStyle = true,                // MinIO dùng dạng path: host/bucket/key
                AuthenticationRegion = "us-east-1",
            };
            // Bản SDK mới tự thêm checksum CRC32 vào mọi request; một số kho S3 tự dựng không hỗ trợ.
            // Đặt qua reflection để vẫn biên dịch được với bản SDK cũ chưa có hai thuộc tính này.
            SetEnumIfExists(config, "RequestChecksumCalculation", "WHEN_REQUIRED");
            SetEnumIfExists(config, "ResponseChecksumValidation", "WHEN_REQUIRED");

            return new AmazonS3Client(new BasicAWSCredentials(access, secret), config);
        }

        private static void SetEnumIfExists(object target, string property, string value)
        {
            var prop = target.GetType().GetProperty(property);
            if (prop is null || !prop.PropertyType.IsEnum) return;
            if (Enum.TryParse(prop.PropertyType, value, ignoreCase: true, out var parsed))
                prop.SetValue(target, parsed);
        }

        private static string KeyOf(string relativePath)
        {
            // Dùng lại bộ chặn path traversal của JobLogStore
            if (JobLogStore.ResolveFullPath(relativePath) is null)
                throw new InvalidOperationException("Đường dẫn log không hợp lệ");
            return Prefix + relativePath.Replace('\\', '/').TrimStart('/');
        }

        private static async Task EnsureBucketAsync(AmazonS3Client client, CancellationToken ct)
        {
            if (_bucketReady) return;
            if (!await AmazonS3Util.DoesS3BucketExistV2Async(client, Bucket))
            {
                try { await client.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, ct); }
                // Một số kho S3 báo "chưa có" khi kiểm tra nhưng bucket đã tồn tại: coi như đã sẵn sàng
                catch (AmazonS3Exception ex) when (ex.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists") { }
            }
            _bucketReady = true;
        }

        /// <summary>Đẩy file log cục bộ lên bucket</summary>
        public static async Task UploadAsync(string relativePath, string localFile, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            await EnsureBucketAsync(client, ct);
            await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = Bucket,
                Key = KeyOf(relativePath),
                FilePath = localFile,
                ContentType = "text/plain; charset=utf-8"
            }, ct);
        }

        /// <summary>Xóa các object log (theo đường dẫn tương đối), theo lô tối đa 1000</summary>
        public static async Task DeleteAsync(IEnumerable<string> relativePaths, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            var keys = relativePaths.Select(KeyOf).Distinct().ToList();
            foreach (var chunk in keys.Chunk(1000))
            {
                await client.DeleteObjectsAsync(new DeleteObjectsRequest
                {
                    BucketName = Bucket,
                    Objects = chunk.Select(k => new KeyVersion { Key = k }).ToList(),
                    Quiet = true
                }, ct);
            }
        }

        /// <summary>Đọc log đã upload (cùng cách đọc theo byte offset như file cục bộ). Exists=false nếu chưa có object.</summary>
        public static async Task<JobLogStore.ReadResult> ReadAsync(
            string relativePath, long offset, int maxBytes = JobLogStore.DEFAULT_MAX_BYTES, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            var key = KeyOf(relativePath);

            long size;
            try
            {
                var meta = await client.GetObjectMetadataAsync(Bucket, key, ct);
                size = meta.ContentLength;
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return new JobLogStore.ReadResult(false, "", 0, 0, false);
            }

            return await JobLogStore.ReadCoreAsync(size, async (start, count, token) =>
            {
                using var res = await client.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = Bucket,
                    Key = key,
                    ByteRange = new ByteRange(start, start + count - 1)
                }, token);
                using var ms = new MemoryStream(count);
                await res.ResponseStream.CopyToAsync(ms, token);
                return ms.ToArray();
            }, offset, maxBytes, ct);
        }

        // ================= Log hệ thống (App/Runner) =================
        // Khóa object: [JOB_LOG_PREFIX/]system-logs/{nguồn}/{tên file}. Người gọi phải tự kiểm tra tên nguồn và tên file.

        public const string SystemRoot = "system-logs/";
        private static string SysKey(string sub) => Prefix + SystemRoot + sub.TrimStart('/');

        public sealed record ObjectInfo(string Name, long Size, DateTime LastModifiedUtc);

        public static async Task PutSystemFileAsync(string sub, string localFile, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            await EnsureBucketAsync(client, ct);
            await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = Bucket,
                Key = SysKey(sub),
                FilePath = localFile,
                ContentType = "text/plain; charset=utf-8"
            }, ct);
        }

        /// <summary>Các nguồn (thư mục con trực tiếp của system-logs/), ví dụ tên các runner đã đẩy log</summary>
        public static async Task<List<string>> ListSystemSourcesAsync(CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            var root = Prefix + SystemRoot;
            var result = new List<string>();
            string? token = null;
            do
            {
                var res = await client.ListObjectsV2Async(new ListObjectsV2Request
                {
                    BucketName = Bucket, Prefix = root, Delimiter = "/", ContinuationToken = token
                }, ct);
                result.AddRange(res.CommonPrefixes.Select(p => p[root.Length..].TrimEnd('/')));
                token = res.IsTruncated ? res.NextContinuationToken : null;
            } while (token != null);
            return result.Where(x => x.Length > 0).OrderBy(x => x).ToList();
        }

        /// <summary>Các file trong một nguồn (Name = tên file, không gồm tiền tố)</summary>
        public static async Task<List<ObjectInfo>> ListSystemFilesAsync(string source, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            var prefix = SysKey(source.TrimEnd('/') + "/");
            var result = new List<ObjectInfo>();
            string? token = null;
            do
            {
                var res = await client.ListObjectsV2Async(new ListObjectsV2Request
                {
                    BucketName = Bucket, Prefix = prefix, ContinuationToken = token
                }, ct);
                result.AddRange(res.S3Objects.Select(o => new ObjectInfo(o.Key[prefix.Length..], o.Size, o.LastModified.ToUniversalTime())));
                token = res.IsTruncated ? res.NextContinuationToken : null;
            } while (token != null);
            return result;
        }

        public static async Task<long?> GetSystemSizeAsync(string sub, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            try { return (await client.GetObjectMetadataAsync(Bucket, SysKey(sub), ct)).ContentLength; }
            catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound) { return null; }
        }

        public static async Task<byte[]> ReadSystemRangeAsync(string sub, long start, int count, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            using var res = await client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = Bucket, Key = SysKey(sub), ByteRange = new ByteRange(start, start + count - 1)
            }, ct);
            using var ms = new MemoryStream(count);
            await res.ResponseStream.CopyToAsync(ms, ct);
            return ms.ToArray();
        }

        /// <summary>Mở luồng đọc nguyên object (để tải về). Người gọi tự đóng luồng.</summary>
        public static async Task<Stream> OpenSystemReadAsync(string sub, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            var res = await client.GetObjectAsync(new GetObjectRequest { BucketName = Bucket, Key = SysKey(sub) }, ct);
            return new ResponseOwningStream(res);
        }

        public static async Task DeleteSystemAsync(IEnumerable<string> subs, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            foreach (var chunk in subs.Select(SysKey).Distinct().Chunk(1000))
                await client.DeleteObjectsAsync(new DeleteObjectsRequest
                {
                    BucketName = Bucket, Objects = chunk.Select(k => new KeyVersion { Key = k }).ToList(), Quiet = true
                }, ct);
        }

        /// <summary>Tổng dung lượng log job trong bucket (bỏ qua system-logs/). Dừng ở maxObjects để không quét quá lâu.</summary>
        public static async Task<(long Bytes, long Count, bool Partial)> GetJobLogUsageAsync(int maxObjects = 50000, CancellationToken ct = default)
        {
            var client = ClientLazy.Value ?? throw new InvalidOperationException("Chưa cấu hình MinIO/S3");
            var sys = Prefix + SystemRoot;
            long bytes = 0, count = 0;
            string? token = null;
            do
            {
                var res = await client.ListObjectsV2Async(new ListObjectsV2Request
                {
                    BucketName = Bucket, Prefix = Prefix.Length == 0 ? null : Prefix, ContinuationToken = token
                }, ct);
                foreach (var o in res.S3Objects.Where(o => !o.Key.StartsWith(sys, StringComparison.Ordinal)))
                {
                    bytes += o.Size;
                    count++;
                }
                if (count >= maxObjects) return (bytes, count, true);
                token = res.IsTruncated ? res.NextContinuationToken : null;
            } while (token != null);
            return (bytes, count, false);
        }

        /// <summary>Luồng bọc kết quả GetObject để đóng cùng lúc (giải phóng kết nối HTTP)</summary>
        private sealed class ResponseOwningStream(GetObjectResponse response) : Stream
        {
            private readonly Stream _inner = response.ResponseStream;
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => response.ContentLength;
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => _inner.ReadAsync(buffer, ct);
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            protected override void Dispose(bool disposing)
            {
                if (disposing) response.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
