var builder = DistributedApplication.CreateBuilder(args);

var settings = LlamaServerSettings.Load(builder.Configuration, Path.GetFullPath("..", builder.AppHostDirectory),
    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
if (settings.IgnoredSettings.Count > 0)
    Console.WriteLine($"Not used with the current settings: {string.Join(", ", settings.IgnoredSettings.Select(name => "LlamaServer:" + name))}");
var llamaUrl = settings.ExternalUrl ?? builder.AddLlamaServer(settings);

// The API does not wait for llama-server, which may not start until a model is chosen.
var api = builder.AddDotnetProject("api", "../AgainstAllTokens.Api/AgainstAllTokens.Api.csproj")
    .WithEnvironment("LlamaServer__BaseUrl", llamaUrl);

builder.AddViteApp("frontend", "../against-all-tokens-ui", "start")
    .WithEnvironment("API_HTTP", api.GetEndpoint("http"))
    .WaitFor(api);

builder.Build().Run();
