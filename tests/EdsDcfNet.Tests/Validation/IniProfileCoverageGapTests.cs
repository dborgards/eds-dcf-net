namespace EdsDcfNet.Tests;

using System.Reflection;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniProfileCoverageGapTests
{
    [Theory]
    [InlineData("abc", "def")]
    [InlineData("abc", "9")]
    public void SameValue_NonNumericLiteralType_IsNotEqual(string actual, string expected)
    {
        ProfileCheckContext.SameValue(actual, expected, 9).Should().BeFalse();
        ProfileCheckContext.SameValue("1", expected, 9).Should().BeFalse();
    }

    [Fact]
    public void ValidateString_DcfWithoutControlMode_ReportsCoverageGapWithoutConfiguration()
    {
        var entries = Core();
        Drop(entries, "6043");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().Contain(i => i.Code == "PRF004");
    }

    [Fact]
    public void CheckValue_DefaultWithoutCatalogueDataType_SkipsTheDefaultComparison()
    {
        // Every catalogue entry with a fixed default also declares its data type, so this
        // guard is only reachable with a definition built directly.
        var issues = new List<IniValidationIssue>();
        using var reader = new StringReader("[6200sub1]\nDefaultValue=5\n");
        var document = RawIniDocument.Parse(reader, "profile.eds", issues, CancellationToken.None);
        var context = new ProfileCheckContext("profile.eds", document, false, issues, CancellationToken.None);
        var checker = new Cia401ProfileChecker(context);
        var definition = new ProfileObject(0x6200, 1, true, null, "rw", "0");
        var method = typeof(Cia401ProfileChecker).GetMethod("CheckValue", BindingFlags.Instance | BindingFlags.NonPublic)!;

        method.Invoke(checker, new object?[] { definition, document.Get("6200sub1"), 1, false });

        issues.Should().NotContain(i => i.Key == "DefaultValue");
    }
}
