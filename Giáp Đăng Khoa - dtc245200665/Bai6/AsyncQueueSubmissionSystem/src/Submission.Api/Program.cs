using EduSubmit.Contracts;
using Submission.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    status = "ok",
    queue = MessagingNames.GradingQueue
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });
    }

    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        DateTimeOffset.UtcNow,
        request.Priority);

    await publisher.PublishAsync(job, ct);

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(
        statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
{
    return store.GetStatus(submissionId) is { } status
        ? Results.Ok(new SubmissionStatusResponse(submissionId, status))
        : Results.NotFound();
});

app.Run();
