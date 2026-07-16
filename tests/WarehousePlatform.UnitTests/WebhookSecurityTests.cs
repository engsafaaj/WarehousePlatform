using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.UnitTests;

public class WebhookSecurityTests
{
    [Fact]
    public void Signature_verifies_within_the_window_and_is_deterministic()
    {
        const long ts = 1_700_000_000;
        var signature = WebhookSigner.Sign("{\"event\":\"x\"}", "s3cr3t", ts);

        Assert.Equal(signature, WebhookSigner.Sign("{\"event\":\"x\"}", "s3cr3t", ts)); // deterministic
        Assert.True(WebhookSigner.Verify("{\"event\":\"x\"}", "s3cr3t", ts, signature, ts + 30));
    }

    [Fact]
    public void Tampered_payload_and_replay_outside_the_window_are_rejected()
    {
        const long ts = 1_700_000_000;
        var signature = WebhookSigner.Sign("original", "s3cr3t", ts);

        Assert.False(WebhookSigner.Verify("tampered", "s3cr3t", ts, signature, ts + 30));   // payload changed
        Assert.False(WebhookSigner.Verify("original", "s3cr3t", ts, signature, ts + 3600)); // replay outside window
        Assert.False(WebhookSigner.Verify("original", "wrong-secret", ts, signature, ts + 30));
    }

    [Theory]
    [InlineData("https://hooks.example.com/wh", true)]
    [InlineData("http://example.com/wh", true)]
    [InlineData("http://localhost/wh", false)]
    [InlineData("http://127.0.0.1/wh", false)]
    [InlineData("http://10.0.0.5/wh", false)]
    [InlineData("http://192.168.1.10/wh", false)]
    [InlineData("http://169.254.169.254/latest/meta-data", false)] // cloud metadata endpoint
    [InlineData("ftp://example.com/wh", false)]
    [InlineData("not-a-url", false)]
    public void Ssrf_guard_allows_public_https_and_rejects_private_or_bad_urls(string url, bool allowed) =>
        Assert.Equal(allowed, OutboundUrlGuard.IsAllowed(url));
}
