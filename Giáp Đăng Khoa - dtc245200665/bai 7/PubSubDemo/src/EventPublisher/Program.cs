using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var mode = args.Length > 0 ? args[0] : "all";
var count = args.Length > 1 && int.TryParse(args[1], out var n) ? n : 1;
var factory = new ConnectionFactory { HostName = hostName, ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}" };

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false, arguments: null);

string NextId() => $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";

switch (mode)
{
    case "all":
        foreach (var key in RoutingKeys.All)
            await PublishAsync(key, NextId(), $"Su kien {key}", "1.0");
        break;
    case "dup":
        var duplicateId = NextId();
        await PublishAsync(RoutingKeys.OrderPaid, duplicateId, "Thanh toan don hang (lan 1)", "1.0");
        await PublishAsync(RoutingKeys.OrderPaid, duplicateId, "Thanh toan don hang (lan 2 - TRUNG)", "1.0");
        break;
    case "v2":
        await PublishV2Async(RoutingKeys.OrderCreated, NextId());
        break;
    default:
        for (var i = 0; i < count; i++)
            await PublishAsync(mode, NextId(), $"Su kien {mode} #{i + 1}", "1.0");
        break;
}

Console.WriteLine($"{StudentInfo.Tag} Xong. Publisher khong biet ai da nhan - do la viec cua exchange.");

async Task PublishAsync(string routingKey, string eventId, string message, string version)
{
    var evt = new DemoEvent(eventId, routingKey, message, version, DateTimeOffset.UtcNow);
    await SendAsync(routingKey, evt.EventId, evt.EventType, JsonSerializer.Serialize(evt));
}

async Task PublishV2Async(string routingKey, string eventId)
{
    var evt = new { EventId = eventId, EventType = routingKey, Message = "Don hang moi (phien ban 2.0, co Priority)", Version = "2.0", Timestamp = DateTimeOffset.UtcNow, Priority = "High" };
    await SendAsync(routingKey, eventId, routingKey, JsonSerializer.Serialize(evt));
}

async Task SendAsync(string routingKey, string eventId, string eventType, string json)
{
    var body = Encoding.UTF8.GetBytes(json);
    var properties = new BasicProperties { ContentType = "application/json", MessageId = eventId, Type = eventType, Persistent = true };
    await channel.BasicPublishAsync(EventNames.Exchange, routingKey, mandatory: false, basicProperties: properties, body: body);
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da phat {eventId} key={routingKey} ({body.Length} byte)");
}
