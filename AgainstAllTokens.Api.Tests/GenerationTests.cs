using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgainstAllTokens.Api.Tests;

public class GenerationTests
{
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
        Assert.Equal(2, sent.GetProperty("top_logprobs").GetInt32());
        Assert.Equal(10, sent.GetProperty("max_tokens").GetInt32());
        Assert.Equal("system", sent.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("Hello", sent.GetProperty("messages")[1].GetProperty("content").GetString());
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Hello\nworld", result.RootElement.GetProperty("fullText").GetString());
        Assert.Equal("test-model", result.RootElement.GetProperty("model").GetString());
        var token = result.RootElement.GetProperty("tokens")[0];
        Assert.Equal("Hello\n", token.GetProperty("token").GetString());
        Assert.Equal(0.5, token.GetProperty("probability").GetDouble(), 12);
        Assert.Equal(0.25, token.GetProperty("alternatives")[0].GetProperty("probability").GetDouble(), 12);
    }

    [Fact]
    public async Task Offline_server_yields_problem_and_unhealthy_status()
    {
        using var factory = CreateFactory(_ => throw new HttpRequestException("offline"));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate", Request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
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
        using var factory = CreateFactory(_ => Task.FromResult(JsonResponse("""{"status":"ok"}""")));
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("healthy", result.RootElement.GetProperty("llamaServer").GetString());
    }

    [Fact]
    public async Task Invalid_controls_are_rejected_without_calling_server()
    {
        using var factory = CreateFactory(_ => throw new InvalidOperationException("Unexpected call"));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/generate",
            new { prompt = "Hello", temperature = 2.1, maxTokens = 10, topLogprobs = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private static WebApplicationFactory<Program> CreateFactory(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IHttpClientFactory>();
                services.AddSingleton<IHttpClientFactory>(new FakeClientFactory(send));
            }));

    private sealed class FakeClientFactory(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FakeHandler(send))
        {
            BaseAddress = new Uri("http://127.0.0.1:8080/")
        };
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
    }
}
