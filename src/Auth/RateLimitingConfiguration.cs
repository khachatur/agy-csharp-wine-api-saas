using System.Globalization;
using System.Threading.RateLimiting;
using WineApi.Data;
using WineApi.Endpoints;

namespace WineApi.Auth;

public static class RateLimitingConfiguration
{
    public const int FreeRequestsPerMinute = 30;
    public const int ProRequestsPerMinute = 300;
    private static readonly TimeSpan WindowDuration = TimeSpan.FromMinutes(1);

    public static int GetPermitLimit(ApiKeyTier tier) => tier switch
    {
        ApiKeyTier.Pro => ProRequestsPerMinute,
        _ => FreeRequestsPerMinute
    };

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                if (!httpContext.Items.TryGetValue(ApiKeyAuthMiddleware.AuthenticatedKeyItem, out var item)
                    || item is not AuthenticatedApiKey apiKey)
                {
                    return RateLimitPartition.GetNoLimiter("public");
                }

                var permitLimit = GetPermitLimit(apiKey.Tier);
                var partitionKey = $"{apiKey.Tier}:{apiKey.KeyHash}";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = WindowDuration,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

            options.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfterSeconds = (int)WindowDuration.TotalSeconds;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.Headers.RetryAfter =
                    retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ErrorResponse("rate_limit_exceeded", "Rate limit exceeded. Please retry later."),
                    cancellationToken);
            };
        });

        return services;
    }
}
