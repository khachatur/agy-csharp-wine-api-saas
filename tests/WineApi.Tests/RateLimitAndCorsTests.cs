using System.Net;
using System.Net.Http.Json;
using WineApi.Auth;
using WineApi.Endpoints;

namespace WineApi.Tests;

public class RateLimitAndCorsTests(WineApiFactory factory) : IClassFixture<WineApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task FreeTier_Exceeding30RequestsPerMinute_Returns429WithRetryAfter()
    {
        var signup = await _client.PostAsJsonAsync("/signup", new
        {
            email = $"free-rl-{Guid.NewGuid():N}@example.com",
            tier = "free"
        });
        var key = (await signup.Content.ReadFromJsonAsync<SignupResponse>())!.ApiKey;

        for (var i = 0; i < RateLimitingConfiguration.FreeRequestsPerMinute; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/regions");
            req.Headers.Add(ApiKeyHelper.HeaderName, key);
            var res = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }

        using var blockedReq = new HttpRequestMessage(HttpMethod.Get, "/regions");
        blockedReq.Headers.Add(ApiKeyHelper.HeaderName, key);
        var blockedRes = await _client.SendAsync(blockedReq);

        Assert.Equal(HttpStatusCode.TooManyRequests, blockedRes.StatusCode);
        Assert.True(blockedRes.Headers.TryGetValues("Retry-After", out var retryAfterValues));
        Assert.True(int.TryParse(retryAfterValues.Single(), out var retrySeconds) && retrySeconds >= 1);

        var error = await blockedRes.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal("rate_limit_exceeded", error.Error);
    }

    [Fact]
    public async Task ProTier_AllowsMoreThan30RequestsPerMinute()
    {
        var signup = await _client.PostAsJsonAsync("/signup", new
        {
            email = $"pro-rl-{Guid.NewGuid():N}@example.com",
            tier = "pro"
        });
        var key = (await signup.Content.ReadFromJsonAsync<SignupResponse>())!.ApiKey;

        for (var i = 0; i < RateLimitingConfiguration.FreeRequestsPerMinute + 5; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "/varieties");
            req.Headers.Add(ApiKeyHelper.HeaderName, key);
            var res = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }
    }

    [Theory]
    [InlineData("http://localhost:8000", true)]
    [InlineData("https://vinobase-demo.github.io", true)]
    [InlineData("http://vinobase-demo.github.io", false)]
    [InlineData("https://evil-github.io", false)]
    [InlineData("https://sub.domain.github.io", false)]
    [InlineData("https://attacker.example.com", false)]
    public async Task CorsPreflight_AllowsConfiguredAndGitHubPagesOriginsOnly(string origin, bool shouldAllow)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/wines");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", ApiKeyHelper.HeaderName);

        var response = await _client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        var hasAllowOrigin = response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedValues);
        if (shouldAllow)
        {
            Assert.True(hasAllowOrigin);
            Assert.Equal(origin, allowedValues!.Single());
        }
        else
        {
            Assert.False(hasAllowOrigin);
        }
    }
}
