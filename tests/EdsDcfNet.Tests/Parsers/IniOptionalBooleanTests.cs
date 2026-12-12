namespace EdsDcfNet.Tests.Parsers;

using EdsDcfNet.Parsers;

public sealed class IniOptionalBooleanTests
{
    [Fact]
    public void ParseOptionalBoolean_MissingSection_LeavesDeclarationUnspecified()
    {
        var sections = IniParser.ParseString("");
        IniKeyTokens.ParseOptionalBoolean(sections, "2000", "SRDOMapping").Should().BeNull();
    }
}
