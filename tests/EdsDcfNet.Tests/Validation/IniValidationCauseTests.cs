namespace EdsDcfNet.Tests.IniValidation;

using EdsDcfNet.Validation;

public class IniValidationCauseTests
{
    [Theory]
    [InlineData("[DeviceInfo]\nGranularity=256", "MND003.unsigned8")]
    [InlineData("[DeviceInfo]\nNrOfTxPDO=65536", "MND003.unsigned16")]
    [InlineData("[DeviceInfo]\nVendorNumber=4294967296", "MND003.unsigned32")]
    [InlineData("[DeviceInfo]\nGroupMessaging=2", "MND003.boolean")]
    [InlineData("[DeviceInfo]\nNrOfRxPDO=0\n[1400]", "MND005.pdo-count")]
    [InlineData("[MandatoryObjects]\n1=0x1000", "LST001.count-missing")]
    [InlineData("[2000]\nObjectType=abc", "OBJ001.invalid-number")]
    [InlineData("[2000]\nCompactSubObj=1", "OBJ006.compact-on-scalar")]
    [InlineData("[2000]\nObjectType=8\nCompactSubObj=1\nSubNumber=2\n[2000sub3]", "OBJ006.sub-number-too-small")]
    [InlineData("[2000]\nSubNumber=256", "OBJ009.sub-number-invalid")]
    [InlineData("[2000]\nCompactSubObj=256", "OBJ009.compact-count-invalid")]
    [InlineData("[2000]\nDataType=5\nAccessType=bad", "OBJ005.access-invalid")]
    [InlineData("[2000]\nDataType=5\nDefaultValue=$NODEID+", "FRM001.syntax")]
    [InlineData("[2000]\nDataType=5\nDefaultValue=08", "VAL001.invalid-octal-digit")]
    [InlineData("[2000]\nDataType=8\nDefaultValue=abc", "VAL001.invalid-typed-value")]
    [InlineData("[2000]\nDataType=5\nDefaultValue=000", "VAL005.octal-literal")]
    [InlineData("[2000]\nDataType=9\nHighLimit=abc", "VAL006.non-numeric-limits")]
    public void ValidateString_InvalidSource_IdentifiesCause(string source, string cause)
    {
        var issues = CanOpenIniValidator.ValidateString(source, CanOpenIniFormat.Eds);

        issues.Should().Contain(i => i.Cause == cause && i.Code == cause.Substring(0, 6));
    }

    [Theory]
    [InlineData("0", "11", "VAL003.below-minimum", "VAL004.above-maximum")]
    [InlineData("11", "0", "VAL003.above-maximum", "VAL004.below-minimum")]
    public void ValidateString_OutsideLimits_DistinguishesDefaultFromConfiguredValue(
        string factory, string configured, string defaultCause, string configuredCause)
    {
        var text = "[2000]\nDataType=5\nAccessType=rw\nLowLimit=1\nHighLimit=10\n"
            + "DefaultValue=" + factory + "\nParameterValue=" + configured;

        var issues = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Dcf);

        issues.Should().Contain(i => i.Key == "DefaultValue" && i.Cause == defaultCause);
        issues.Should().Contain(i => i.Key == "ParameterValue" && i.Cause == configuredCause);
    }

    [Fact]
    public void ValidateString_CompactOverrides_ReportBothLimitDirections()
    {
        const string text = "[2000]\nObjectType=8\nDataType=5\nAccessType=rw\nCompactSubObj=2\n"
            + "LowLimit=1\nHighLimit=10\n[2000Value]\nNrOfEntries=2\n1=0\n2=11";

        var issues = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Dcf);

        issues.Should().Contain(i => i.Key == "1" && i.Cause == "VAL004.below-minimum");
        issues.Should().Contain(i => i.Key == "2" && i.Cause == "VAL004.above-maximum");
    }

    [Theory]
    [InlineData("1A00", "0x00050010", "", "PDO002.dummy-in-tpdo", "PDO003.dummy-length")]
    [InlineData("1600", "0x20000010", "ObjectType=8\nCompactSubObj=1", "PDO002.rpdo-read-only", "PDO003.compact-count-length")]
    [InlineData("1600", "0x20000008", "AccessType=rwr", "PDO002.rpdo-process-input", "PDO002.not-mappable")]
    [InlineData("1A00", "0x20000008", "AccessType=wo", "PDO002.tpdo-write-only", "PDO002.not-mappable")]
    [InlineData("1A00", "0x20000008", "AccessType=rww", "PDO002.tpdo-process-output", "PDO002.not-mappable")]
    public void ValidateString_MappingWithTwoProblems_DistinguishesBoth(
        string index, string mapping, string attributes, string first, string second)
    {
        var text = "[2000]\nDataType=5\n" + attributes + "\n[" + index + "]\n"
            + "ObjectType=8\nDataType=7\nCompactSubObj=1\nDefaultValue=" + mapping;

        var issues = CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds);

        issues.Select(i => i.Cause).Should().Contain(new[] { first, second });
    }
}
