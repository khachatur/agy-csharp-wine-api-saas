using Microsoft.EntityFrameworkCore;
using WineApi.Data;
using WineApi.Endpoints;

namespace WineApi.Auth;

public sealed class RequiresApiKeyMetadata;

public static class ApiKeyEndpointExtensions
{
    public static TBuilder RequireApiKey<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.WithMetadata(new RequiresApiKeyMetadata());
    }
}

public sealed class ApiKeyAuthMiddleware(RequestDelegate next)
{
    public const string AuthenticatedKeyItem = "AuthenticatedApiKey";

    public async Task InvokeAsync(HttpContext context, WineDbContext dbContext)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<RequiresApiKeyMetadata>() is null)
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(ApiKeyHelper.HeaderName, out var headerValues)
            || headerValues.Count != 1)
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        var rawKey = headerValues[0]?.Trim();
        if (string.IsNullOrEmpty(rawKey))
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        var keyHash = ApiKeyHelper.HashKey(rawKey);
        var authenticatedKey = await dbContext.ApiKeys
            .AsNoTracking()
            .Where(k => k.KeyHash == keyHash)
            .Select(k => new AuthenticatedApiKey(k.Id, k.KeyHash, k.Tier))
            .FirstOrDefaultAsync(context.RequestAborted);

        if (authenticatedKey is null)
        {
            await WriteUnauthorizedAsync(context);
            return;
        }

        context.Items[AuthenticatedKeyItem] = authenticatedKey;
        await next(context);
    }

    private static Task WriteUnauthorizedAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return context.Response.WriteAsJsonAsync(
            new ErrorResponse("unauthorized", "Missing or invalid API key."),
            context.RequestAborted);
    }
}
