using Microsoft.Kiota.Abstractions.Serialization;
using WarehousePlatform.Sdk.Client;

namespace WarehousePlatform.Sdk.Tests;

/// <summary>
/// Smoke tests for the hand-written SDK glue that every prototype relies on: RFC 9457 parsing,
/// bilingual strings + RTL, and the untyped-numeric display shim. These run without a live API.
/// </summary>
public class SdkGlueTests
{
    [Fact]
    public void ProblemDetail_parses_the_api_error_shape_verbatim()
    {
        // Exactly what the WarehousePlatform API returns (RFC 9457 + its stable extensions).
        const string body = """
        {
          "type": "https://httpstatuses.io/409",
          "title": "Conflict",
          "status": 409,
          "detail": "Idempotency-Key already used with a different request.",
          "errorCode": "inventory.idempotency_conflict",
          "traceId": "0HN:0001",
          "correlationId": "abc-123",
          "errors": { "quantity": ["must be greater than zero"] }
        }
        """;

        var p = ProblemDetail.TryParse(body);

        Assert.NotNull(p);
        Assert.Equal(409, p!.Status);
        Assert.Equal("inventory.idempotency_conflict", p.ErrorCode);
        Assert.Equal("abc-123", p.CorrelationId);
        Assert.Contains("quantity: must be greater than zero", p.ToDisplayString());
    }

    [Fact]
    public void ProblemDetail_returns_null_for_non_problem_body()
        => Assert.Null(ProblemDetail.TryParse("not json"));

    [Fact]
    public void WarehouseApiException_flags_auth_failures()
    {
        Assert.True(new WarehouseApiException(401, null, null).IsAuthFailure);
        Assert.True(new WarehouseApiException(403, null, null).IsAuthFailure);
        Assert.False(new WarehouseApiException(409, null, null).IsAuthFailure);
    }

    [Theory]
    [InlineData("en", "Dashboard", false)]
    [InlineData("ar", "لوحة المعلومات", true)]
    public void UiStrings_are_bilingual_with_correct_direction(string culture, string expected, bool rtl)
    {
        Assert.Equal(expected, UiStrings.Get("Dashboard", culture));
        Assert.Equal(rtl, UiStrings.IsRtl(culture));
    }

    [Fact]
    public void Show_unwraps_untyped_numeric_balance_fields()
    {
        Assert.Equal("12.5", ApiReads.Show(new UntypedDouble(12.5)));
        Assert.Equal("", ApiReads.Show(null));
    }
}
