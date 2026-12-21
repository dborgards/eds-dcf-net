namespace EdsDcfNet.Tests.Utilities;

using EdsDcfNet.Utilities;

public class JsonTextTests
{
    [Fact]
    public void Parse_Scalars_ReturnsTypedValues()
    {
        JsonText.Parse("true").Should().Be(true);
        JsonText.Parse("false").Should().Be(false);
        JsonText.Parse("null").Should().BeNull();
        JsonText.Parse("\"a\"").Should().Be("a");
        JsonText.Parse(" -12.5e+3 ").Should().BeOfType<JsonNumber>().Which.Text.Should().Be("-12.5e+3");
    }

    [Fact]
    public void Parse_ObjectWithDuplicates_KeepsOrderAndDuplicates()
    {
        var obj = JsonText.Parse("{\"b\":1,\"a\":2,\"b\":3}").Should().BeOfType<JsonObject>().Subject;

        obj.Properties.Select(p => p.Key).Should().Equal("b", "a", "b");
        obj.TryGetLast("b", out var last).Should().BeTrue();
        ((JsonNumber)last!).Text.Should().Be("3");
        obj.TryGetLast("missing", out _).Should().BeFalse();
    }

    [Fact]
    public void Parse_NestedArrayAndEmptyContainers_Works()
    {
        var list = JsonText.Parse("[[], {}, [1, [2]]]").Should().BeOfType<List<object?>>().Subject;

        list.Should().HaveCount(3);
        list[0].Should().BeOfType<List<object?>>();
        list[1].Should().BeOfType<JsonObject>();
    }

    [Fact]
    public void Parse_CommentsAndTrailingCommas_AreIgnored()
    {
        var json = "// head\n{ /* c */ \"a\": [1, 2, /* x */ ], // tail\r\n \"b\": 1, }\n// end";

        var obj = JsonText.Parse(json).Should().BeOfType<JsonObject>().Subject;

        obj.Properties.Select(p => p.Key).Should().Equal("a", "b");
    }

    [Fact]
    public void Parse_LeadingBom_IsIgnored()
    {
        JsonText.Parse("\uFEFF{\"a\":true}").Should().BeOfType<JsonObject>();
    }

    [Fact]
    public void Parse_AllEscapes_AreDecoded()
    {
        var text = JsonText.Parse("\"\\\" \\\\ \\/ \\b \\f \\n \\r \\t \\u0041\\u00e9\\uD83D\\uDE00\"");

        text.Should().Be("\" \\ / \b \f \n \r \t A\u00e9\uD83D\uDE00");
    }

    [Fact]
    public void Parse_DepthAtLimit_Succeeds()
    {
        var json = new string('[', JsonText.MaxDepth) + new string(']', JsonText.MaxDepth);

        JsonText.Parse(json).Should().BeOfType<List<object?>>();
    }

    [Fact]
    public void Parse_DepthBeyondLimit_Throws()
    {
        var json = new string('[', JsonText.MaxDepth + 1) + new string(']', JsonText.MaxDepth + 1);

        var act = () => JsonText.Parse(json);

        act.Should().Throw<FormatException>().WithMessage("Invalid JSON: nesting is deeper than 64 (line 1, column 65).");
    }

    [Fact]
    public void Parse_ObjectDepthBeyondLimit_ThrowsAtOpeningBrace()
    {
        const string prefix = "{\"a\":";
        var json = string.Concat(Enumerable.Repeat(prefix, JsonText.MaxDepth)) + "{}"
            + new string('}', JsonText.MaxDepth);
        var act = () => JsonText.Parse(json);

        act.Should().Throw<FormatException>().WithMessage("Invalid JSON: nesting is deeper than 64 (line 1, column 321).");
    }

    [Theory]
    [InlineData("1E3")]
    [InlineData("1e-3")]
    public void Parse_NumberWithExponent_KeepsExactText(string json)
    {
        JsonText.Parse("\t" + json).Should().BeOfType<JsonNumber>().Which.Text.Should().Be(json);
    }

    [Theory]
    [InlineData('!')]
    [InlineData(':')]
    [InlineData('G')]
    [InlineData('g')]
    public void Parse_UnicodeEscapeWithInvalidDigit_ThrowsAtDigit(char digit)
    {
        var act = () => JsonText.Parse("\"\\u00" + digit + "0\"");

        act.Should().Throw<FormatException>().WithMessage("Invalid JSON: invalid \\u escape sequence (line 1, column 6).");
    }

    [Fact]
    public void Parse_Null_ThrowsArgumentNullException()
    {
        var act = () => JsonText.Parse(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("", "unexpected end of input", 1, 1)]
    [InlineData("   // only a comment", "unexpected end of input", 1, 21)]
    [InlineData("{", "unexpected end of input", 1, 2)]
    [InlineData("{\"a\":1", "unexpected end of input", 1, 7)]
    [InlineData("\r", "unexpected end of input", 2, 1)]
    [InlineData("[1", "unexpected end of input", 1, 3)]
    [InlineData("{\"a\"", "expected ':' after the property name", 1, 5)]
    [InlineData("{\"a\" 1}", "expected ':' after the property name", 1, 6)]
    [InlineData("{a:1}", "expected a property name", 1, 2)]
    [InlineData("{,}", "expected a property name", 1, 2)]
    [InlineData("[,]", "unexpected character ','", 1, 2)]
    [InlineData("{\"a\":1 \"b\":2}", "expected ',' or '}'", 1, 8)]
    [InlineData("[1 2]", "expected ',' or ']'", 1, 4)]
    [InlineData("{} x", "unexpected content after the root value", 1, 4)]
    [InlineData("{}\n\n  []", "unexpected content after the root value", 3, 3)]
    [InlineData("{}\r\n[]", "unexpected content after the root value", 2, 1)]
    [InlineData("{}\r[]", "unexpected content after the root value", 2, 1)]
    [InlineData("\"abc", "unterminated string", 1, 5)]
    [InlineData("\"a\\", "unterminated string", 1, 4)]
    [InlineData("\"a\nb\"", "control character in string", 1, 3)]
    [InlineData("\"\\x\"", "invalid escape sequence '\\x'", 1, 3)]
    [InlineData("\"\\u12G4\"", "invalid \\u escape sequence", 1, 6)]
    [InlineData("\"\\u12", "unterminated string", 1, 6)]
    [InlineData("/* open", "unterminated comment", 1, 8)]
    [InlineData("/ x", "unexpected character '/'", 1, 1)]
    [InlineData("/", "unexpected character '/'", 1, 1)]
    [InlineData("t", "unexpected character 't'", 1, 1)]
    [InlineData("tr", "unexpected character 't'", 1, 1)]
    [InlineData("tru", "unexpected character 't'", 1, 1)]
    [InlineData("f", "unexpected character 'f'", 1, 1)]
    [InlineData("fa", "unexpected character 'f'", 1, 1)]
    [InlineData("fal", "unexpected character 'f'", 1, 1)]
    [InlineData("fals", "unexpected character 'f'", 1, 1)]
    [InlineData("n", "unexpected character 'n'", 1, 1)]
    [InlineData("nu", "unexpected character 'n'", 1, 1)]
    [InlineData("nul", "unexpected character 'n'", 1, 1)]
    [InlineData("{\"a\":tru}", "unexpected character 't'", 1, 6)]
    [InlineData("[fals]", "unexpected character 'f'", 1, 2)]
    [InlineData("{\"a\":nul}", "unexpected character 'n'", 1, 6)]
    [InlineData("-", "invalid number", 1, 2)]
    [InlineData("1.", "invalid number", 1, 3)]
    [InlineData("1e", "invalid number", 1, 3)]
    [InlineData("01", "unexpected content after the root value", 1, 2)]
    [InlineData("+1", "unexpected character '+'", 1, 1)]
    public void Parse_InvalidText_ThrowsWithPosition(string json, string reason, int line, int column)
    {
        var act = () => JsonText.Parse(json);

        act.Should().Throw<FormatException>()
            .WithMessage("Invalid JSON: " + reason + " (line " + line + ", column " + column + ").");
    }
}
