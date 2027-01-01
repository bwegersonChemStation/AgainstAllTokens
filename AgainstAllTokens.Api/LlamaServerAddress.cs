// Also compiled into the AppHost, so that both apply the same rules.
internal static class LlamaServerAddress
{
    public const string Default = "http://127.0.0.1:8080";

    /// <summary>Returns the address without a trailing slash or /v1, or throws if it is not an address on this computer.</summary>
    public static string Normalize(string value)
    {
        var url = value.Trim().TrimEnd('/');
        // Checked first, so that no later message can repeat a password.
        if (url.Contains('@'))
            throw new InvalidOperationException(
                "LlamaServer:BaseUrl must not contain a user name or password. Use an address such as http://127.0.0.1:8080.");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException(
                $"LlamaServer:BaseUrl is '{value}', which is not a valid URL. Use a full address such as http://127.0.0.1:8080.");
        if (!uri.IsLoopback)
            throw new InvalidOperationException(
                $"LlamaServer:BaseUrl is '{value}', which is not on this computer. Prompts are only sent to a local server, such as http://127.0.0.1:8080.");
        // Endpoint paths already include /v1, so accept OpenAI-style base URLs too.
        return url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) ? url[..^3].TrimEnd('/') : url;
    }
}
