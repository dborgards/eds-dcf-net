namespace EdsDcfNet.Tests.Writers;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Parsers;
using EdsDcfNet.Writers;

/// <summary>
/// <see cref="CanonicalIniText"/> must see the sections and keys that <see cref="IniParser"/> reads.
/// </summary>
public class CanonicalIniTextTests
{
    [Theory]
    [InlineData("")]
    [InlineData("; comment\n\n[A]\nx=1\n\n[B]\ny=2")]
    [InlineData("[A]\r\nx = 1 \r\n\r\n  [b] ; note\r\nY=\r\n")]
    [InlineData("[A]\rx=1\r[B]\ry=2\r")]
    [InlineData("[A]\nx=1\n[B]\ny=2\n[a]\nX=3\nz=4\n")]
    [InlineData("[A]\nx=1\n[Broken\ny=2\n[C]\nz=3\n")]
    [InlineData("[A]\n;x=1\n#x\n#x=1\nno pair\n=2\n")]
    public void Sections_AreThoseOfTheParser(string text)
    {
        var expected = (IniSectionsDictionary)IniParser.ParseString(text);

        var actual = new CanonicalIniText(text);

        actual.NamesInOrder.Should().Equal(expected.NamesInOrder);
        foreach (var name in expected.NamesInOrder)
        {
            actual[name].EntriesInOrder().Should().Equal(((IniSectionDictionary)expected[name]).EntriesInOrder());
        }
    }

    [Fact]
    public void Constructor_KeyInFrontOfTheFirstHeader_ThrowsAsTheParserDoes()
    {
        var act = () => new CanonicalIniText("x=1\n[A]\n");

        act.Should().Throw<EdsParseException>().WithMessage("*outside of any section at line 1*");
    }

    [Theory]
    [InlineData("[A]\nx=1\n", "[B]\ny=1\n[a]\nx=1\n", true)]
    [InlineData("[A]\nx=1\n", "[A]\nx=2\n", false)]
    [InlineData("[A]\nx=1\n", "[A]\nx=10\n", false)]
    [InlineData("[A]\nx=1\n", "[B]\nx=1\n", false)]
    [InlineData("[B]\nx=1\n", "[A]\nx=1\n", false)]
    [InlineData("[A]\nx=1\n[A]\ny=1\n", "[A]\nx=1\n", false)]
    [InlineData("[A]\nx=1\n", "[A]\nx=1\n[A]\ny=1\n", false)]
    public void HasSameText_ComparesTheLinesBelowTheHeader(string first, string second, bool same)
        => new CanonicalIniText(first).HasSameText(new CanonicalIniText(second), "A").Should().Be(same);
}
