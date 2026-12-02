using System.Net.Http.Json;
using System.Text.Json;

var baseAddress = args.Length > 0
    ? args[0]
    : "http://localhost:5000";

using var http = new HttpClient
{
    BaseAddress = new Uri(baseAddress)
};

var compactQuery = """
query {
  assignments {
    id
    title
    isOpen
  }
}
""";

var dashboardQuery = """
query {
  assignments {
    id
    title
    dueDate
    maxPoints
    submissionCount
  }
}
""";

var invalidQuery = """
query {
  assignments {
    id
    score
  }
}
""";

await SendGraphqlQueryAsync(http,
    "Truy van gon cho danh sach bai tap", compactQuery);
await SendGraphqlQueryAsync(http,
    "Truy van cho bang dieu khien giang vien", dashboardQuery);
await SendGraphqlQueryAsync(http,
    "Truy van loi - truong khong ho tro", invalidQuery);

await CompareResponseSizesAsync(http);

static async Task SendGraphqlQueryAsync(
    HttpClient http,
    string title,
    string query)
{
    Console.WriteLine();
    Console.WriteLine(title);
    Console.WriteLine(new string('-', 50));

    try
    {
        var response = await http.PostAsJsonAsync(
            "/graphql",
            new GraphqlRequest(query));

        var body = await response.Content
            .ReadFromJsonAsync<GraphqlResponse>();

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine(
                $"Loi {(int)response.StatusCode}: " +
                string.Join("; ", body?.Errors ?? []));
            return;
        }

        Console.WriteLine(JsonSerializer.Serialize(
            body?.Data,
            new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Loi mang: {ex.Message}");
    }
}

static async Task CompareResponseSizesAsync(HttpClient http)
{
    Console.WriteLine();
    Console.WriteLine("So sanh kich thuoc phan hoi");
    Console.WriteLine(new string('-', 50));

    var restResponse = await http.GetAsync("/api/assignments");
    var restBytes = await restResponse.Content.ReadAsByteArrayAsync();

    var graphqlResponse = await http.PostAsJsonAsync(
        "/graphql",
        new GraphqlRequest("""
query {
  assignments {
    id
    title
    isOpen
  }
}
"""));
    var graphqlBytes = await graphqlResponse.Content.ReadAsByteArrayAsync();

    Console.WriteLine(
        $"REST /api/assignments: {restBytes.Length} byte");
    Console.WriteLine(
        $"GraphQL /graphql: {graphqlBytes.Length} byte");

    if (restBytes.Length > 0)
    {
        var reduction = 100.0 *
            (restBytes.Length - graphqlBytes.Length) /
            restBytes.Length;
        Console.WriteLine(
            $"GraphQL nho hon {reduction:F1}%");
    }
}

record GraphqlRequest(string Query);

sealed record GraphqlResponse(
    JsonElement? Data,
    string[]? Errors);
