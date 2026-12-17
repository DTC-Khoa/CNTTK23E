using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    IConfiguration configuration,
    ILogger<QueueWorker> logger) : BackgroundService
{
    private readonly string _name = configuration["Worker:Name"] ?? "W1";
    private readonly int _delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
    private readonly ushort _prefetchCount = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);

    private int _done;
    private int _nacks;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: _prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawJson = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task;

            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(rawJson);
            }
            catch (JsonException)
            {
                task = null;
            }

            // Truong hop 3: Thong diep khong hop le -> NACK requeue = false
            if (task is null || string.IsNullOrWhiteSpace(task.TaskId) || string.IsNullOrWhiteSpace(task.TaskName))
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning("[{W}] Thong diep hong, tu choi (nack, requeue=false): {Payload}", _name, rawJson);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            // Truong hop 2: Loi tam thoi -> NACK requeue = true de tra lai hang doi
            if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning("[{W}] {Id} loi tam thoi -> nack, requeue=true (tra lai hang doi)", _name, task.TaskId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                return;
            }

            // Truong hop 1: Xu ly thanh cong -> lam viec xong moi ACK
            var redeliveryTag = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
            var delay = task.Priority >= 3 ? 1 : _delaySeconds;
            logger.LogInformation(
                "[{W}] Nhan {Id}: {Name} (uu tien {P}){Redelivery} -> dang xu ly {Delay}s...",
                _name, task.TaskId, task.TaskName, task.Priority, redeliveryTag, delay);

            await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);

            var totalDone = Interlocked.Increment(ref _done);
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            logger.LogInformation("[{W}] Xong {Id} -> ack. Tong da xu ly: {Done}", _name, task.TaskId, totalDone);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "[{W}] Dang lang nghe '{Queue}' (prefetch={Prefetch}, delay={Delay}s). Nhan Ctrl+C de dung.",
            _name, QueueNames.TaskQueue, _prefetchCount, _delaySeconds);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("[{W}] Dung worker: {Done} viec xong, {Nack} lan nack", _name, _done, _nacks);
        }
    }
}
