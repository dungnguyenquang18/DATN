using ART.BE.BL.JobContext.Services;
using RabbitMQ.Client;
using System.Text.Json;

namespace ART.BE.IL.RabbitMQ
{
    public class JobPublisher(IConnection conn) : IJobPublisher
    {
        public async Task PublishStartAsync(long runId, CancellationToken ct = default)
        {
            await using var ch = await conn.CreateChannelAsync(cancellationToken: ct);
            var body = JsonSerializer.SerializeToUtf8Bytes(new StartJobMessage(runId));
            await ch.BasicPublishAsync(
                exchange: "",
                routingKey: MqNames.ExecuteQueue,
                mandatory: false,
                basicProperties: new BasicProperties { Persistent = true },
                body: body,
                cancellationToken: ct);
        }

        public async Task<int> GetPendingStartCountAsync(CancellationToken ct = default)
        {
            await using var ch = await conn.CreateChannelAsync(cancellationToken: ct);
            var q = await ch.QueueDeclarePassiveAsync(MqNames.ExecuteQueue, ct);
            return (int)q.MessageCount;
        }

        public async Task PublishCancelAsync(long runId, CancellationToken ct = default)
        {
            await using var ch = await conn.CreateChannelAsync(cancellationToken: ct);
            var body = JsonSerializer.SerializeToUtf8Bytes(new CancelJobMessage(runId));
            await ch.BasicPublishAsync(
                exchange: MqNames.ControlExchange,
                routingKey: "",
                mandatory: false,
                basicProperties: new BasicProperties(),
                body: body,
                cancellationToken: ct);
        }
    }
}
