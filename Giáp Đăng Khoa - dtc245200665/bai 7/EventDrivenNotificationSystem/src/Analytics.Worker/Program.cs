using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = hostName, ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic, durable: true, autoDelete: false);
await channel.QueueDeclareAsync(MessagingNames.AnalyticsQueue, durable: true, exclusive: false, autoDelete: false, arguments: null);
await channel.QueueBindAsync(MessagingNames.AnalyticsQueue, MessagingNames.SubmissionEventsExchange, MessagingNames.SubmissionReceivedRoutingKey);
await channel.QueueBindAsync(MessagingNames.AnalyticsQueue, MessagingNames.SubmissionEventsExchange, MessagingNames.SubmissionGradedRoutingKey);

var receivedCount = 0;
var gradedCount = 0;
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    if (eventArgs.RoutingKey == MessagingNames.SubmissionReceivedRoutingKey)
    {
        var evt = JsonSerializer.Deserialize<SubmissionReceivedEvent>(json);
        if (evt is null)
        {
            await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        receivedCount++;
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] submission.received {json}");
    }
    else if (eventArgs.RoutingKey == MessagingNames.SubmissionGradedRoutingKey)
    {
        var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
        if (evt is null)
        {
            await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        gradedCount++;
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] submission.graded {json}");
    }

    Console.WriteLine($"{StudentInfo.Tag} Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");
    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(MessagingNames.AnalyticsQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe submission.received + submission.graded");
await Task.Delay(Timeout.InfiniteTimeSpan);
