using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

namespace Submission.Api.Services;

public sealed class RabbitMqPublisher(
    IConfiguration configuration,
    ILogger<RabbitMqPublisher> logger) : IAsyncDisposable
{
    private readonly string _hostName = configuration["RabbitMq:HostName"]
        ?? configuration["RabbitMQ:HostName"]
        ?? "localhost";

    private readonly SemaphoreSlim _connLock = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connLock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = _hostName,
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
            };

            _connection = await factory.CreateConnectionAsync("Submission.Api", ct);
            return _connection;
        }
        finally
        {
            _connLock.Release();
        }
    }

    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        try
        {
            var connection = await GetConnectionAsync(ct);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

            await channel.QueueDeclareAsync(
                queue: MessagingNames.GradingQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: ct);

            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
            var props = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = job.SubmissionId.ToString(),
                Persistent = true
            };

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: MessagingNames.GradingQueue,
                mandatory: false,
                basicProperties: props,
                body: body,
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Khong the gui submission {SubmissionId} toi RabbitMQ tai {HostName}", job.SubmissionId, _hostName);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
        _connLock.Dispose();
    }
}
