using ART.BE.BL.JobContext.Live;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StackExchange.Redis;
using System.Text.Json;

namespace ART.BE.App.Hubs
{
    /// Hub chỉ để trình duyệt kết nối và nhận sự kiện: "RunStatus" (đổi trạng thái), "RunLive" (message/chỉ số).
    /// Không có hàm client gọi lên; mọi dữ liệu do RunEventForwarder đẩy xuống.
    [Authorize]
    public class JobHub : Hub
    {
    }

    /// Nghe Redis Pub/Sub rồi đẩy xuống mọi trình duyệt đang kết nối hub.
    public class RunEventForwarder(
        IConnectionMultiplexer redis,
        IHubContext<JobHub> hub,
        ILogger<RunEventForwarder> logger) : BackgroundService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        protected override async Task ExecuteAsync(CancellationToken stop)
        {
            // Vòng lặp thử lại: Redis chưa sẵn sàng lúc khởi động thì không được làm sập cả ứng dụng
            ChannelMessageQueue? liveQ = null, statusQ = null;
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    var sub = redis.GetSubscriber();
                    liveQ = await sub.SubscribeAsync(RedisChannel.Literal(RunLiveKeys.LiveChannel));
                    statusQ = await sub.SubscribeAsync(RedisChannel.Literal(RunLiveKeys.StatusChannel));
                    liveQ.OnMessage(m => ForwardAsync<RunLiveState>(m, "RunLive", stop));
                    statusQ.OnMessage(m => ForwardAsync<RunStatusEvent>(m, "RunStatus", stop));
                    logger.LogInformation("Đã subscribe Redis {A}, {B}", RunLiveKeys.LiveChannel, RunLiveKeys.StatusChannel);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Subscribe Redis lỗi, thử lại sau 5 giây");
                    try { await Task.Delay(5000, stop); } catch (OperationCanceledException) { return; }
                }
            }

            try { await Task.Delay(Timeout.Infinite, stop); }
            catch (OperationCanceledException) { }
            finally
            {
                if (liveQ is not null) await liveQ.UnsubscribeAsync();
                if (statusQ is not null) await statusQ.UnsubscribeAsync();
            }
        }

        private async Task ForwardAsync<T>(ChannelMessage m, string method, CancellationToken ct)
        {
            try
            {
                var payload = JsonSerializer.Deserialize<T>(m.Message.ToString(), Json);
                if (payload is null) return;
                await hub.Clients.All.SendAsync(method, payload, ct);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Chuyển tiếp {Method} xuống SignalR lỗi", method);
            }
        }
    }
}

namespace ART.BE.App.Hubs
{
    /// Hub của dashboard giám sát: client nhận sự kiện "RunCompleted"/"RunFailed" khi một chu kỳ suy luận kết thúc.
    [Authorize]
    public class MonitorHub : Hub
    {
    }

    /// Nghe kênh Redis của kết quả suy luận (do JobRunner/App phát) rồi đẩy xuống mọi dashboard đang kết nối.
    public class MonitorEventForwarder(
        IConnectionMultiplexer redis,
        IHubContext<MonitorHub> hub,
        ILogger<MonitorEventForwarder> logger) : BackgroundService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        protected override async Task ExecuteAsync(CancellationToken stop)
        {
            ChannelMessageQueue? q = null;
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    q = await redis.GetSubscriber().SubscribeAsync(RedisChannel.Literal(ART.BE.IL.Inference.MonitorKeys.Channel));
                    q.OnMessage(async m =>
                    {
                        try
                        {
                            var ev = JsonSerializer.Deserialize<ART.BE.IL.Inference.MonitorEvent>(m.Message.ToString(), Json);
                            if (ev is not null) await hub.Clients.All.SendAsync(ev.Type, ev, stop);
                        }
                        catch (OperationCanceledException) { }
                        catch (Exception ex) { logger.LogWarning(ex, "Chuyển tiếp sự kiện giám sát xuống SignalR lỗi"); }
                    });
                    logger.LogInformation("Đã subscribe Redis {C}", ART.BE.IL.Inference.MonitorKeys.Channel);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Subscribe Redis lỗi, thử lại sau 5 giây");
                    try { await Task.Delay(5000, stop); } catch (OperationCanceledException) { return; }
                }
            }

            try { await Task.Delay(Timeout.Infinite, stop); }
            catch (OperationCanceledException) { }
            finally { if (q is not null) await q.UnsubscribeAsync(); }
        }
    }
}
