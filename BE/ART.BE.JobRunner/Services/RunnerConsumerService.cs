using ART.BE.BL.JobContext.Enums;
using ART.BE.IL.RabbitMQ;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;

namespace ART.BE.JobRunner.Services
{
    public class RunnerConsumerService(
        IConnection conn,
        JobRunner runner,
        HostAgent host,
        ILogger<RunnerConsumerService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken st)
        {
            // ---- Channel cancel: queue riêng mỗi runner, nhận broadcast ----
            await using var cancelCh = await conn.CreateChannelAsync(cancellationToken: st);
            var q = await cancelCh.QueueDeclareAsync(cancellationToken: st);
            await cancelCh.QueueBindAsync(
                q.QueueName, 
                MqNames.ControlExchange, 
                 routingKey:"", 
                cancellationToken: st);
            var cancelConsumer = new AsyncEventingBasicConsumer(cancelCh);
            cancelConsumer.ReceivedAsync += (_, ea) =>
            {
                try
                {
                    var msg = JsonSerializer.Deserialize<CancelJobMessage>(ea.Body.Span);
                    if (msg is not null) runner.Cancel(msg.RunId);
                }
                catch (Exception ex) { logger.LogWarning(ex, "Cancel message lỗi"); }
                return Task.CompletedTask;
            };
            await cancelCh.BasicConsumeAsync(q.QueueName, autoAck: true, cancelConsumer, st);

            // ---- Channel start: prefetch 1, đợi có slot rồi mới claim + ack ----
            await using var startCh = await conn.CreateChannelAsync(cancellationToken: st);
            await startCh.BasicQosAsync(0, 1, false, st);
            var startConsumer = new AsyncEventingBasicConsumer(startCh);
            startConsumer.ReceivedAsync += async (_, ea) =>
            {
                try
                {
                    var msg = JsonSerializer.Deserialize<StartJobMessage>(ea.Body.Span)!;
                    await runner.StartAsync(msg.RunId, st);        
                    await startCh.BasicAckAsync(ea.DeliveryTag, false, st);
                }
                catch (OperationCanceledException)
                {
                    // Đang dừng/tắt host: trả message về queue cho runner khác (để unacked sẽ làm kẹt prefetch khi bật lại)
                    try { await startCh.BasicNackAsync(ea.DeliveryTag, false, requeue: true, CancellationToken.None); }
                    catch { /* channel đang đóng: broker tự giao lại */ }
                }
                catch (JsonException ex)
                {
                    logger.LogError(ex, "Message start sai định dạng, bỏ");
                    await startCh.BasicNackAsync(ea.DeliveryTag, false, requeue: false, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Lỗi hạ tầng khi nhận start, thử lại sau");
                    try { await Task.Delay(2000, st); } catch (OperationCanceledException) { return; }
                    await startCh.BasicNackAsync(ea.DeliveryTag, false, requeue: true, CancellationToken.None);
                }
            };
            // ---- Đăng ký host, rồi cứ 5 giây: gửi nhịp tim + làm theo trạng thái Admin đặt (Bật/Tắt host) ----
            await host.RegisterAsync(st);
            string? startTag = await startCh.BasicConsumeAsync(MqNames.ExecuteQueue, autoAck: false, startConsumer, st);
            var paused = false;
            logger.LogInformation("Runner sẵn sàng nhận job");

            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
                while (await timer.WaitForNextTickAsync(st))
                {
                    JobRunnerHostStatus? desired;
                    try { desired = await host.HeartbeatAsync(st); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { logger.LogWarning(ex, "Gửi nhịp tim lỗi"); continue; }

                    if (desired == null)
                    {
                        // dòng host bị xóa: đăng ký lại
                        try { await host.RegisterAsync(st); }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex) { logger.LogWarning(ex, "Đăng ký lại host lỗi"); }
                        continue;
                    }

                    var wantPause = desired == JobRunnerHostStatus.Disabled;
                    if (wantPause && !paused)
                    {
                        logger.LogInformation("Host bị tắt: ngừng nhận job và hủy run đang chạy");
                        paused = true;
                        if (startTag != null)
                        {
                            try { await startCh.BasicCancelAsync(startTag, cancellationToken: CancellationToken.None); }
                            catch (Exception ex) { logger.LogWarning(ex, "Ngừng consumer start lỗi"); }
                            startTag = null;
                        }
                        await runner.StopAsync(TimeSpan.FromSeconds(60));
                    }
                    else if (!wantPause && paused)
                    {
                        logger.LogInformation("Host được bật lại: tiếp tục nhận job");
                        runner.Resume();
                        startTag = await startCh.BasicConsumeAsync(MqNames.ExecuteQueue, autoAck: false, startConsumer, st);
                        paused = false;
                    }
                }
            }
            catch (OperationCanceledException) { }

            // ---- Dừng êm: ngừng nhận job mới, hủy run đang chạy và chờ chúng ghi kết quả ----
            logger.LogInformation("Runner nhận lệnh dừng");
            if (startTag != null)
            {
                try { await startCh.BasicCancelAsync(startTag); }
                catch (Exception ex) { logger.LogWarning(ex, "Ngừng consumer start lỗi"); }
            }

            await runner.StopAsync(TimeSpan.FromSeconds(60));
            await host.MarkStoppedAsync();
            logger.LogInformation("Runner đã dừng");
        }
    }
}
