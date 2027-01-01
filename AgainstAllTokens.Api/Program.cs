using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HostFiltering;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
// Development otherwise turns unreadable request bodies into HTTP 500.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
// A website can point its own name at this computer, and the browser would then let it call the API.
builder.Services.Configure<HostFilteringOptions>(options =>
    options.AllowedHosts = ["localhost", "*.localhost", "127.0.0.1", "[::1]"]);
var llamaServerBaseUrl = LlamaServerAddress.Normalize(builder.Configuration["LlamaServer:BaseUrl"] ?? LlamaServerAddress.Default);
builder.Services.AddHttpClient("llama", client =>
{
    client.BaseAddress = new Uri(llamaServerBaseUrl + "/");
    client.Timeout = TimeSpan.FromMinutes(10);
})
// A redirect could send the prompt to another computer.
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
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
        {
            var upstreamMessage = await ReadUpstreamErrorAsync(response, cancellationToken);
            return Results.Problem(statusCode: response.StatusCode == HttpStatusCode.ServiceUnavailable ? 503 : 502,
                title: "llama-server request failed",
                detail: $"The server at {llamaServerBaseUrl} returned HTTP {(int)response.StatusCode}" + (upstreamMessage is null
                    ? ". Confirm the URL and that llama-server supports the requested endpoint."
                    : $": {upstreamMessage}"));
        }

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        var completion = await JsonSerializer.DeserializeAsync<Completion>(body, JsonSerializerOptions.Web, cancellationToken);
        var choice = completion?.Choices?.FirstOrDefault();
        if (choice?.Message?.Content is null || choice.Logprobs?.Content is null || completion?.Model is null ||
            choice.Logprobs.Content.Any(token => token is null || !ValidToken(token) || token.TopLogprobs is null ||
                token.TopLogprobs.Any(alt => alt is null || !ValidAlternative(alt))))
            return Results.Problem(statusCode: 502, title: "Unsupported llama-server response",
                detail: "The response did not contain valid token log probabilities. Check server and model support.");

        return Results.Ok(new GenerateResponse(choice.Message.Content, ModelName(completion.Model), choice.FinishReason,
            ToOutputTokens(choice.Logprobs.Content!, choice.Message.ReasoningContent, choice.Message.Content)));
    }
    catch (HttpRequestException)
    {
        return Results.Problem(statusCode: 503, title: "llama-server unavailable",
            detail: $"Could not connect to llama-server at {llamaServerBaseUrl}. Confirm that it is running and that LlamaServer:BaseUrl is correct.");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return Results.Problem(statusCode: 503, title: "llama-server timed out",
            detail: $"The request to llama-server at {llamaServerBaseUrl} timed out. Confirm that the server is responsive.");
    }
    catch (JsonException)
    {
        return Results.Problem(statusCode: 502, title: "Invalid llama-server response", detail: "The server returned invalid JSON.");
    }
});

app.Run();

// llama-server reports the model file's full path unless it was given an alias. Paths may come from Windows or
// Linux. Other names, such as "organization/model", are kept whole.
static string ModelName(string model) =>
    model.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase) ? model[(model.LastIndexOfAny(['/', '\\']) + 1)..] : model;

static async Task<string?> ReadUpstreamErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
{
    const int maxLength = 300;
    try
    {
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("error", out var error))
            return null;
        if (error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message))
            error = message;
        if (error.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(error.GetString()))
            return null;
        var text = error.GetString()!.Trim();
        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }
    catch (JsonException)
    {
        return null;
    }
}

static OutputToken[] ToOutputTokens(LlamaToken?[] tokens, string? reasoningText, string answer)
{
    // One decoder spans all tokens, so a character split across tokens appears on the token that completes it.
    var decoder = Encoding.UTF8.GetDecoder();
    var texts = tokens.Select(token =>
    {
        if (ToBytes(token!.Bytes) is not { } bytes)
        {
            decoder.Reset();
            return token.Token!;
        }
        var chars = new char[Encoding.UTF8.GetMaxCharCount(bytes.Length)];
        return new string(chars, 0, decoder.GetChars(bytes, chars, flush: false));
    }).ToArray();

    var generated = string.Concat(texts);
    var answerStart = FindAnswerStart(generated, reasoningText, answer);
    var position = 0;
    return tokens.Select((token, index) =>
    {
        position += texts[index].Length;
        // A token without text can hold the first bytes of the answer's first character, so it belongs with the next text.
        var reasoning = position < answerStart || (position == answerStart &&
            (texts[index].Length > 0 || answerStart == generated.Length));
        return new OutputToken(texts[index], token!.Logprob!.Value, Math.Exp(token.Logprob.Value),
            PartialBytes(token.Bytes, texts[index]), reasoning,
            token.TopLogprobs!.Select(alt =>
            {
                var text = AlternativeText(alt!);
                return new OutputAlternative(text, alt!.Logprob!.Value, Math.Exp(alt.Logprob.Value), PartialBytes(alt.Bytes, text));
            }).ToArray());
    }).ToArray();
}

// llama-server returns reasoning separately from the answer, but lists the tokens of both together.
// Returns -1 when there is no reasoning to mark.
static int FindAnswerStart(string generated, string? reasoning, string answer)
{
    if (string.IsNullOrWhiteSpace(reasoning)) return -1;
    if (string.IsNullOrWhiteSpace(answer)) return generated.Length;
    return generated.LastIndexOf(answer.Trim(), StringComparison.Ordinal);
}

static string AlternativeText(Alternative alternative)
{
    if (ToBytes(alternative.Bytes) is not { } bytes) return alternative.Token!;
    try
    {
        return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
    }
    catch (DecoderFallbackException)
    {
        return "";
    }
}

static byte[]? ToBytes(int[]? values) =>
    values is null || values.Any(value => value is < 0 or > 255) ? null : values.Select(value => (byte)value).ToArray();

// Raw bytes are only worth returning when the text does not already represent them.
static int[]? PartialBytes(int[]? values, string text) =>
    ToBytes(values) is { } bytes && !bytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(text)) ? values : null;

static bool ValidAlternative(Alternative alternative) =>
    alternative.Token is not null && alternative.Logprob is double value && double.IsFinite(value) && value <= 0;
static bool ValidToken(LlamaToken token) =>
    token.Token is not null && token.Logprob is double value && double.IsFinite(value) && value <= 0;

public record GenerateRequest(string? SystemPrompt, string? Prompt, double Temperature, int MaxTokens, int TopLogprobs);
public record GenerateResponse(string FullText, string Model, string? FinishReason, OutputToken[] Tokens);
public record OutputToken(string Token, double Logprob, double Probability, int[]? Bytes, bool Reasoning, OutputAlternative[] Alternatives);
public record OutputAlternative(string Token, double Logprob, double Probability, int[]? Bytes);
public record Completion(string? Model, Choice[]? Choices);
public record Choice(Message? Message, Logprobs? Logprobs, [property: JsonPropertyName("finish_reason")] string? FinishReason);
public record Message(string? Content, [property: JsonPropertyName("reasoning_content")] string? ReasoningContent);
public record Logprobs(LlamaToken?[]? Content);
public record LlamaToken(string? Token, double? Logprob, int[]? Bytes, [property: JsonPropertyName("top_logprobs")] Alternative?[]? TopLogprobs);
public record Alternative(string? Token, double? Logprob, int[]? Bytes);
public partial class Program;
