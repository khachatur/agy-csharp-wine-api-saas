using System.Net;
using WineApi.Endpoints;

namespace WineApi.Tests;

public class HealthCheckRunnerTests
{
    [Theory]
    [InlineData(null, "http://127.0.0.1:3000/health")]
    [InlineData("", "http://127.0.0.1:3000/health")]
    [InlineData("http://+:3000", "http://127.0.0.1:3000/health")]
    [InlineData("http://0.0.0.0:8080;https://+:8443", "http://127.0.0.1:8080/health")]
    [InlineData("http://*:5000/", "http://127.0.0.1:5000/health")]
    public void ResolveUrl_UsesAspNetCoreUrlsOrDefault(string? envUrls, string expected)
    {
        var actual = HealthCheckRunner.ResolveUrl(["healthcheck"], envUrls);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ResolveUrl_PrefersExplicitArgument()
    {
        var actual = HealthCheckRunner.ResolveUrl(["healthcheck", "http://127.0.0.1:9000/health"], "http://+:3000");
        Assert.Equal("http://127.0.0.1:9000/health", actual);
    }

    [Fact]
    public async Task RunAsync_ReturnsZeroOnSuccessStatusCode()
    {
        using var handler = new StubMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var exitCode = await HealthCheckRunner.RunAsync("http://127.0.0.1:3000/health", handler);
        Assert.Equal(0, exitCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task RunAsync_ReturnsNonZeroOnFailureStatusCode(HttpStatusCode statusCode)
    {
        using var handler = new StubMessageHandler(_ => new HttpResponseMessage(statusCode));
        var exitCode = await HealthCheckRunner.RunAsync("http://127.0.0.1:3000/health", handler);
        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task RunAsync_ReturnsNonZeroOnInvalidUrlOrNetworkException()
    {
        Assert.Equal(1, await HealthCheckRunner.RunAsync("not-a-url"));

        using var throwingHandler = new StubMessageHandler(_ => throw new HttpRequestException("refused"));
        Assert.Equal(1, await HealthCheckRunner.RunAsync("http://127.0.0.1:3000/health", throwingHandler));
    }

    private sealed class StubMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(responder(request));
        }
    }
}
