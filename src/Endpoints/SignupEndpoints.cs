using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WineApi.Auth;
using WineApi.Data;

namespace WineApi.Endpoints;

public static class SignupEndpoints
{
    private const int MaxEmailLength = 320;

    public static IEndpointRouteBuilder MapSignupEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/signup", async (
                HttpContext httpContext,
                WineDbContext dbContext,
                CancellationToken cancellationToken) =>
            {
                SignupRequest? request;
                try
                {
                    request = await httpContext.Request.ReadFromJsonAsync<SignupRequest>(cancellationToken);
                }
                catch (JsonException)
                {
                    return Results.BadRequest(
                        new ErrorResponse("bad_request", "Request body must be valid JSON."));
                }

                if (request is null || !TryNormalizeEmail(request.Email, out var normalizedEmail))
                {
                    return Results.BadRequest(
                        new ErrorResponse("bad_request", "A valid email address is required."));
                }

                if (!ApiKeyHelper.TryParseTier(request.Tier, out var tier))
                {
                    return Results.BadRequest(
                        new ErrorResponse("bad_request", "Field 'tier' must be either 'free' or 'pro'."));
                }

                var emailExists = await dbContext.ApiKeys
                    .AsNoTracking()
                    .AnyAsync(k => k.Email == normalizedEmail, cancellationToken);

                if (emailExists)
                {
                    return Results.Conflict(
                        new ErrorResponse("conflict", "An account with this email already exists."));
                }

                var rawKey = ApiKeyHelper.GenerateKey();
                var keyHash = ApiKeyHelper.HashKey(rawKey);

                var entity = new ApiKey
                {
                    Email = normalizedEmail,
                    KeyHash = keyHash,
                    Tier = tier,
                    CreatedAt = DateTimeOffset.UtcNow
                };

                dbContext.ApiKeys.Add(entity);

                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    var conflict = await dbContext.ApiKeys
                        .AsNoTracking()
                        .AnyAsync(k => k.Email == normalizedEmail, cancellationToken);

                    if (conflict)
                    {
                        return Results.Conflict(
                            new ErrorResponse("conflict", "An account with this email already exists."));
                    }

                    throw;
                }

                var response = new SignupResponse(
                    ApiKey: rawKey,
                    Email: normalizedEmail,
                    Tier: tier.ToApiTierName(),
                    RateLimitPerMinute: RateLimitingConfiguration.GetPermitLimit(tier));

                return Results.Json(response, statusCode: StatusCodes.Status201Created);
            })
            .WithTags("Auth")
            .WithName("signup");

        return endpoints;
    }

    private static bool TryNormalizeEmail(string? rawEmail, out string normalizedEmail)
    {
        normalizedEmail = string.Empty;
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return false;
        }

        var trimmed = rawEmail.Trim();
        if (trimmed.Length > MaxEmailLength)
        {
            return false;
        }

        if (!MailAddress.TryCreate(trimmed, out var parsed)
            || !string.Equals(parsed.Address, trimmed, StringComparison.Ordinal)
            || !parsed.Host.Contains('.')
            || parsed.Host.StartsWith('.')
            || parsed.Host.EndsWith('.'))
        {
            return false;
        }

        normalizedEmail = trimmed.ToLowerInvariant();
        return true;
    }
}
