using Microsoft.EntityFrameworkCore;
using WineApi.Auth;
using WineApi.Data;
using WineApi.Endpoints;

const string CorsPolicyName = "FrontendCors";

if (args.Length > 0 && string.Equals(args[0], HealthCheckRunner.SubcommandName, StringComparison.OrdinalIgnoreCase))
{
    var healthUrl = HealthCheckRunner.ResolveUrl(args, Environment.GetEnvironmentVariable("ASPNETCORE_URLS"));
    return await HealthCheckRunner.RunAsync(healthUrl);
}

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
{
    builder.WebHost.UseUrls("http://localhost:3000");
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<WineDbContext>(options =>
    options.UseSqlServer(connectionString));

var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var allowedOrigins = new HashSet<string>(configuredOrigins, StringComparer.OrdinalIgnoreCase)
{
    "http://localhost:8000"
};

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        policy
            .SetIsOriginAllowed(origin => IsAllowedOrigin(origin, allowedOrigins))
            .AllowAnyHeader()
            .WithMethods("GET", "POST", "OPTIONS")
            .WithExposedHeaders("Retry-After");
    });
});

builder.Services.AddApiRateLimiting();

var app = builder.Build();

if (!EF.IsDesignTime)
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:DefaultConnection is not configured. Set it via user-secrets or environment variables.");
    }

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<WineDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
    await DbSeeder.SeedAsync(dbContext, app.Configuration, app.Environment.ContentRootPath, logger);
}

app.UseRouting();
app.UseCors(CorsPolicyName);
app.UseMiddleware<ApiKeyAuthMiddleware>();
app.UseRateLimiter();

app.MapSystemEndpoints();
app.MapSignupEndpoints();
app.MapWineEndpoints();
app.MapReferenceEndpoints();

app.Run();
return 0;

static bool IsAllowedOrigin(string origin, HashSet<string> allowedOrigins)
{
    if (allowedOrigins.Contains(origin))
    {
        return true;
    }

    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        || !uri.IsDefaultPort)
    {
        return false;
    }

    const string gitHubPagesSuffix = ".github.io";
    if (!uri.Host.EndsWith(gitHubPagesSuffix, StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    var subdomain = uri.Host[..^gitHubPagesSuffix.Length];
    return subdomain.Length > 0
        && !subdomain.Contains('.')
        && !subdomain.StartsWith('-')
        && !subdomain.EndsWith('-')
        && subdomain.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}

public partial class Program { }
