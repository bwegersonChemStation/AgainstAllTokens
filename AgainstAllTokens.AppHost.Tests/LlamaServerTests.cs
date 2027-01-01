using Microsoft.Extensions.Configuration;

namespace AgainstAllTokens.AppHost.Tests;

public sealed class LlamaServerTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("aat-").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    private LlamaServerSettings Load(params (string Name, string Value)[] values) => LlamaServerSettings.Load(
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => KeyValuePair.Create("LlamaServer:" + v.Name, (string?)v.Value))).Build(),
        Path.Combine(root, "repo"), Path.Combine(root, "home"));

    private void AddFile(string name, int bytes = 1)
    {
        var path = Path.Combine(root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
    }

    [Fact]
    public void Defaults_use_the_home_models_folder_and_wait_for_a_choice()
    {
        var settings = Load(("ModelPath", " "), ("BaseUrl", ""));
        Assert.Null(settings.ExternalUrl);
        Assert.Null(settings.AutomaticChoice);
        Assert.Null(settings.NpuServerExe);
        Assert.Equal(Path.Combine(root, "home", "Models"), settings.ModelsDirectory);
        Assert.Equal(Path.Combine("~", "Models"), settings.ModelsDirectoryLabel);
        Assert.Empty(settings.IgnoredSettings);
    }

    [Fact]
    public void Relative_paths_start_at_the_repository_and_bare_programs_use_the_path()
    {
        var settings = Load(("ModelPath", "models/a.gguf"), ("ServerExe", "my-server"), ("NpuServerExe", "./npu/server"), ("Device", "NPU"));
        Assert.Equal(new LlamaChoice(Path.Combine(root, "repo", "models", "a.gguf"), LlamaDevice.Npu), settings.AutomaticChoice);
        Assert.Equal("my-server", settings.ExecutableFor(LlamaDevice.Gpu));
        Assert.Equal(Path.Combine(root, "repo", "npu", "server"), settings.ExecutableFor(LlamaDevice.Npu));
    }

    [Theory]
    [InlineData("BaseUrl", "http://127.0.0.1:8080", "ModelPath", "a.gguf", "Both are set")]
    [InlineData("ModelPath", "a.gguf", "Device", "tpu", "Use gpu or npu")]
    [InlineData("ModelPath", "a.gguf", "Device", "npu", "NpuServerExe is not set")]
    [InlineData("BaseUrl", "http://192.168.1.20:8080", "Device", "", "not on this computer")]
    public void Conflicting_settings_are_rejected(string name1, string value1, string name2, string value2, string message) =>
        Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => Load((name1, value1), (name2, value2))).Message);

    [Fact]
    public void External_server_reports_settings_it_ignores()
    {
        var settings = Load(("BaseUrl", "http://localhost:9000/v1/"), ("ServerExe", "x"), ("Device", "gpu"));
        Assert.Equal("http://localhost:9000", settings.ExternalUrl);
        Assert.Equal(["ServerExe", "Device"], settings.IgnoredSettings);
    }

    [Fact]
    public void Catalog_lists_usable_models_by_relative_name()
    {
        AddFile("b model.GGUF");
        AddFile("sub/Ünï.gguf");
        AddFile("sub/b model.gguf");
        AddFile("mmproj-x.gguf");
        AddFile("notes.txt");
        AddFile("download.gguf.part");
        AddFile("big-00001-of-00002.gguf", 10);
        AddFile("big-00002-of-00002.gguf", 5);
        AddFile("partial-00001-of-00003.gguf");
        var models = ModelCatalog.List(root);
        Assert.Equal(["b model.GGUF", "big-00001-of-00002.gguf", "sub/b model.gguf", "sub/Ünï.gguf"], models.Select(model => model.Name));
        Assert.Equal(15, models[1].Bytes);
        Assert.Empty(ModelCatalog.List(Path.Combine(root, "missing")));
    }

    [Fact]
    public void Catalog_skips_links_to_other_folders()
    {
        AddFile("outside/secret.gguf");
        Directory.CreateDirectory(Path.Combine(root, "models"));
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(root, "models", "link"), Path.Combine(root, "outside"));
        }
        catch (IOException) when (OperatingSystem.IsWindows())
        {
            return; // Creating links on Windows needs developer mode or administrator rights.
        }
        Assert.Empty(ModelCatalog.List(Path.Combine(root, "models")));
    }

    [Fact]
    public void Each_device_gets_only_its_own_settings()
    {
        var gpu = new LlamaChoice("m.gguf", LlamaDevice.Gpu);
        var npu = gpu with { Device = LlamaDevice.Npu };
        Assert.Equal(["-m", "m.gguf", "--host", "127.0.0.1", "--port", "81", "-ngl", "99", "-c", "8192", "--cors-origins", "localhost"],
            LlamaLaunch.Arguments(gpu, 81));
        Assert.Contains("1024", LlamaLaunch.Arguments(npu, 81));
        Assert.Equal(["LLAMA_ARG_DEVICE"], LlamaLaunch.Environment(gpu, "Vulkan0").Keys);
        Assert.Empty(LlamaLaunch.Environment(gpu, null));
        Assert.Equal(["GGML_OPENVINO_DEVICE", "GGML_OPENVINO_NPU_CONFIG"], LlamaLaunch.Environment(npu, "Vulkan0").Keys.Order());
    }

    [Fact]
    public async Task Launch_problems_say_what_to_correct()
    {
        AddFile("m.gguf");
        var choice = new LlamaChoice(Path.Combine(root, "m.gguf"), LlamaDevice.Gpu);
        async Task<string> Problem(LlamaChoice c, string exe) =>
            (await Assert.ThrowsAsync<InvalidOperationException>(() => LlamaLaunch.CheckAsync(c, exe, default))).Message;

        Assert.Contains("Choose another model", await Problem(choice with { ModelPath = Path.Combine(root, "gone.gguf") }, "dotnet"));
        Assert.Contains("LlamaServer:ServerExe", await Problem(choice, "no-such-llama-server"));
        // dotnet stands in for a build without the option.
        Assert.Contains("--cors-origins", await Problem(choice, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
    }
}
