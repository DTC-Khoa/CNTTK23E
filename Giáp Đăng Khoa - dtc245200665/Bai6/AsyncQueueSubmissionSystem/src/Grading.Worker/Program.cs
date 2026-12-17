using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var workerRole = Environment.GetEnvironmentVariable("WORKER_ROLE") ?? "Grading";
var queueName = Environment.GetEnvironmentVariable("GRADING_QUEUE") ?? MessagingNames.GradingQueue;
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var d) && d > 0 ? d : 2;
var prefetchCount = ushort.TryParse(Environment.GetEnvironmentVariable("PREFETCH_COUNT"), out var p) && p > 0 ? p : (ushort)1;

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: prefetchCount, global: false);

var totalDone = 0;
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    var rawJson = Encoding.UTF8.GetString(ea.Body.Span);
    GradingJobMessage? job = null;

    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(rawJson);
        if (job is null || string.IsNullOrWhiteSpace(job.StudentId) || string.IsNullOrWhiteSpace(job.AnswerText))
        {
            Console.WriteLine($"[{workerName}] Thong diep rong/thieu du lieu -> nack requeue=false");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        if (workerRole.Equals("Notification", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"[Notification] Ghi nhat ky: submission {job.SubmissionId} cua {job.StudentId} (priority={job.Priority})");
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            return;
        }

        var redeliveredText = ea.Redelivered ? " GIAO LAI," : string.Empty;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Nhan #{job.SubmissionId} (priority={job.Priority}),{redeliveredText} cham {delaySeconds}s...");

        var score = Grade(job.AnswerText);
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds));

        var count = Interlocked.Increment(ref totalDone);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority} (tong {count})");

        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"[{workerName}] JSON khong hop le -> nack requeue=false: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] LOI xu ly submission {job?.SubmissionId}: {ex.GetType().Name} - {ex.Message} (chua ACK -> Unacked)");
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[{workerName}] ({workerRole}) dang lang nghe hang doi '{queueName}' tai {hostName} (prefetch={prefetchCount}, delay={delaySeconds}s).");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{workerName}] Da dung. Tong da xu ly: {totalDone}");
}

static int Grade(string answerText)
{
    var len = answerText.Trim().Length;
    if (len >= 80) return 10;
    if (len >= 40) return 8;
    if (len >= 12) return 6;
    return 3;
}
