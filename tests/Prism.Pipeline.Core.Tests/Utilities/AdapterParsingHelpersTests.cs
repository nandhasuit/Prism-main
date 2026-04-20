using Prism.Pipeline.Core.Utilities;

namespace Prism.Pipeline.Core.Tests.Utilities;

public sealed class PipelineParsingHelpersTests
{
    // ── ParseDate ─────────────────────────────────────────────────────────────

    [Fact]
    public void ParseDate_ValidExactFormat_ReturnsDate()
    {
        DateOnly? result = PipelineParsingHelpers.ParseDate("12/31/2023", "MM/dd/yyyy");
        result.Should().Be(new DateOnly(2023, 12, 31));
    }

    [Fact]
    public void ParseDate_SecondFormatMatches_ReturnsDate()
    {
        DateOnly? result = PipelineParsingHelpers.ParseDate("2023-06-15", "MM/dd/yyyy", "yyyy-MM-dd");
        result.Should().Be(new DateOnly(2023, 6, 15));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseDate_BlankOrNull_ReturnsNull(string? value)
    {
        PipelineParsingHelpers.ParseDate(value).Should().BeNull();
    }

    [Fact]
    public void ParseDate_UnparsableValue_ReturnsNull()
    {
        DateOnly? result = PipelineParsingHelpers.ParseDate("not-a-date", "MM/dd/yyyy");
        result.Should().BeNull();
    }

    [Fact]
    public void ParseDate_FallbackParsing_WorksForIsoDate()
    {
        // No format provided — runtime fallback should handle ISO 8601
        DateOnly? result = PipelineParsingHelpers.ParseDate("2024-03-01");
        result.Should().Be(new DateOnly(2024, 3, 1));
    }

    [Fact]
    public void ParseDate_ValueWithLeadingTrailingSpaces_Trimmed()
    {
        DateOnly? result = PipelineParsingHelpers.ParseDate("  01/15/2022  ", "MM/dd/yyyy");
        result.Should().Be(new DateOnly(2022, 1, 15));
    }

    // ── ParseDollarsToCents ───────────────────────────────────────────────────

    [Fact]
    public void ParseDollarsToCents_WholeNumber_ReturnsCents()
    {
        PipelineParsingHelpers.ParseDollarsToCents("100").Should().Be(10_000L);
    }

    [Fact]
    public void ParseDollarsToCents_DecimalAmount_RoundsCorrectly()
    {
        PipelineParsingHelpers.ParseDollarsToCents("1234.56").Should().Be(123_456L);
    }

    [Fact]
    public void ParseDollarsToCents_DollarSignAndCommas_Stripped()
    {
        PipelineParsingHelpers.ParseDollarsToCents("$1,234.56").Should().Be(123_456L);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseDollarsToCents_BlankOrNull_ReturnsNull(string? value)
    {
        PipelineParsingHelpers.ParseDollarsToCents(value).Should().BeNull();
    }

    [Fact]
    public void ParseDollarsToCents_NegativeValue_ReturnsNegativeCents()
    {
        PipelineParsingHelpers.ParseDollarsToCents("-50.00").Should().Be(-5_000L);
    }

    [Fact]
    public void ParseDollarsToCents_NonNumericString_ReturnsNull()
    {
        PipelineParsingHelpers.ParseDollarsToCents("N/A").Should().BeNull();
    }

    [Fact]
    public void ParseDollarsToCents_HalfCentRoundsAwayFromZero()
    {
        // $0.005 should round to 1 cent (AwayFromZero)
        PipelineParsingHelpers.ParseDollarsToCents("0.005").Should().Be(1L);
    }
}
