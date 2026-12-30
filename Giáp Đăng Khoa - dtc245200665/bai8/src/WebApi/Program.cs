using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shared;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:5100");
builder.Services.AddHealthChecks();
builder.Services.AddHttpClient("backend", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["BackendWorker:BaseUrl"] ?? "http://127.0.0.1:8080");
    client.Timeout = TimeSpan.FromSeconds(2);
});
var app = builder.Build();
var startedAt = DateTimeOffset.UtcNow;

app.MapHealthChecks("/health");
app.MapGet("/health/ready", async (IHttpClientFactory factory, CancellationToken cancellationToken) =>
{
    try
    {
        using var response = await factory.CreateClient("backend").GetAsync("/health", cancellationToken);
        return response.IsSuccessStatusCode
            ? Results.Ok(new { status = "ready", backend = "healthy" })
            : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
    catch (HttpRequestException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});
app.MapGet("/api/status", () => Results.Ok(new { service = "WebApi", status = "running", startedAt, studentId = StudentInfo.Id }));
app.MapGet("/api/config", () => Results.Ok(new { service = "WebApi", backend = "BackendWorker", studentId = StudentInfo.Id }));
app.MapGet("/api/work", async (IHttpClientFactory factory, CancellationToken ct) => await Forward(factory, "/api/work", ct));
app.MapGet("/api/tasks", async (IHttpClientFactory factory, CancellationToken ct) => await Forward(factory, "/api/tasks", ct));
app.MapPost("/api/jobs", async (HttpContext context, IHttpClientFactory factory, JobRequest request, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Name)) return Results.BadRequest(new { error = "name is required" });
    var client = factory.CreateClient("backend");
    var key = context.Request.Headers["Idempotency-Key"].FirstOrDefault();
    key = string.IsNullOrWhiteSpace(key) ? Guid.NewGuid().ToString("N") : key;
    for (var attempt = 1; attempt <= 3; attempt++)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/jobs")
        {
            Content = JsonContent.Create(request)
        };
        message.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        try
        {
            using var response = await client.SendAsync(message, ct);
            if (IsTransient(response.StatusCode) && attempt < 3)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), ct);
                continue;
            }
            var body = await response.Content.ReadAsStringAsync(ct);
            return Results.Content(body, "application/json", statusCode: (int)response.StatusCode);
        }
        catch (HttpRequestException) when (attempt < 3)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested && attempt < 3)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), ct);
        }
    }
    return Results.Problem("BackendWorker did not respond after three attempts", statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.Lifetime.ApplicationStopping.Register(() => app.Logger.LogInformation("WebApi stopping gracefully"));
app.Run();

static bool IsTransient(HttpStatusCode statusCode) => statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)statusCode >= 500;

static async Task<IResult> Forward(IHttpClientFactory factory, string path, CancellationToken ct)
{
    try
    {
        using var response = await factory.CreateClient("backend").GetAsync(path, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return Results.Content(body, "application/json", statusCode: (int)response.StatusCode);
    }
    catch (HttpRequestException)
    {
        return Results.Problem("BackendWorker is unavailable", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!ct.IsCancellationRequested)
    {
        return Results.Problem("BackendWorker timed out", statusCode: StatusCodes.Status504GatewayTimeout);
    }
}

record JobRequest(string Name);
