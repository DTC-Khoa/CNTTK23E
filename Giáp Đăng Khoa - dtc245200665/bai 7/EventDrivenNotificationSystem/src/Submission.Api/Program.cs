using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = rabbitHost, ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true, exclusive: false, autoDelete: false, arguments: null);
await channel.ExchangeDeclareAsync(MessagingNames.SubmissionEventsExchange, ExchangeType.Topic, durable: true, autoDelete: false);

var statuses = new Dictionary<int, SubmissionStatusResponse>();
var nextSubmissionId = StudentInfo.FirstSubmissionId - 1;
var app = builder.Build();
app.Urls.Add("http://localhost:5200");

app.MapGet("/", () => Results.Ok(new { service = "Submission.Api", student = StudentInfo.Mssv, status = "running" }));
app.MapPost("/api/submissions", async (SubmitAssignmentRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "StudentId and AnswerText are required." });

    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    var job = new GradingJobMessage(submissionId, request.AssignmentId, request.StudentId, request.AnswerText);
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
    var properties = new BasicProperties { ContentType = "application/json", MessageId = submissionId.ToString(), Type = nameof(GradingJobMessage), Persistent = true };
    await channel.BasicPublishAsync("", MessagingNames.GradingQueue, mandatory: true, basicProperties: properties, body: body);

    var receivedEvent = new SubmissionReceivedEvent(submissionId, request.AssignmentId, request.StudentId, DateTimeOffset.UtcNow);
    var eventBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receivedEvent));
    var eventProperties = new BasicProperties { ContentType = "application/json", MessageId = submissionId.ToString(), Type = nameof(SubmissionReceivedEvent), Persistent = true };
    await channel.BasicPublishAsync(MessagingNames.SubmissionEventsExchange, MessagingNames.SubmissionReceivedRoutingKey, mandatory: false, basicProperties: eventProperties, body: eventBody);

    var status = new SubmissionStatusResponse(submissionId, "Processing");
    lock (statuses) statuses[submissionId] = status;
    var accepted = new SubmissionAcceptedResponse(submissionId, status.Status, $"/api/submissions/{submissionId}");
    return Results.Accepted(accepted.StatusUrl, accepted);
});
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId) =>
{
    lock (statuses)
        return statuses.TryGetValue(submissionId, out var status) ? Results.Ok(status) : Results.NotFound();
});

Console.WriteLine($"{StudentInfo.Tag} Submission.Api dang chay tren cong 5200.");
await app.RunAsync();

