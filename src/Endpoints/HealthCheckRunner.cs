namespace WineApi.Endpoints;

public static class HealthCheckRunner
{
    public const string SubcommandName = "healthcheck";
    public const string DefaultUrl = "http://127.0.0.1:3000/health";
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(3);

    public static string ResolveUrl(string[] args, string? aspNetCoreUrls)
    {
        if (args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
        {
            return args[1].Trim();
        }

        if (!string.IsNullOrWhiteSpace(aspNetCoreUrls))
        {
            var firstUrl = aspNetCoreUrls
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(firstUrl))
            {
                var normalized = firstUrl
                    .Replace("://+", "://127.0.0.1", StringComparison.Ordinal)
                    .Replace("://*", "://127.0.0.1", StringComparison.Ordinal)
                    .Replace("://0.0.0.0", "://127.0.0.1", StringComparison.Ordinal)
                    .Replace("://[::]", "://[::1]", StringComparison.Ordinal)
                    .TrimEnd('/');

                if (Uri.TryCreate($"{normalized}/health", UriKind.Absolute, out var derived)
                    && (derived.Scheme == Uri.UriSchemeHttp || derived.Scheme == Uri.UriSchemeHttps))
                {
                    return derived.ToString();
                }
            }
        }

        return DefaultUrl;
    }

    public static async Task<int> RunAsync(string url, HttpMessageHandler? handler = null, TimeSpan? timeout = null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return 1;
        }

        using var client = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
        client.Timeout = timeout ?? DefaultTimeout;

        try
        {
            using var response = await client.GetAsync(uri);
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch
        {
            return 1;
        }
    }
}
