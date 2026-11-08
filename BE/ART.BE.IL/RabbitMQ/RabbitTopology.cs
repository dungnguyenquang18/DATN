using RabbitMQ.Client;

namespace ART.BE.IL.RabbitMQ
{
    public static class RabbitTopology
    {
        public static async Task DeclareAsync(IConnection conn, CancellationToken ct = default)
        {
            await using var ch = await conn.CreateChannelAsync(cancellationToken: ct);

            // Tạo queue lưu trữ các job cần thực thi, queue này sẽ được các worker subscribe để nhận job
            await ch.QueueDeclareAsync(
                MqNames.ExecuteQueue, 
                durable: true, 
                exclusive: false,
                autoDelete: false, 
                arguments: null, 
                cancellationToken: ct);

            // Tạo exchange để điều phối các lệnh điều khiển tới các worker
            await ch.ExchangeDeclareAsync(
                MqNames.ControlExchange, 
                ExchangeType.Fanout,
                durable: true, 
                cancellationToken: ct);
        }
    }
}
