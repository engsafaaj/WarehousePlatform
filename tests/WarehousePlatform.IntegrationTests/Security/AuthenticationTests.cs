using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WarehousePlatform.IntegrationTests.Security;

public class AuthenticationTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(string? token = null)
    {
        var client = factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    [Fact]
    public async Task No_token_is_unauthorized_with_problem_details()
    {
        var response = await Client().GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Expired_token_is_unauthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Client(TestAuth.ExpiredToken("user-a", factory.OrgAId)).GetAsync("/api/v1/me")).StatusCode);

    [Fact]
    public async Task Wrong_audience_token_is_unauthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Client(TestAuth.WrongAudienceToken("user-a", factory.OrgAId)).GetAsync("/api/v1/me")).StatusCode);

    [Fact]
    public async Task Wrong_signature_token_is_unauthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Client(TestAuth.WrongSignatureToken("user-a", factory.OrgAId)).GetAsync("/api/v1/me")).StatusCode);

    [Fact]
    public async Task Alg_none_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Client(TestAuth.AlgNoneToken("user-a")).GetAsync("/api/v1/me")).StatusCode);

    [Fact]
    public async Task Valid_token_returns_principal()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: ["users.read"]);
        var response = await Client(token).GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<MeDto>();
        Assert.Equal(factory.OrgAId, me!.OrganizationId);
        Assert.Contains("users.read", me.Permissions);
    }

    private sealed record MeDto(string? Subject, Guid? OrganizationId, bool IsPlatformAdmin, Guid? UserId, string[] Permissions, Guid[] AccessibleWarehouseIds);
}
