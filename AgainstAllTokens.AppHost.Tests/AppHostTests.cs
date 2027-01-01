using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

#pragma warning disable ASPIREINTERACTION001

namespace AgainstAllTokens.AppHost.Tests;

/// <summary>Runs the real AppHost and API with a stand-in for llama-server. The Angular app is left out.</summary>
public sealed class AppHostTests : IAsyncLifetime
{
    private static readonly string FakeServer = typeof(AppHostTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "FakeLlamaServerDirectory").Value!;
    private static readonly string Program = "AgainstAllTokens.FakeLlamaServer" + (OperatingSystem.IsWindows() ? ".exe" : "");
    private readonly string root = Directory.CreateTempSubdirectory("aat host ").FullName;
    private readonly CancellationTokenSource timeout = new(TimeSpan.FromMinutes(2));
    private DistributedApplication? app;

    public Task InitializeAsync()
    {
        foreach (var device in new[] { "gpu", "npu" })
        {
            var copy = Directory.CreateDirectory(Path.Combine(root, device)).FullName;
            foreach (var file in Directory.EnumerateFiles(FakeServer)) File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }
        foreach (var model in new[] { "first.gguf", "sécond model.gguf", "slow.gguf", "crash.gguf" })
        {
            Directory.CreateDirectory(Path.Combine(root, "models"));
            File.WriteAllText(Path.Combine(root, "models", model), "");
        }
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (app is not null) await app.DisposeAsync();
        timeout.Dispose();
        try { Directory.Delete(root, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Windows may still hold the program file.
    }

    [Fact]
    public async Task Without_a_model_the_server_waits_and_can_then_be_switched()
    {
        // Left over from other launches. The first would stop the server and the last would break the NPU.
        Environment.SetEnvironmentVariable("LLAMA_ARG_CTX_SIZE", "junk");
        Environment.SetEnvironmentVariable("GGML_OPENVINO_DEVICE", "NPU");
        Environment.SetEnvironmentVariable("LLAMA_ARG_DEVICE", "Vulkan0");
        await StartAsync();

        using var api = app!.CreateHttpClient("api");
        await app!.ResourceNotifications.WaitForResourceAsync("api", KnownResourceStates.Running, timeout.Token);
        await app.ResourceNotifications.WaitForResourceAsync("llama-server", KnownResourceStates.NotStarted, timeout.Token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await api.GetAsync("/api/health", timeout.Token)).StatusCode);
        // Answers at once and does not wait for a server that is not running.
        using (var quick = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await PostAsync(api, quick.Token)).StatusCode);

        var early = await RunAsync("start");
        Assert.False(early.Success);
        Assert.Contains("Choose a model first", early.Message);

        Assert.False((await ChooseAsync("../gpu/first.gguf", "gpu")).Success);
        Assert.True((await ChooseAsync("first.gguf", "gpu")).Success);
        Assert.True((await RunAsync("start")).Success);
        Assert.Equal(("first.gguf", "gpu;context=8192;LLAMA_ARG_DEVICE=Vulkan0"), await GenerateAsync(api));

        Assert.True((await ChooseAsync("sécond model.gguf", "npu")).Success);
        Assert.Equal("first.gguf", (await GenerateAsync(api)).Model);
        Assert.True((await RunAsync("restart")).Success);
        Assert.Equal(("sécond model.gguf", "npu;context=1024;GGML_OPENVINO_DEVICE=NPU;GGML_OPENVINO_NPU_CONFIG=NPU_COMPILER_TYPE=PLUGIN"),
            await GenerateAsync(api));
    }

    [Fact]
    public async Task Named_model_starts_automatically_and_reports_loading_as_unhealthy()
    {
        await StartAsync($"--LlamaServer:ModelPath={Path.Combine(root, "models", "slow.gguf")}");
        await app!.ResourceNotifications.WaitForResourceAsync("llama-server",
            e => e.Snapshot.State?.Text == KnownResourceStates.Running && e.Snapshot.HealthStatus != Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Healthy,
            timeout.Token);
        using var api = app.CreateHttpClient("api");
        Assert.Equal("slow.gguf", (await GenerateAsync(api)).Model);
    }

    [Fact]
    public async Task A_model_that_fails_can_be_replaced()
    {
        await StartAsync($"--LlamaServer:ModelPath={Path.Combine(root, "models", "missing.gguf")}");
        await app!.ResourceNotifications.WaitForResourceAsync("llama-server", KnownResourceStates.FailedToStart, timeout.Token);

        Assert.True((await ChooseAsync("crash.gguf", "gpu")).Success);
        await RunAsync("start");
        await app.ResourceNotifications.WaitForResourceAsync("llama-server", e => e.Snapshot.ExitCode is 1, timeout.Token);

        Assert.True((await ChooseAsync("first.gguf", "gpu")).Success);
        Assert.True((await RunAsync("start")).Success);
        using var api = app.CreateHttpClient("api");
        Assert.Equal("first.gguf", (await GenerateAsync(api)).Model);
    }

    private async Task StartAsync(params string[] extra)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync(typeof(LlamaServerSettings),
        [
            $"--LlamaServer:ModelsDirectory={Path.Combine(root, "models")}",
            $"--LlamaServer:ServerExe={Path.Combine(root, "gpu", Program)}",
            $"--LlamaServer:NpuServerExe={Path.Combine(root, "npu", Program)}",
            .. extra,
        ], timeout.Token);
        builder.Resources.Remove(builder.Resources.Single(resource => resource.Name == "frontend"));
        app = await builder.BuildAsync(timeout.Token);
        await app.StartAsync(timeout.Token);
    }

    private Task<ExecuteCommandResult> RunAsync(string command) =>
        app!.Services.GetRequiredService<ResourceCommandService>().ExecuteCommandAsync("llama-server", command, timeout.Token);

    private Task<ExecuteCommandResult> ChooseAsync(string model, string device) =>
        app!.Services.GetRequiredService<ResourceCommandService>().ExecuteCommandAsync("llama-server", "choose-model",
            new InteractionInputCollection(
            [
                new InteractionInput { Name = "model", InputType = InputType.Choice, Value = model },
                new InteractionInput { Name = "device", InputType = InputType.Choice, Value = device },
            ]), timeout.Token);

    private static Task<HttpResponseMessage> PostAsync(HttpClient api, CancellationToken cancellationToken) =>
        api.PostAsJsonAsync("/api/generate", new { prompt = "x", temperature = 0, maxTokens = 1, topLogprobs = 1 }, cancellationToken);

    private async Task<(string Model, string Text)> GenerateAsync(HttpClient api)
    {
        await app!.ResourceNotifications.WaitForResourceHealthyAsync("llama-server", timeout.Token);
        using var response = await PostAsync(api, timeout.Token);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token);
        return (body.GetProperty("model").GetString()!, body.GetProperty("fullText").GetString()!);
    }
}
