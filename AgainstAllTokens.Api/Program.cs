using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
var llamaServerBaseUrl = builder.Configuration["LlamaServer:BaseUrl"] ?? "http://127.0.0.1:8080";
builder.Services.AddHttpClient("llama", client =>
{
    client.BaseAddress = new Uri(llamaServerBaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromMinutes(10);
});
var app = builder.Build();
app.UseExceptionHandler();
app.MapDefaultEndpoints();

app.MapGet("/api/health", async (IHttpClientFactory factory, CancellationToken cancellationToken) =>
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeout.CancelAfter(TimeSpan.FromSeconds(3));
    try
    {
        using var response = await factory.CreateClient("llama").GetAsync("health", timeout.Token);
        return response.IsSuccessStatusCode
            ? Results.Ok(new { api = "healthy", llamaServer = "healthy" })
            : Results.Json(new { api = "healthy", llamaServer = "unavailable" }, statusCode: 503);
    }
    catch (HttpRequestException)
    {
        return Results.Json(new { api = "healthy", llamaServer = "unavailable" }, statusCode: 503);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Json(new { api = "healthy", llamaServer = "unavailable" }, statusCode: 503);
    }
});

app.MapPost("/api/generate", async (GenerateRequest request, IHttpClientFactory factory, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Prompt) || !double.IsFinite(request.Temperature) ||
        request.Temperature is < 0 or > 2 || request.MaxTokens is < 1 or > 1024 ||
        request.TopLogprobs is < 1 or > 20)
    {
        return Results.Problem(statusCode: 400, title: "Invalid generation request",
            detail: "Provide a prompt and values within the displayed control ranges.");
    }

    var messages = new List<object>();
    if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        messages.Add(new { role = "system", content = request.SystemPrompt });
    messages.Add(new { role = "user", content = request.Prompt });

    try
    {
        using var response = await factory.CreateClient("llama").PostAsJsonAsync("v1/chat/completions",
            new { messages, temperature = request.Temperature, max_tokens = request.MaxTokens,
                stream = false, logprobs = true, top_logprobs = request.TopLogprobs }, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return Results.Problem(statusCode: response.StatusCode == HttpStatusCode.ServiceUnavailable ? 503 : 502,
                title: "llama-server request failed",
                detail: $"The server at {llamaServerBaseUrl.TrimEnd('/')} returned HTTP {(int)response.StatusCode}. Confirm the URL and that llama-server supports the requested endpoint.");

        var completion = await response.Content.ReadFromJsonAsync<Completion>(cancellationToken);
        var choice = completion?.Choices?.FirstOrDefault();
        if (choice?.Message?.Content is null || choice.Logprobs?.Content is null || completion?.Model is null ||
            choice.Logprobs.Content.Any(token => token is null || !ValidToken(token) || token.TopLogprobs is null ||
                token.TopLogprobs.Any(alt => alt is null || !ValidAlternative(alt))))
            return Results.Problem(statusCode: 502, title: "Unsupported llama-server response",
                detail: "The response did not contain valid token log probabilities. Check server and model support.");

        return Results.Ok(new GenerateResponse(choice.Message.Content, completion.Model,
            choice.Logprobs.Content.Select(token => new OutputToken(token!.Token!, token.Logprob!.Value, Math.Exp(token.Logprob.Value),
                token.TopLogprobs!.Select(alt => new OutputAlternative(alt!.Token!, alt.Logprob!.Value, Math.Exp(alt.Logprob.Value))).ToArray())).ToArray()));
    }
    catch (HttpRequestException)
    {
        return Results.Problem(statusCode: 503, title: "llama-server unavailable",
            detail: $"Could not connect to llama-server at {llamaServerBaseUrl.TrimEnd('/')}. Confirm that it is running and that LlamaServer:BaseUrl is correct.");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Problem(statusCode: 503, title: "llama-server timed out",
            detail: $"The request to llama-server at {llamaServerBaseUrl.TrimEnd('/')} timed out. Confirm that the server is responsive.");
    }
    catch (JsonException)
    {
        return Results.Problem(statusCode: 502, title: "Invalid llama-server response", detail: "The server returned invalid JSON.");
    }
});

app.Run();

static bool ValidAlternative(Alternative alternative) =>
    alternative.Token is not null && alternative.Logprob is double value && double.IsFinite(value) && value <= 0;
static bool ValidToken(LlamaToken token) =>
    token.Token is not null && token.Logprob is double value && double.IsFinite(value) && value <= 0;

public record GenerateRequest(string? SystemPrompt, string? Prompt, double Temperature, int MaxTokens, int TopLogprobs);
public record GenerateResponse(string FullText, string Model, OutputToken[] Tokens);
public record OutputToken(string Token, double Logprob, double Probability, OutputAlternative[] Alternatives);
public record OutputAlternative(string Token, double Logprob, double Probability);
public record Completion(string? Model, Choice[]? Choices);
public record Choice(Message? Message, Logprobs? Logprobs);
public record Message(string? Content);
public record Logprobs(LlamaToken?[]? Content);
public record LlamaToken(string? Token, double? Logprob, [property: JsonPropertyName("top_logprobs")] Alternative?[]? TopLogprobs);
public record Alternative(string? Token, double? Logprob);
public partial class Program;
