using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var assignments = new List<Assignment>
{
    new(1, "Bai tap REST API",
        "Xay dung API quan ly bai tap va luot nop.",
        new DateOnly(2026, 3, 15),
        true,
        10,
        [
            new Submission("SV001", "received"),
            new Submission("SV002", "graded")
        ]),
    new(2, "Bai tap SignalR",
        "Xay dung phan dung trang thai nop bai.",
        new DateOnly(2026, 3, 20),
        true,
        10,
        [new Submission("SV001", "processing")]),
    new(3, "Bai tap GraphQL",
        "Xay dung API cho phep may khach chon truong.",
        new DateOnly(2026, 3, 25),
        false,
        10,
        [])
};

var executor = new SimpleGraphqlExecutor(assignments);

app.MapGet("/", () => Results.Ok(new
{
    service = "SubmissionGraphqlApi",
    graphqlEndpoint = "/graphql"
}));

app.MapGet("/api/assignments", () => Results.Ok(assignments));

app.MapPost("/graphql", (GraphqlRequest request) =>
{
    var response = executor.Execute(request.Query);
    return response.HasErrors
        ? Results.BadRequest(response)
        : Results.Ok(response);
});

app.Run();

record Assignment(
    int Id,
    string Title,
    string Description,
    DateOnly DueDate,
    bool IsOpen,
    int MaxPoints,
    List<Submission> Submissions);

record Submission(string StudentCode, string Status);

record GraphqlRequest(string Query);
