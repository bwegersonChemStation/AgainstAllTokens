using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgainstAllTokens.Api.Tests;

public class GenerationTests
{
    private const string DefaultBaseUrl = "http://127.0.0.1:8080";
    private static readonly object Request = new
    {
        systemPrompt = "System", prompt = "Hello", temperature = 0.7, maxTokens = 10, topLogprobs = 2
    };

    [Fact]
    public async Task Generation_forwards_settings_and_converts_probabilities()
    {
        string? upstreamBody = null;
        using var factory = CreateFactory(async request =>
        {
            Assert.Equal("/v1/chat/completions", request.RequestUri!.AbsolutePath);
            upstreamBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse("""
                {"model":"test-model","choices":[{"message":{"content":"Hello\nworld"},
                "logprobs":{"content":[{"token":"Hello\n","logprob":-0.6931471805599453,
                "top_logprobs":[{"token":"Hi","logprob":-1.3862943611198906}]}]}}]}
                """);
        });
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var requestJson = JsonDocument.Parse(upstreamBody!);
        var sent = requestJson.RootElement;
        Assert.True(sent.GetProperty("logprobs").GetBoolean());
        Assert.False(sent.GetProperty("stream").GetBoolean());
        Assert.Equal(0.7, sent.GetProperty("temperature").GetDouble());
        Assert.Equal(2, sent.GetProperty("top_logprobs").GetInt32());
        Assert.Equal(10, sent.GetProperty("max_tokens").GetInt32());
        Assert.Equal("system", sent.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("System", sent.GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.Equal("user", sent.GetProperty("messages")[1].GetProperty("role").GetString());
        Assert.Equal("Hello", sent.GetProperty("messages")[1].GetProperty("content").GetString());
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Hello\nworld", result.RootElement.GetProperty("fullText").GetString());
        Assert.Equal("test-model", result.RootElement.GetProperty("model").GetString());
        var token = result.RootElement.GetProperty("tokens")[0];
        Assert.Equal("Hello\n", token.GetProperty("token").GetString());
        Assert.Equal(-0.6931471805599453, token.GetProperty("logprob").GetDouble(), 12);
        Assert.Equal(0.5, token.GetProperty("probability").GetDouble(), 12);
        Assert.Equal(-1.3862943611198906, token.GetProperty("alternatives")[0].GetProperty("logprob").GetDouble(), 12);
        Assert.Equal(0.25, token.GetProperty("alternatives")[0].GetProperty("probability").GetDouble(), 12);
    }

    [Fact]
    public async Task Empty_system_prompt_is_omitted_from_upstream_messages()
    {
        string? upstreamBody = null;
        using var factory = CreateFactory(async request =>
        {
            upstreamBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse(ValidCompletion);
        });
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate",
            new { systemPrompt = "  ", prompt = "Hello", temperature = 0, maxTokens = 1, topLogprobs = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var sent = JsonDocument.Parse(upstreamBody!);
        var messages = sent.RootElement.GetProperty("messages");
        Assert.Equal(1, messages.GetArrayLength());
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
    }

    [Fact]
    public async Task Offline_server_yields_problem_and_unhealthy_status()
    {
        using var factory = CreateFactory(_ => throw new HttpRequestException("offline"));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains(DefaultBaseUrl, problem.RootElement.GetProperty("detail").GetString());
        Assert.Contains("Confirm", problem.RootElement.GetProperty("detail").GetString());
        using var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        using var healthResult = JsonDocument.Parse(await health.Content.ReadAsStringAsync());
        Assert.Equal("healthy", healthResult.RootElement.GetProperty("api").GetString());
        Assert.Equal("unavailable", healthResult.RootElement.GetProperty("llamaServer").GetString());
    }

    [Fact]
    public async Task Non_success_upstream_status_yields_problem_with_configured_base_url()
    {
        using var factory = CreateFactory(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var detail = problem.RootElement.GetProperty("detail").GetString();
        Assert.Contains(DefaultBaseUrl, detail);
        Assert.Contains("500", detail);
    }

    [Fact]
    public async Task Missing_logprobs_are_reported_as_upstream_error()
    {
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse(
            """{"model":"test","choices":[{"message":{"content":"hello"}}]}""")));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Null_token_entries_are_reported_as_upstream_error()
    {
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse(
            """{"model":"test","choices":[{"message":{"content":"hello"},"logprobs":{"content":[null]}}]}""")));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Healthy_server_is_reported_as_available()
    {
        using var factory = CreateFactory(request =>
        {
            Assert.Equal("/health", request.RequestUri!.AbsolutePath);
            Assert.Equal(DefaultBaseUrl, request.RequestUri.GetLeftPart(UriPartial.Authority));
            return Task.FromResult(JsonResponse("""{"status":"ok"}"""));
        });
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("healthy", result.RootElement.GetProperty("llamaServer").GetString());
    }

    [Theory]
    [InlineData(null, 0.7, 10, 2)]
    [InlineData("", 0.7, 10, 2)]
    [InlineData("  ", 0.7, 10, 2)]
    [InlineData("Hello", -0.01, 10, 2)]
    [InlineData("Hello", 2.01, 10, 2)]
    [InlineData("Hello", 0.7, 0, 2)]
    [InlineData("Hello", 0.7, 1025, 2)]
    [InlineData("Hello", 0.7, 10, 0)]
    [InlineData("Hello", 0.7, 10, 21)]
    public async Task Invalid_controls_are_rejected_without_calling_server(
        string? prompt, double temperature, int maxTokens, int topLogprobs)
    {
        using var factory = CreateFactory(_ => throw new InvalidOperationException("Unexpected call"));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate",
            new { prompt, temperature, maxTokens, topLogprobs });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(2, 1024, 20)]
    public async Task Control_range_endpoints_are_accepted(double temperature, int maxTokens, int topLogprobs)
    {
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse(ValidCompletion)));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate",
            new { prompt = "Hello", temperature, maxTokens, topLogprobs });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("Development", "{bad")]
    [InlineData("Development", "")]
    [InlineData("Development", """{"prompt":"x","maxTokens":1.5,"topLogprobs":1}""")]
    [InlineData("Production", "{bad")]
    [InlineData("Production", "")]
    public async Task Unreadable_requests_yield_bad_request_problem(string environment, string body)
    {
        using var factory = CreateFactory(_ => throw new InvalidOperationException("Unexpected call"))
            .WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/generate", new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Upstream_error_message_is_included_and_shortened()
    {
        var message = "the request exceeds the available context size" + new string('x', 1000);
        using var factory = CreateFactory(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = JsonContent.Create(new { error = new { code = 400, message } })
        }));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var detail = problem.RootElement.GetProperty("detail").GetString()!;
        Assert.Contains("exceeds the available context size", detail);
        Assert.True(detail.Length < 500);
    }

    [Theory]
    [InlineData("<html>boom</html>")]
    [InlineData("[]")]
    [InlineData("""{"error":{"code":500}}""")]
    public async Task Upstream_errors_without_a_message_keep_the_generic_advice(string body)
    {
        using var factory = CreateFactory(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(body)
        }));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("Confirm the URL", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Upstream_timeout_yields_service_unavailable()
    {
        using var factory = CreateFactory(_ => throw new TaskCanceledException("timed out"));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("timed out", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Characters_split_across_tokens_are_reassembled()
    {
        // The three tokens carry the four UTF-8 bytes of one emoji, as llama-server reports them.
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse("""
            {"model":"test","choices":[{"finish_reason":"stop","message":{"content":"\uD83E\uDD99!"},"logprobs":{"content":[
            {"token":"","bytes":[240,159],"logprob":-0.5,"top_logprobs":[{"token":"","bytes":[240,159],"logprob":-0.5}]},
            {"token":"\uFFFD","bytes":[166],"logprob":-0.5,"top_logprobs":[]},
            {"token":"\uFFFD","bytes":[153],"logprob":-0.5,"top_logprobs":[]},
            {"token":"!","bytes":[33],"logprob":-0.5,"top_logprobs":[{"token":"!","bytes":[33],"logprob":-0.5}]}]}}]}
            """)));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var tokens = result.RootElement.GetProperty("tokens").EnumerateArray().ToArray();
        Assert.Equal(["", "", "\U0001F999", "!"], tokens.Select(token => token.GetProperty("token").GetString()));
        Assert.Equal([240, 159], tokens[0].GetProperty("bytes").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal([153], tokens[2].GetProperty("bytes").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(JsonValueKind.Null, tokens[3].GetProperty("bytes").ValueKind);
        Assert.Equal(2, tokens[0].GetProperty("alternatives")[0].GetProperty("bytes").GetArrayLength());
        Assert.Equal("!", tokens[3].GetProperty("alternatives")[0].GetProperty("token").GetString());
    }

    [Theory]
    [InlineData("4", "two plus", "stop", new[] { true, true, true, true, false })]
    [InlineData("", "two plus</think>4", "length", new[] { true, true, true, true, true })]
    [InlineData("<think>two plus</think>4", null, "stop", new[] { false, false, false, false, false })]
    public async Task Reasoning_tokens_and_finish_reason_are_reported(
        string content, string? reasoning, string finishReason, bool[] expected)
    {
        var tokens = new[] { "<think>", "two", " plus", "</think>", "4" }
            .Select(token => new { token, logprob = -0.5, top_logprobs = Array.Empty<object>() });
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse(JsonSerializer.Serialize(new
        {
            model = "test",
            choices = new[] { new { finish_reason = finishReason, message = new { content, reasoning_content = reasoning }, logprobs = new { content = tokens } } }
        }))));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(finishReason, result.RootElement.GetProperty("finishReason").GetString());
        Assert.Equal(expected, result.RootElement.GetProperty("tokens").EnumerateArray().Select(token => token.GetProperty("reasoning").GetBoolean()));
    }

    [Fact]
    public async Task Answer_that_starts_with_a_split_character_is_not_reasoning()
    {
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse("""
            {"model":"test","choices":[{"finish_reason":"stop","message":{"content":"\uD83E\uDD99!","reasoning_content":"ab"},"logprobs":{"content":[
            {"token":"a","bytes":[97],"logprob":-0.5,"top_logprobs":[]},
            {"token":"b","bytes":[98],"logprob":-0.5,"top_logprobs":[]},
            {"token":"","bytes":[240,159],"logprob":-0.5,"top_logprobs":[]},
            {"token":"\uFFFD","bytes":[166],"logprob":-0.5,"top_logprobs":[]},
            {"token":"\uFFFD","bytes":[153],"logprob":-0.5,"top_logprobs":[]},
            {"token":"!","bytes":[33],"logprob":-0.5,"top_logprobs":[]}]}}]}
            """)));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal([true, true, false, false, false, false],
            result.RootElement.GetProperty("tokens").EnumerateArray().Select(token => token.GetProperty("reasoning").GetBoolean()));
    }

    [Theory]
    [InlineData("localhost:5000", true)]
    [InlineData("api.localhost:5000", true)]
    [InlineData("127.0.0.1:5000", true)]
    [InlineData("[::1]:5000", true)]
    [InlineData("evil.example:5000", false)]
    [InlineData("localhost.evil.example", false)]
    [InlineData("192.168.1.20:5000", false)]
    public async Task Only_requests_addressed_to_this_computer_are_answered(string host, bool accepted)
    {
        var called = false;
        using var factory = CreateFactory(_ =>
        {
            called = true;
            return Task.FromResult(JsonResponse(ValidCompletion));
        });
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/generate") { Content = JsonContent.Create(Request) };
        request.Headers.Host = host;
        using var response = await client.SendAsync(request);
        Assert.Equal(accepted ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(accepted, called);
    }

    [Theory]
    [InlineData("http://127.0.0.1:9000")]
    [InlineData("http://127.0.0.1:9000/")]
    [InlineData("http://127.0.0.1:9000/v1/")]
    public async Task Configured_base_url_reaches_the_server(string baseUrl)
    {
        Uri? requested = null;
        using var factory = CreateFactoryWithRealClient(baseUrl, request =>
        {
            requested = request.RequestUri;
            return Task.FromResult(JsonResponse(ValidCompletion));
        });
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("http://127.0.0.1:9000/v1/chat/completions", requested!.ToString());
    }

    [Theory]
    [InlineData("127.0.0.1:9000")]
    [InlineData("localhost:9000")]
    [InlineData("")]
    [InlineData("http://192.168.1.20:8080")]
    [InlineData("https://llama.example.com")]
    public void Invalid_base_url_stops_startup_with_a_clear_message(string baseUrl)
    {
        using var factory = CreateFactoryWithRealClient(baseUrl, _ => throw new InvalidOperationException("Unexpected call"));
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("LlamaServer:BaseUrl", error.ToString());
    }

    [Fact]
    public void Base_url_with_a_password_is_rejected_without_repeating_it()
    {
        using var factory = CreateFactoryWithRealClient("http://user:hunter2@127.0.0.1:8080", _ => throw new InvalidOperationException("Unexpected call"));
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient()).ToString();
        Assert.Contains("must not contain a user name or password", error);
        Assert.DoesNotContain("hunter2", error);
    }

    [Fact]
    public async Task Redirects_are_not_followed()
    {
        var followed = false;
        await using var server = WebApplication.CreateSlimBuilder().Build();
        server.Urls.Add("http://127.0.0.1:0");
        server.MapPost("/v1/chat/completions", () => Results.Redirect("/elsewhere", permanent: false, preserveMethod: true));
        server.MapPost("/elsewhere", () => { followed = true; return Results.Text(ValidCompletion, "application/json"); });
        await server.StartAsync();

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("LlamaServer:BaseUrl", server.Urls.Single()));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.False(followed);
    }

    [Theory]
    [InlineData(@"C:\Models\Test-7B-Q4_K_M.gguf", "Test-7B-Q4_K_M.gguf")]
    [InlineData("/srv/models/Test-7B.GGUF", "Test-7B.GGUF")]
    [InlineData("Test-7B.gguf", "Test-7B.gguf")]
    [InlineData("organization/model", "organization/model")]
    public async Task Model_is_reported_without_its_file_path(string reported, string expected)
    {
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse(
            ValidCompletion.Replace("\"test\"", JsonSerializer.Serialize(reported)))));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expected, result.RootElement.GetProperty("model").GetString());
    }

    private const string ValidCompletion = """
        {"model":"test","choices":[{"message":{"content":"Hello"},
        "logprobs":{"content":[{"token":"Hello","logprob":-0.5,"top_logprobs":[]}]}}]}
        """;

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private static WebApplicationFactory<Program> CreateFactory(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IHttpClientFactory>();
                services.AddSingleton<IHttpClientFactory>(new FakeClientFactory(send));
            });
        });

    // Keeps the application's own HttpClient configuration and replaces only the network layer.
    private static WebApplicationFactory<Program> CreateFactoryWithRealClient(
        string baseUrl, Func<HttpRequestMessage, Task<HttpResponseMessage>> send) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("LlamaServer:BaseUrl", baseUrl);
            builder.ConfigureServices(services =>
                services.AddHttpClient("llama").ConfigurePrimaryHttpMessageHandler(() => new FakeHandler(send)));
        });

    private sealed class FakeClientFactory(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FakeHandler(send))
        {
            BaseAddress = new Uri(DefaultBaseUrl + "/")
        };
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
