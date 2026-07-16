using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WarehousePlatform.IntegrationTests.Security;

public class RateLimitTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    [Fact]
    public async Task Exceeding_the_sensitive_window_returns_429_with_retry_after()
    {
        // Platform admin bypasses permission checks; the sensitive limiter is 5 per window per principal.
        var token = TestAuth.Token("rate-limit-admin", platformAdmin: true);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage? last = null;
        for (var i = 0; i < 6; i++)
        {
            last = await client.PostAsJsonAsync("/api/v1/organizations",
                new { code = $"RL-{i}", name = $"Rate Limited {i}" });
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.True(last.Headers.Contains("Retry-After"));
    }
}
