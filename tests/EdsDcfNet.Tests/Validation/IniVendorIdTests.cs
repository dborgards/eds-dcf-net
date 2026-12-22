namespace EdsDcfNet.Tests.IniValidation;

using EdsDcfNet.Validation;

/// <summary>MND006: a <c>[DeviceInfo]</c> whose vendor-ID is the placeholder 0.</summary>
public class IniVendorIdTests
{
    [Theory]
    [InlineData("0", CanOpenIniFormat.Eds)]
    [InlineData("0x0", CanOpenIniFormat.Eds)]
    [InlineData("0x00000000", CanOpenIniFormat.Eds)]
    [InlineData("0x00000000", CanOpenIniFormat.Dcf)]
    public void ValidateString_VendorIdZero_WarnsAtTheKey(string value, CanOpenIniFormat format)
    {
        var issue = PlaceholderIds(value, format).Should().ContainSingle().Which;

        issue.Severity.Should().Be(IniValidationSeverity.Warning);
        issue.Cause.Should().Be("MND006.vendor-id-zero");
        (issue.Section, issue.Key, issue.Value).Should().Be(("DeviceInfo", "VendorNumber", value));
        issue.Line.Should().BePositive();
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0x10")]
    [InlineData("0xFFFFFFFF")]
    public void ValidateString_VendorId_AtMinAndMaxValue_DoesNotWarn(string value) =>
        PlaceholderIds(value).Should().BeEmpty();

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0x100000000")]
    public void ValidateString_VendorIdEmptyOrMalformed_IsLeftToTheOtherRules(string value) =>
        PlaceholderIds(value).Should().BeEmpty();

    private static List<IniValidationIssue> PlaceholderIds(string value, CanOpenIniFormat format = CanOpenIniFormat.Eds)
    {
        var text = format == CanOpenIniFormat.Dcf ? CanOpenIniValidatorRuleSampleTests.Dcf() : CanOpenIniValidatorRuleSampleTests.Eds();
        text = text.Replace("VendorNumber=0x10", "VendorNumber=" + value);

        return CanOpenIniValidator.ValidateString(text, format).Where(i => i.Code == "MND006").ToList();
    }
}
