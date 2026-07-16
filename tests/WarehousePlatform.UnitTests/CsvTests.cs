using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.UnitTests;

public class CsvTests
{
    [Fact]
    public void Parse_handles_quoted_fields_with_commas()
    {
        var rows = Csv.Parse("a,\"b,c\",d\n");

        Assert.Single(rows);
        Assert.Equal(["a", "b,c", "d"], rows[0]);
    }

    [Fact]
    public void Parse_handles_escaped_quotes_and_multiple_rows()
    {
        var rows = Csv.Parse("h1,h2\n\"say \"\"hi\"\"\",2\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal("say \"hi\"", rows[1][0]);
    }

    [Theory]
    [InlineData("=cmd", "'=cmd")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@x", "'@x")]
    [InlineData("plain", "plain")]
    public void Escape_neutralizes_formula_injection(string input, string expected) =>
        Assert.Equal(expected, Csv.Escape(input));

    [Fact]
    public void Escape_quotes_values_with_separators() =>
        Assert.Equal("\"a,b\"", Csv.Escape("a,b"));
}
