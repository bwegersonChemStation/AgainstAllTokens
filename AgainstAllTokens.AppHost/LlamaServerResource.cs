using System.Net;
using System.Net.Sockets;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Command inputs are a preview feature of Aspire.
#pragma warning disable ASPIREINTERACTION001

internal static class LlamaServerResource
{
    public const string Name = "llama-server";
    public const string ChooseCommand = "choose-model";

    /// <summary>
    /// Adds llama-server and returns its address. It starts at once if the settings name a model. Otherwise it waits for
    /// a choice and a manual start.
    /// </summary>
    public static string AddLlamaServer(this IDistributedApplicationBuilder builder, LlamaServerSettings settings)
    {
        var choice = settings.AutomaticChoice;
        var gpuDevice = Environment.GetEnvironmentVariable(LlamaLaunch.GpuDevice);
        var removed = RemoveInheritedServerVariables();
        var port = FindFreePort();

        // Aspire's proxy would accept requests before the server runs and leave them waiting, so it is not used.
        var server = builder.AddExecutable(Name, settings.ExecutableFor(choice?.Device ?? LlamaDevice.Gpu), builder.AppHostDirectory)
            .WithHttpEndpoint(port: port, targetPort: port, isProxied: false)
            .WithHttpHealthCheck("/health")
            .WithArgs(async context =>
            {
                var current = choice ?? throw new InvalidOperationException("Choose a model first.");
                if (removed.Count > 0)
                    context.Logger.LogInformation("Not passed on from the terminal: {Variables}", string.Join(", ", removed));
                await LlamaLaunch.CheckAsync(current, settings.ExecutableFor(current.Device), context.CancellationToken);
                foreach (var argument in LlamaLaunch.Arguments(current, port)) context.Args.Add(argument);
            })
            .WithEnvironment(context =>
            {
                if (choice is not { } current) return;
                foreach (var (name, value) in LlamaLaunch.Environment(current, gpuDevice)) context.EnvironmentVariables[name] = value;
            });
        if (choice is null) server.WithExplicitStart();

        var command = server.Resource.Annotations.OfType<ExecutableAnnotation>().Single();
        server.WithCommand(ChooseCommand, "Choose model", context =>
        {
            var notifications = context.Services.GetRequiredService<ResourceNotificationService>();
            if (notifications.TryGetCurrentState(context.ResourceName, out var current) && IsChanging(current.Snapshot))
                return Task.FromResult(CommandResults.Failure("llama-server is starting or stopping. Try again in a moment."));

            var name = context.Arguments.GetString("model");
            // A new listing is the only source of paths, so a made-up name cannot reach other files.
            if (ModelCatalog.List(settings.ModelsDirectory).FirstOrDefault(model => model.Name == name) is not { } model)
                return Task.FromResult(CommandResults.Failure("That model is no longer in the models folder. Choose again."));
            var device = settings.NpuServerExe is not null && context.Arguments.GetString("device") == "npu" ? LlamaDevice.Npu : LlamaDevice.Gpu;
            command.Command = settings.ExecutableFor(device);
            choice = new LlamaChoice(model.FullPath, device);
            return Task.FromResult(CommandResults.Success($"{model.Name} is chosen. Press Start, or Restart if llama-server is running."));
        }, new CommandOptions
        {
            Description = "Choose the model that llama-server loads the next time it starts.",
            IconName = "BrainCircuit",
            IsHighlighted = true,
            UpdateState = context => IsChanging(context.ResourceSnapshot) ? ResourceCommandState.Disabled : ResourceCommandState.Enabled,
            Arguments = Inputs(settings),
        });
        return $"http://127.0.0.1:{port}";
    }

    private static List<InteractionInput> Inputs(LlamaServerSettings settings)
    {
        var inputs = new List<InteractionInput>
        {
            new()
            {
                Name = "model", Label = "Model", InputType = InputType.Choice, Required = true,
                Description = $"The .gguf files in {settings.ModelsDirectoryLabel}",
                DynamicLoading = new InputLoadOptions
                {
                    LoadCallback = context =>
                    {
                        var models = ModelCatalog.List(settings.ModelsDirectory);
                        context.Input.Options = models.Select(model => KeyValuePair.Create(model.Name, model.Label)).ToList();
                        return Task.CompletedTask;
                    },
                },
            },
        };
        if (settings.NpuServerExe is not null)
            inputs.Add(new()
            {
                Name = "device", Label = "Device", InputType = InputType.Choice, Required = true, Value = "gpu",
                Options = [KeyValuePair.Create("gpu", "Graphics card"), KeyValuePair.Create("npu", "NPU (small models)")],
            });
        return inputs;
    }

    private static bool IsChanging(CustomResourceSnapshot snapshot) =>
        snapshot.State?.Text is { } state && (state == KnownResourceStates.Starting || state == KnownResourceStates.Stopping);

    private static List<string> RemoveInheritedServerVariables()
    {
        var names = Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(LlamaLaunch.IsServerVariable).Order().ToList();
        foreach (var name in names) Environment.SetEnvironmentVariable(name, null);
        return names.Where(name => !name.Equals(LlamaLaunch.GpuDevice, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
