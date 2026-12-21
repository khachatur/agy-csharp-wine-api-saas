using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WineApi.Auth;
using WineApi.Data;
using WineApi.Endpoints;

namespace WineApi.Tests;

public class ApiIntegrationTests(WineApiFactory factory) : IClassFixture<WineApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsOkStatus()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.NotNull(payload);
        Assert.Equal("ok", payload.Status);
    }

    [Fact]
    public async Task OpenApiSpec_ReturnsYamlContract()
    {
        var response = await _client.GetAsync("/openapi.yaml");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/yaml", response.Content.Headers.ContentType?.MediaType);
        var yaml = await response.Content.ReadAsStringAsync();
        Assert.Contains("openapi: 3.0.3", yaml);
        Assert.Contains("/wines:", yaml);
    }

    [Theory]
    [InlineData("/wines")]
    [InlineData("/wines/search?q=napa")]
    [InlineData("/wines/region/California")]
    [InlineData("/regions")]
    [InlineData("/varieties")]
    public async Task ProtectedEndpoints_WithoutApiKey_Return401(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal("unauthorized", error.Error);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithInvalidApiKey_Returns401()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/wines");
        request.Headers.Add(ApiKeyHelper.HeaderName, "wk_invalid_key_0000");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithDuplicateApiKeyHeaders_Returns401()
    {
        var apiKey = await CreateApiKeyAsync($"dup-header-{Guid.NewGuid():N}@example.com");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/wines");
        request.Headers.Add(ApiKeyHelper.HeaderName, [apiKey.ApiKey, apiKey.ApiKey]);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Signup_CreatesKeyAndStoresOnlySha256Hash()
    {
        var email = $"  User-{Guid.NewGuid():N}@Example.COM  ";
        var response = await _client.PostAsJsonAsync("/signup", new { email });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SignupResponse>();
        Assert.NotNull(created);
        Assert.StartsWith("wk_", created.ApiKey);
        Assert.Equal(email.Trim().ToLowerInvariant(), created.Email);
        Assert.Equal("free", created.Tier);
        Assert.Equal(30, created.RateLimitPerMinute);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WineDbContext>();
        var stored = await dbContext.ApiKeys
            .AsNoTracking()
            .SingleAsync(k => k.Email == created.Email);

        Assert.NotEqual(created.ApiKey, stored.KeyHash);
        Assert.DoesNotContain("wk_", stored.KeyHash);
        Assert.Equal(ApiKeyHelper.HashKey(created.ApiKey), stored.KeyHash);
        Assert.Equal(64, stored.KeyHash.Length);
    }

    [Fact]
    public async Task Signup_WithProTier_ReturnsProLimit()
    {
        var email = $"pro-{Guid.NewGuid():N}@example.com";
        var response = await _client.PostAsJsonAsync("/signup", new { email, tier = "pro" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SignupResponse>();
        Assert.NotNull(created);
        Assert.Equal("pro", created.Tier);
        Assert.Equal(300, created.RateLimitPerMinute);
    }

    [Fact]
    public async Task Signup_DuplicateEmail_Returns409()
    {
        var email = $"dup-{Guid.NewGuid():N}@example.com";
        var first = await _client.PostAsJsonAsync("/signup", new { email });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/signup", new { email = email.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var error = await second.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal("conflict", error.Error);
    }

    [Theory]
    [InlineData("{\"email\":\"not-an-email\"}")]
    [InlineData("{\"email\":\"\"}")]
    [InlineData("{\"email\":\"valid@example.com\",\"tier\":\"enterprise\"}")]
    [InlineData("{invalid json")]
    public async Task Signup_InvalidPayload_Returns400(string rawJson)
    {
        using var content = new StringContent(rawJson, Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/signup", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal("bad_request", error.Error);
    }

    [Fact]
    public async Task ListWines_SupportsFilteringAndPagination()
    {
        var apiKey = await CreateApiKeyAsync($"list-{Guid.NewGuid():N}@example.com");

        var page1 = await GetWithKeyAsync<WineListResponse>(
            "/wines?region=napa%20valley%2C%20california&limit=2&offset=0",
            apiKey.ApiKey);
        Assert.Equal(3, page1.Total);
        Assert.Equal(2, page1.Limit);
        Assert.Equal(0, page1.Offset);
        Assert.Equal([4, 7], page1.Items.Select(w => w.Id).ToArray());

        var ratingFiltered = await GetWithKeyAsync<WineListResponse>(
            "/wines?min_rating=92&max_rating=97",
            apiKey.ApiKey);
        Assert.Equal([1, 3, 7, 8], ratingFiltered.Items.Select(w => w.Id).ToArray());
        Assert.All(ratingFiltered.Items, w => Assert.Null(w.Grape));

        var unicodeVariety = await GetWithKeyAsync<WineListResponse>(
            "/wines?variety=" + Uri.EscapeDataString("Pink and Rosé"),
            apiKey.ApiKey);
        var roseWine = Assert.Single(unicodeVariety.Items);
        Assert.Equal(3, roseWine.Id);
        Assert.Equal("Pink and Rosé", roseWine.Variety);

        var emptyParams = await GetWithKeyAsync<WineListResponse>(
            "/wines?region=&variety=&min_rating=&max_rating=&limit=&offset=",
            apiKey.ApiKey);
        Assert.Equal(10, emptyParams.Total);
        Assert.Equal(20, emptyParams.Limit);
        Assert.Equal(0, emptyParams.Offset);
    }

    [Theory]
    [InlineData("/wines?limit=0")]
    [InlineData("/wines?limit=101")]
    [InlineData("/wines?offset=-1")]
    [InlineData("/wines?min_rating=95&max_rating=90")]
    [InlineData("/wines?min_rating=150")]
    [InlineData("/wines?limit=abc")]
    [InlineData("/wines/search")]
    [InlineData("/wines/search?q=%20%20")]
    public async Task WineEndpoints_WithInvalidParameters_Return400(string path)
    {
        var apiKey = await CreateApiKeyAsync($"bad-{Guid.NewGuid():N}@example.com");
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(ApiKeyHelper.HeaderName, apiKey.ApiKey);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Equal("bad_request", error.Error);
    }

    [Fact]
    public async Task SearchWines_MatchesAcrossFieldsIncludingUnicodeNotes()
    {
        var apiKey = await CreateApiKeyAsync($"search-{Guid.NewGuid():N}@example.com");

        var result = await GetWithKeyAsync<WineListResponse>(
            "/wines/search?q=" + Uri.EscapeDataString("crème"),
            apiKey.ApiKey);

        var wine = Assert.Single(result.Items);
        Assert.Equal(3, wine.Id);

        var emptyNotesWine = await GetWithKeyAsync<WineListResponse>(
            "/wines/search?q=Everyday",
            apiKey.ApiKey);
        Assert.Null(Assert.Single(emptyNotesWine.Items).Notes);
    }

    [Fact]
    public async Task GetWinesByRegion_HandlesUrlEncodedCaseInsensitiveRegion()
    {
        var apiKey = await CreateApiKeyAsync($"region-{Guid.NewGuid():N}@example.com");

        var encodedRegion = Uri.EscapeDataString("ribera del duero, spain");
        var result = await GetWithKeyAsync<WineListResponse>(
            $"/wines/region/{encodedRegion}",
            apiKey.ApiKey);

        var wine = Assert.Single(result.Items);
        Assert.Equal("Ribera del Duero, Spain", wine.Region);
    }

    [Fact]
    public async Task ReferenceEndpoints_ReturnDistinctSortedNonEmptyValues()
    {
        var apiKey = await CreateApiKeyAsync($"ref-{Guid.NewGuid():N}@example.com");

        var regions = await GetWithKeyAsync<StringListResponse>("/regions", apiKey.ApiKey);
        Assert.Equal(regions.Items.Count, regions.Total);
        Assert.DoesNotContain(string.Empty, regions.Items);
        Assert.Equal(regions.Items.OrderBy(r => r).ToArray(), regions.Items);
        Assert.Contains("Ribera del Duero, Spain", regions.Items);

        var varieties = await GetWithKeyAsync<StringListResponse>("/varieties", apiKey.ApiKey);
        Assert.Equal(4, varieties.Total);
        Assert.Equal(
            ["Pink and Rosé", "Red Wine", "Sparkling & Champagne", "White Wine"],
            varieties.Items);
    }

    private async Task<SignupResponse> CreateApiKeyAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/signup", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SignupResponse>())!;
    }

    private async Task<T> GetWithKeyAsync<T>(string path, string apiKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(ApiKeyHelper.HeaderName, apiKey);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
