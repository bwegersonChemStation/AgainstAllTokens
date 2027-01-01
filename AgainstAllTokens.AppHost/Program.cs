var builder = DistributedApplication.CreateBuilder(args);

var llamaUrl = builder.Configuration["LlamaServer:BaseUrl"] ?? "http://127.0.0.1:8080";
var api = builder.AddDotnetProject("api", "../AgainstAllTokens.Api/AgainstAllTokens.Api.csproj")
    .WithEnvironment("LlamaServer__BaseUrl", llamaUrl);

builder.AddViteApp("frontend", "../against-all-tokens-ui", "start")
    .WithEnvironment("API_HTTP", api.GetEndpoint("http"))
    .WaitFor(api);

builder.Build().Run();
