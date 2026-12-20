using System.Security.Cryptography;
using System.Text;
using WineApi.Data;

namespace WineApi.Auth;

public sealed record AuthenticatedApiKey(int Id, string KeyHash, ApiKeyTier Tier);

public static class ApiKeyHelper
{
    public const string HeaderName = "x-api-key";
    public const string KeyPrefix = "wk_";
    private const int KeyEntropyBytes = 16;

    public static string GenerateKey()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(KeyEntropyBytes);
        return $"{KeyPrefix}{Convert.ToHexStringLower(randomBytes)}";
    }

    public static string HashKey(string rawKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawKey);
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        return Convert.ToHexStringLower(hashBytes);
    }

    public static string ToApiTierName(this ApiKeyTier tier) => tier switch
    {
        ApiKeyTier.Pro => "pro",
        _ => "free"
    };

    public static bool TryParseTier(string? value, out ApiKeyTier tier)
    {
        if (value is null)
        {
            tier = ApiKeyTier.Free;
            return true;
        }

        if (string.Equals(value, "free", StringComparison.OrdinalIgnoreCase))
        {
            tier = ApiKeyTier.Free;
            return true;
        }

        if (string.Equals(value, "pro", StringComparison.OrdinalIgnoreCase))
        {
            tier = ApiKeyTier.Pro;
            return true;
        }

        tier = default;
        return false;
    }
}
