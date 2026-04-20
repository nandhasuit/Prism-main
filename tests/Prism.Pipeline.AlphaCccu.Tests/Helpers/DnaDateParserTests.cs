using Prism.Pipeline.AlphaCccu.Helpers;

namespace Prism.Pipeline.AlphaCccu.Tests.Helpers;

public sealed class DnaDateParserTests
{
    // ── Parse (non-nullable) ──────────────────────────────────────────────────

    [Fact]
    public void Should_ParseStringDate_When_FormatIsMmDdYyyy()
    {
        DateOnly result = DnaDateParser.Parse("05/15/2001");
        result.Should().Be(new DateOnly(2001, 5, 15));
    }

    [Fact]
    public void Should_ParseStringDate_When_FormatIsYyyyMmDd()
    {
        DateOnly result = DnaDateParser.Parse("2001-05-15");
        result.Should().Be(new DateOnly(2001, 5, 15));
    }

    [Fact]
    public void Should_ParseStringDate_When_SingleDigitMonthAndDay()
    {
        DateOnly result = DnaDateParser.Parse("1/5/2023");
        result.Should().Be(new DateOnly(2023, 1, 5));
    }

    [Fact]
    public void Should_ParseOleSerialDate_When_ValueIsInteger()
    {
        // OLE serial 33156 == 1990-09-04  (Excel epoch is 1900-01-01)
        DateOnly expected = DateOnly.FromDateTime(DateTime.FromOADate(33156));
        DateOnly result   = DnaDateParser.Parse("33156");
        result.Should().Be(expected);
    }

    [Fact]
    public void Should_ParseOleSerialDate_When_ValueIsLargeSerial()
    {
        // 43405 == 2018-11-06
        DateOnly expected = DateOnly.FromDateTime(DateTime.FromOADate(43405));
        DateOnly result   = DnaDateParser.Parse("43405");
        result.Should().Be(expected);
    }

    [Fact]
    public void Should_ThrowFormatException_When_ValueIsEmpty()
    {
        Action act = () => DnaDateParser.Parse("");
        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void Should_ThrowFormatException_When_ValueIsWhitespace()
    {
        Action act = () => DnaDateParser.Parse("   ");
        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void Should_ThrowFormatException_When_ValueIsUnrecognisedString()
    {
        Action act = () => DnaDateParser.Parse("NOT-A-DATE");
        act.Should().Throw<FormatException>()
            .WithMessage("*Cannot parse date*");
    }

    // ── ParseNullable ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_ReturnNull_When_ValueIsEmptyString()
    {
        DateOnly? result = DnaDateParser.ParseNullable("");
        result.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnNull_When_ValueIsNull()
    {
        DateOnly? result = DnaDateParser.ParseNullable(null);
        result.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnNull_When_ValueIsWhitespace()
    {
        DateOnly? result = DnaDateParser.ParseNullable("   ");
        result.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnNull_When_ValueCannotBeParsed()
    {
        DateOnly? result = DnaDateParser.ParseNullable("INVALID");
        result.Should().BeNull();
    }

    [Fact]
    public void Should_ParseStringDate_When_NullableCalledWithValidDate()
    {
        DateOnly? result = DnaDateParser.ParseNullable("05/15/2001");
        result.Should().Be(new DateOnly(2001, 5, 15));
    }

    [Fact]
    public void Should_ParseOleSerial_When_NullableCalledWithSerialString()
    {
        DateOnly expected = DateOnly.FromDateTime(DateTime.FromOADate(33156));
        DateOnly? result  = DnaDateParser.ParseNullable("33156");
        result.Should().Be(expected);
    }

    // ── OLE serial must NOT treat slash-containing values as serials ──────────

    [Fact]
    public void Should_NotTreatSlashStringAsOleSerial_When_ValueContainsSlash()
    {
        // "05/15/2001" contains slashes so must be parsed as MM/dd/yyyy, not as
        // OLE serial 5 (which would be 1900-01-05).
        DateOnly result = DnaDateParser.Parse("05/15/2001");
        result.Year.Should().Be(2001);
    }
}
