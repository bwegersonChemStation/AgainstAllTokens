// Stands in for llama-server in tests. The model's file name selects the behavior, and each answer reports how the
// process was started.
if (args.Contains("--help"))
{
    Console.WriteLine("--cors-origins ORIGINS");
    return 0;
}

string Value(string name) => args[Array.IndexOf(args, name) + 1];
var model = Value("-m");
if (Path.GetFileName(model).StartsWith("crash", StringComparison.Ordinal))
{
    Console.Error.WriteLine("error: failed to load model");
    return 1;
}

var readyAt = DateTime.UtcNow.AddSeconds(Path.GetFileName(model).StartsWith("slow", StringComparison.Ordinal) ? 5 : 0);
var builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls($"http://{Value("--host")}:{Value("--port")}");
var app = builder.Build();
app.MapGet("/health", () => DateTime.UtcNow < readyAt ? Results.StatusCode(503) : Results.Ok(new { status = "ok" }));
app.MapPost("/v1/chat/completions", () =>
{
    var variables = Environment.GetEnvironmentVariables().Keys.Cast<string>()
        .Where(name => name.StartsWith("LLAMA_ARG_", StringComparison.Ordinal) || name.StartsWith("GGML_OPENVINO_", StringComparison.Ordinal))
        .Order().Select(name => $"{name}={Environment.GetEnvironmentVariable(name)}");
    var report = string.Join(";", [Path.GetFileName(Path.GetDirectoryName(Environment.ProcessPath))!, $"context={Value("-c")}", .. variables]);
    return Results.Json(new
    {
        model,
        choices = new[]
        {
            new
            {
                message = new { content = report }, finish_reason = "stop",
                logprobs = new { content = new[] { new { token = report, logprob = -0.1, top_logprobs = Array.Empty<object>() } } },
            },
        },
    });
});
app.Run();
return 0;
