namespace WineApi.Data;

public enum ApiKeyTier
{
    Free,
    Pro
}

public class ApiKey
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public ApiKeyTier Tier { get; set; } = ApiKeyTier.Free;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
