using System.Globalization;
using System.Text.Json.Serialization;

namespace WineApi.Endpoints;

public sealed record HealthResponse(
    [property: JsonPropertyName("status")] string Status);

public sealed record SignupRequest(
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("tier")] string? Tier = null);

public sealed record SignupResponse(
    [property: JsonPropertyName("api_key")] string ApiKey,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("tier")] string Tier,
    [property: JsonPropertyName("rate_limit_per_minute")] int RateLimitPerMinute);

public sealed record WineDto(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("grape")] string? Grape,
    [property: JsonPropertyName("region")] string Region,
    [property: JsonPropertyName("variety")] string Variety,
    [property: JsonPropertyName("rating")] double Rating,
    [property: JsonPropertyName("notes")] string? Notes);

public sealed record WineListResponse(
    [property: JsonPropertyName("items")] IReadOnlyList<WineDto> Items,
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("limit")] int Limit,
    [property: JsonPropertyName("offset")] int Offset);

public sealed record StringListResponse(
    [property: JsonPropertyName("items")] IReadOnlyList<string> Items,
    [property: JsonPropertyName("total")] int Total);

public sealed record ErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("message")] string Message);

internal static class QueryParameters
{
    public const int DefaultLimit = 20;
    public const int MinLimit = 1;
    public const int MaxLimit = 100;
    public const int DefaultOffset = 0;

    public static bool TryParsePagination(
        IQueryCollection query,
        out int limit,
        out int offset,
        out string? errorMessage)
    {
        limit = DefaultLimit;
        offset = DefaultOffset;
        errorMessage = null;

        if (query.TryGetValue("limit", out var limitValues) && limitValues.Count > 0)
        {
            if (limitValues.Count != 1)
            {
                errorMessage = $"Query parameter 'limit' must be an integer between {MinLimit} and {MaxLimit}.";
                return false;
            }

            var rawLimit = limitValues[0]?.Trim();
            if (!string.IsNullOrEmpty(rawLimit)
                && (!int.TryParse(rawLimit, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit)
                    || limit < MinLimit
                    || limit > MaxLimit))
            {
                errorMessage = $"Query parameter 'limit' must be an integer between {MinLimit} and {MaxLimit}.";
                return false;
            }
        }

        if (query.TryGetValue("offset", out var offsetValues) && offsetValues.Count > 0)
        {
            if (offsetValues.Count != 1)
            {
                errorMessage = "Query parameter 'offset' must be a non-negative integer.";
                return false;
            }

            var rawOffset = offsetValues[0]?.Trim();
            if (!string.IsNullOrEmpty(rawOffset)
                && (!int.TryParse(rawOffset, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset)
                    || offset < 0))
            {
                errorMessage = "Query parameter 'offset' must be a non-negative integer.";
                return false;
            }
        }

        return true;
    }

    public static bool TryParseRating(
        IQueryCollection query,
        string name,
        out double? value,
        out string? errorMessage)
    {
        value = null;
        errorMessage = null;

        if (!query.TryGetValue(name, out var values) || values.Count == 0)
        {
            return true;
        }

        if (values.Count != 1)
        {
            errorMessage = $"Query parameter '{name}' must be a number between 0 and 100.";
            return false;
        }

        var rawValue = values[0]?.Trim();
        if (string.IsNullOrEmpty(rawValue))
        {
            return true;
        }

        if (!double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            || !double.IsFinite(parsed)
            || parsed < 0
            || parsed > 100)
        {
            errorMessage = $"Query parameter '{name}' must be a number between 0 and 100.";
            return false;
        }

        value = parsed;
        return true;
    }
}
