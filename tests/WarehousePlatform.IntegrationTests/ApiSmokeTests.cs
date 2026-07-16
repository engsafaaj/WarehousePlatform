using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WarehousePlatform.IntegrationTests;

/// <summary>
/// Boots the API in-process (no database needed for these endpoints) and verifies the
/// PHASE-01 surface: liveness, the versioned ping, the OpenAPI 3.1 document, and correlation ids.
/// </summary>
public class ApiSmokeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Liveness_returns_200()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ping_returns_ok_with_utc()
    {
        var response = await _client.GetAsync("/api/v1/ping");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", doc.RootElement.GetProperty("status").GetString());
        Assert.True(doc.RootElement.TryGetProperty("utc", out _));
    }

    [Fact]
    public async Task OpenApi_document_is_served_as_3_1()
    {
        var response = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"openapi\"", body);
        Assert.Contains("3.1", body);
    }

    [Fact]
    public async Task Response_echoes_a_correlation_id()
    {
        var response = await _client.GetAsync("/api/v1/ping");
        Assert.True(response.Headers.Contains("X-Correlation-ID"));
    }
}
