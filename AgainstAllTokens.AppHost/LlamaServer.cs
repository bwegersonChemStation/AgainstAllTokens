using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

// Everything here is independent of Aspire, so that a model picker elsewhere could reuse it.

internal enum LlamaDevice { Gpu, Npu }

/// <summary>One model on one device. Replaced as a whole, so a launch never mixes two choices.</summary>
internal sealed record LlamaChoice(string ModelPath, LlamaDevice Device);

/// <param name="Name">Path relative to the models folder, always with forward slashes.</param>
internal sealed record ModelEntry(string Name, string FullPath, long Bytes)
{
    public string Label => string.Create(CultureInfo.InvariantCulture, $"{Name} ({Bytes / 1e9:0.0} GB)");
}

internal sealed record LlamaServerSettings(
    string? ExternalUrl, string ModelsDirectory, string ModelsDirectoryLabel, string ServerExe, string? NpuServerExe, LlamaChoice? AutomaticChoice,
    IReadOnlyList<string> IgnoredSettings)
{
    public static LlamaServerSettings Load(IConfiguration configuration, string repositoryRoot, string homeDirectory)
    {
        string? Read(string name) => configuration[$"LlamaServer:{name}"] is { } value && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
        string FullPath(string path) => Path.GetFullPath(path, repositoryRoot);
        // A bare file name is looked up on PATH. Anything with a folder is a path.
        string Executable(string value) => value.AsSpan().ContainsAny('/', '\\') ? FullPath(value) : value;

        var externalUrl = Read("BaseUrl");
        var modelPath = Read("ModelPath");
        if (externalUrl is not null && modelPath is not null)
            throw new InvalidOperationException(
                "Set either LlamaServer:BaseUrl, to use a server you start yourself, or LlamaServer:ModelPath, to have Aspire start one. Both are set.");

        var npuServerExe = Read("NpuServerExe");
        var deviceName = Read("Device");
        var device = deviceName?.ToLowerInvariant() switch
        {
            null or "gpu" => LlamaDevice.Gpu,
            "npu" => LlamaDevice.Npu,
            _ => throw new InvalidOperationException($"LlamaServer:Device is '{deviceName}'. Use gpu or npu."),
        };
        if (externalUrl is null && device == LlamaDevice.Npu && npuServerExe is null)
            throw new InvalidOperationException(
                "LlamaServer:Device is npu, but LlamaServer:NpuServerExe is not set. Set it to the llama-server.exe of an OpenVINO build.");

        string[] ignored = externalUrl is not null
            ? new[] { "ModelsDirectory", "ServerExe", "NpuServerExe", "Device" }.Where(name => Read(name) is not null).ToArray()
            : modelPath is null && deviceName is not null ? ["Device"] : [];
        var modelsDirectory = FullPath(Read("ModelsDirectory") ?? Path.Combine(homeDirectory, "Models"));
        return new LlamaServerSettings(
            externalUrl is null ? null : LlamaServerAddress.Normalize(externalUrl),
            modelsDirectory,
            HomeRelative(modelsDirectory, homeDirectory),
            Executable(Read("ServerExe") ?? (OperatingSystem.IsWindows() ? "llama-server.exe" : "llama-server")),
            npuServerExe is null ? null : Executable(npuServerExe),
            modelPath is null ? null : new LlamaChoice(FullPath(modelPath), device),
            ignored);
    }

    // The home folder's name often identifies a person, so it is not shown.
    private static string HomeRelative(string path, string homeDirectory)
    {
        var relative = Path.GetRelativePath(homeDirectory, path);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : Path.Combine("~", relative);
    }

    public string ExecutableFor(LlamaDevice device) => device == LlamaDevice.Npu
        ? NpuServerExe ?? throw new InvalidOperationException("LlamaServer:NpuServerExe is not set, so the NPU is not available.")
        : ServerExe;
}

internal static partial class ModelCatalog
{
    /// <summary>Lists the models in a folder and its subfolders. Files that cannot be used on their own are left out.</summary>
    public static IReadOnlyList<ModelEntry> List(string directory)
    {
        if (!Directory.Exists(directory)) return [];
        // Links are skipped so that the listing stays inside the folder and cannot loop.
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var files = new DirectoryInfo(directory).EnumerateFiles("*", options)
            .Where(file => file.Extension.Equals(".gguf", StringComparison.OrdinalIgnoreCase)
                && !file.Name.StartsWith("mmproj", StringComparison.OrdinalIgnoreCase))
            .Select(file => new ModelEntry(Path.GetRelativePath(directory, file.FullName).Replace('\\', '/'), file.FullName, file.Length))
            .ToList();

        // llama-server loads a split model from its first part and finds the others by name.
        var parts = files.ToLookup(file => SplitPart().Match(file.Name) is { Success: true } match
            ? file.Name[..match.Index] + "|" + match.Groups["total"].Value : null);
        var split = parts.Where(group => group.Key is not null)
            .Select(group => (Parts: group.OrderBy(file => file.Name, StringComparer.Ordinal).ToList(), Total: int.Parse(group.Key!.Split('|')[^1], CultureInfo.InvariantCulture)))
            .Where(model => model.Parts.Count == model.Total)
            .Select(model => model.Parts[0] with { Bytes = model.Parts.Sum(part => part.Bytes) });
        return parts[null].Concat(split).OrderBy(model => model.Name, StringComparer.OrdinalIgnoreCase).ThenBy(model => model.Name, StringComparer.Ordinal).ToList();
    }

    [GeneratedRegex(@"-(?<part>\d{5})-of-(?<total>\d{5})\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SplitPart();
}

internal static class LlamaLaunch
{
    private const string OpenVinoDevice = "GGML_OPENVINO_DEVICE";
    private const string OpenVinoNpuConfig = "GGML_OPENVINO_NPU_CONFIG";
    public const string GpuDevice = "LLAMA_ARG_DEVICE";

    public static IReadOnlyList<string> Arguments(LlamaChoice choice, int port) =>
    [
        "-m", choice.ModelPath,
        "--host", "127.0.0.1",
        "--port", port.ToString(CultureInfo.InvariantCulture),
        "-ngl", "99",
        "-c", choice.Device == LlamaDevice.Npu ? "1024" : "8192",
        // Otherwise any website open in a browser could call the server.
        "--cors-origins", "localhost",
    ];

    public static IReadOnlyDictionary<string, string> Environment(LlamaChoice choice, string? gpuDevice)
    {
        if (choice.Device == LlamaDevice.Npu)
            return new Dictionary<string, string> { [OpenVinoDevice] = "NPU", [OpenVinoNpuConfig] = "NPU_COMPILER_TYPE=PLUGIN" };
        return string.IsNullOrWhiteSpace(gpuDevice) ? new Dictionary<string, string>() : new Dictionary<string, string> { [GpuDevice] = gpuDevice };
    }

    /// <summary>
    /// llama-server reads these from its environment, where a value left over from another launch can stop it or change
    /// the device. Blank values count too, so they must be removed rather than cleared.
    /// </summary>
    public static bool IsServerVariable(string name) =>
        name.StartsWith("LLAMA_ARG_", StringComparison.OrdinalIgnoreCase)
        || name.Equals(OpenVinoDevice, StringComparison.OrdinalIgnoreCase)
        || name.Equals(OpenVinoNpuConfig, StringComparison.OrdinalIgnoreCase);

    /// <summary>Throws with a correction to make if the choice cannot run.</summary>
    public static async Task CheckAsync(LlamaChoice choice, string executable, CancellationToken cancellationToken)
    {
        if (!File.Exists(choice.ModelPath))
            throw new InvalidOperationException($"The model file {Path.GetFileName(choice.ModelPath)} was not found. Choose another model.");
        var setting = choice.Device == LlamaDevice.Npu ? "LlamaServer:NpuServerExe" : "LlamaServer:ServerExe";
        var path = FindExecutable(executable)
            ?? throw new InvalidOperationException($"{Path.GetFileName(executable)} was not found. Install llama.cpp, or set {setting} to its path.");
        if (!await SupportsCorsOriginsAsync(path, cancellationToken))
            throw new InvalidOperationException(
                $"The llama-server build in {setting} cannot block requests from websites, because it has no --cors-origins option. Update llama.cpp.");
    }

    private static string? FindExecutable(string executable)
    {
        if (Path.IsPathFullyQualified(executable)) return File.Exists(executable) ? executable : null;
        return (System.Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => Path.Combine(folder.Trim('"'), executable)).FirstOrDefault(File.Exists);
    }

    private static async Task<bool> SupportsCorsOriginsAsync(string executable, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var process = Process.Start(new ProcessStartInfo(executable, "--help")
        {
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
        })!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return (await output + await errors).Contains("--cors-origins", StringComparison.Ordinal);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("llama-server did not answer --help within 30 seconds, so its options could not be checked.");
        }
    }
}
