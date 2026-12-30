using System.Collections.Concurrent;
using Shared;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8080");
builder.Services.AddHealthChecks();
var app = builder.Build();

var jobs = new ConcurrentDictionary<string, Job>(StringComparer.Ordinal);
var faults = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
var startedAt = DateTimeOffset.UtcNow;

app.MapHealthChecks("/health");
app.MapGet("/api/config", () => Results.Ok(new { service = "BackendWorker", studentId = StudentInfo.Id }));
app.MapGet("/api/status", () => Results.Ok(new { service = "BackendWorker", status = "running", startedAt }));
app.MapGet("/api/work", () => Results.Ok(new { service = "BackendWorker", result = "worker is reachable", studentId = StudentInfo.Id }));
app.MapGet("/api/tasks", () => Results.Ok(jobs.Values.OrderBy(x => x.CreatedAt)));

app.MapPost("/api/jobs", async (HttpContext context, JobRequest request, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        return Results.BadRequest(new { error = "name is required" });

    if (faults.TryGetValue("jobs", out var fault))
    {
        if (fault == "fail") return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (fault == "slow") await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
        if (fault == "lose-reply")
        {
            var lostKey = context.Request.Headers["Idempotency-Key"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
            jobs.GetOrAdd(lostKey, _ => new Job(lostKey, request.Name.Trim(), DateTimeOffset.UtcNow));
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    var key = context.Request.Headers["Idempotency-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key))
        return Results.BadRequest(new { error = "Idempotency-Key header is required" });

    var created = new Job(key, request.Name.Trim(), DateTimeOffset.UtcNow);
    var existing = jobs.GetOrAdd(key, created);
    return existing == created
        ? Results.Created($"/api/tasks/{key}", existing)
        : Results.Ok(existing);
});

app.MapPost("/admin/fault", (FaultRequest request) =>
{
    if (request.Mode is not ("normal" or "fail" or "slow" or "lose-reply"))
        return Results.BadRequest(new { error = "mode must be normal, fail, slow, or lose-reply" });
    if (request.Mode == "normal") faults.TryRemove("jobs", out _);
    else faults["jobs"] = request.Mode;
    return Results.Ok(new { mode = request.Mode });
});

app.Lifetime.ApplicationStopping.Register(() => app.Logger.LogInformation("BackendWorker stopping gracefully"));
app.Run();

record JobRequest(string Name);
record FaultRequest(string Mode);
record Job(string Id, string Name, DateTimeOffset CreatedAt);
