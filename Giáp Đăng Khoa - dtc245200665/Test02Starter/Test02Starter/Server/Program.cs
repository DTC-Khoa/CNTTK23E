using System.Text.Json;
using BookTransfer;
using Grpc.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
var port = int.TryParse(Environment.GetEnvironmentVariable("GRPC_PORT"), out var configuredPort)
    ? configuredPort
    : 5001;

builder.WebHost.ConfigureKestrel(options =>
    options.ListenAnyIP(port, listenOptions => listenOptions.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
    Port = int.TryParse(Environment.GetEnvironmentVariable("RABBITMQ_PORT"), out var rabbitPort)
        ? rabbitPort
        : AmqpTcpEndpoint.UseDefaultPort,
    UserName = Environment.GetEnvironmentVariable("RABBITMQ_USER") ?? "guest",
    Password = Environment.GetEnvironmentVariable("RABBITMQ_PASSWORD") ?? "guest"
};

await using var rabbitConnection = await factory.CreateConnectionAsync();
builder.Services.AddSingleton<IConnection>(rabbitConnection);

var app = builder.Build();
app.MapGrpcService<BookTransferService>();
app.MapGet("/", () => "Book transfer gRPC service is running.");
await app.RunAsync();

public sealed class BookTransferService(IConnection rabbitConnection) : TransferService.TransferServiceBase
{
    private const string RoutingKey = "library.transfers";

    public override async Task<TransferBooksReply> TransferBooks(
        TransferBooksRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookTitle))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Tên sách không được để trống."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số lượng sách phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new TransferTicket(ticketId, request.BookTitle.Trim(), request.Quantity),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        await using var channel = await rabbitConnection.CreateChannelAsync(
            cancellationToken: context.CancellationToken);
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: RoutingKey,
            mandatory: false,
            basicProperties: new BasicProperties { Persistent = true },
            body: payload,
            cancellationToken: context.CancellationToken);

        return new TransferBooksReply { TicketId = ticketId };
    }

    private sealed record TransferTicket(string TicketId, string BookTitle, int Quantity);
}
