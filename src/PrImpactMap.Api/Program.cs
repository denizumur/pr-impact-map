using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("Relate", client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:7474/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();

app.MapGet("/", () => "PR Impact Map API");

app.MapPost("/impact", async (
    ImpactRequest request,
    IHttpClientFactory clientFactory,
    IConfiguration configuration,
    CancellationToken cancellationToken) =>
{
    if (request.ChangedFiles is not { Length: > 0 } ||
        request.ChangedFiles.Any(string.IsNullOrWhiteSpace))
    {
        return Results.BadRequest(new
        {
            error = "Provide at least one non-empty file path in changedFiles."
        });
    }

    var credentialFile = configuration["Relate:CredentialFile"];
    if (string.IsNullOrWhiteSpace(credentialFile) || !File.Exists(credentialFile))
    {
        return Results.Problem("Relate credential file is unavailable.", statusCode: 503);
    }

    var changedFiles = request.ChangedFiles
        .Distinct(StringComparer.Ordinal)
        .ToArray();

    const string statement = """
        UNWIND $changedFiles AS changedFile
        OPTIONAL MATCH (f:File {path: changedFile})
        OPTIONAL MATCH (f)-[:BELONGS_TO]->(changed:Service)
        WITH changedFile, f, changed, changed.name AS sourceService
        OPTIONAL MATCH chain = (affected:Service)-[:DEPENDS_ON*0..2]->(changed)
        OPTIONAL MATCH (affected)-[:TESTED_BY]->(t:Test)
        RETURN DISTINCT changedFile AS file, f.path AS matchedFile,
                        sourceService, affected.name AS service,
                        length(chain) AS hops, t.name AS test,
                        [serviceNode IN nodes(chain) | serviceNode.name] AS dependencyPath
        ORDER BY file, hops, service, test, dependencyPath
        """;

    try
    {
        var credential = (await File.ReadAllTextAsync(
            credentialFile, cancellationToken)).Trim();

        var json = JsonSerializer.Serialize(new
        {
            statement,
            parameters = new { changedFiles }
        });

        using var message = new HttpRequestMessage(HttpMethod.Post, "db/neo4j/query/v2");
        message.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credential)));
        message.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var client = clientFactory.CreateClient("Relate");
        using var response = await client.SendAsync(message, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);

            app.Logger.LogWarning(
                "Relate returned HTTP {StatusCode}: {ErrorBody}",
                (int)response.StatusCode,
                errorBody);

            return Results.Problem(
                $"Relate returned HTTP {(int)response.StatusCode}.", statusCode: 502);
        }

        var result = await response.Content.ReadFromJsonAsync<RelateResponse>(
            cancellationToken: cancellationToken);

        if (result?.Data?.Values is not { } rows)
        {
            return Results.Problem("Relate returned no result data.", statusCode: 502);
        }

        var matchedFiles = rows
            .Where(row => row[1].ValueKind == JsonValueKind.String)
            .Select(row => row[1].GetString()!)
            .ToHashSet(StringComparer.Ordinal);

        var unmatchedFiles = changedFiles
            .Where(file => !matchedFiles.Contains(file))
            .ToArray();

        var impacts = rows
            .Where(row =>
                row[1].ValueKind == JsonValueKind.String &&
                row[2].ValueKind == JsonValueKind.String &&
                row[5].ValueKind == JsonValueKind.String)
            .Select(row => new
            {
                file = row[0].GetString(),
                service = row[3].GetString(),
                hops = row[4].GetInt32(),
                test = row[5].GetString(),
                dependencyPath = row[6].EnumerateArray()
                    .Select(node => node.GetString())
                    .ToArray()
            })
            .ToArray();

        return Results.Ok(new { impacts, unmatchedFiles });
    }
    catch (HttpRequestException)
    {
        return Results.Problem("Could not connect to Relate.", statusCode: 503);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Problem("Relate did not respond in time.", statusCode: 503);
    }
    catch (JsonException exception)
    {
        app.Logger.LogWarning(exception, "Relate returned invalid JSON.");
        return Results.Problem("Relate returned invalid JSON.", statusCode: 502);
    }
});

app.Run();

record ImpactRequest(string[]? ChangedFiles);
record RelateResponse(RelateData? Data);
record RelateData(JsonElement[][]? Values);