namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;

public sealed class IniProfileValidationTests
{
    private static readonly CanOpenIniValidationOptions Profiles = new() { IncludeProfileValidation = true };

    [Fact]
    public void ValidateString_DefaultOptions_KeepProfilePassOff()
    {
        CanOpenIniValidator.ValidateString(Device("0x00010191"), CanOpenIniFormat.Eds)
            .Should().NotContain(i => i.Code.StartsWith("PRF", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_DeclaredInputsWithoutObject_ReportsMissingObjectWithLocation()
    {
        var issue = Check(Device("0x00010191")).Should().ContainSingle(i => i.Code == "PRF001").Which;
        issue.File.Should().Be("profile.eds");
        issue.Line.Should().BeGreaterThan(0);
        issue.Message.Should().Contain("6000");
        issue.Severity.Should().Be(IniValidationSeverity.Warning);
    }

    [Theory]
    [InlineData("0x00010191", "6000", 5, "ro", null)]
    [InlineData("0x00020191", "6200", 5, "rw", "0")]
    [InlineData("0x00080191", "6411", 3, "rw", "0")]
    public void ValidateString_MinimalFunctionBlock_HasNoProfileFindings(
        string type, string index, int dataType, string access, string? defaultValue)
    {
        Check(Device(type, Array(index, dataType, access, defaultValue))).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_AnalogInputs_RequireInterruptEnable()
    {
        var text = Device("0x00040191", Array("6401", 3, "ro"));
        Check(text).Should().ContainSingle(i => i.Code == "PRF001" && i.Message.Contains("6423", StringComparison.Ordinal));
        Check(Device("0x00040191", Array("6401", 3, "ro"), Scalar("6423", 1, "rw", "0", 0)))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("DataType=5", "DataType=6", "DataType")]
    [InlineData("AccessType=ro", "AccessType=rw", "AccessType")]
    [InlineData("PDOMapping=1", "PDOMapping=0", "PDOMapping")]
    [InlineData("ObjectType=8", "ObjectType=9", "ObjectType")]
    public void ValidateString_WrongProfileAttribute_ReportsAttribute(string oldText, string newText, string key)
    {
        var text = Device("0x00010191", Array("6000", 5, "ro").Replace(oldText, newText));
        Check(text).Should().Contain(i => i.Code == "PRF002" && i.Key == key && i.Line > 0);
    }

    [Fact]
    public void ValidateString_FixedDefault_UsesDefaultNotConfiguredValue()
    {
        var output = Array("6200", 5, "rw", "0") + "ParameterValue=42\n";
        Check(Device("0x00020191", output), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(Device("0x00020191", Array("6200", 5, "rw", "1")))
            .Should().Contain(i => i.Code == "PRF002" && i.Key == "DefaultValue");
    }

    [Fact]
    public void ValidateString_RelatedCountMismatch_ReportsCoherence()
    {
        Check(Device("0x00010191", Array("6000", 5, "ro"), Array("6002", 5, "rw", "0", 2)))
            .Should().Contain(i => i.Code == "PRF003" && i.Message.Contains("6000", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_ObjectWithoutFunctionBit_ReportsCoherence()
    {
        Check(Device("0x00020191", Array("6000", 5, "ro"), Array("6200", 5, "rw", "0")))
            .Should().Contain(i => i.Code == "PRF003" && i.Message.Contains("6000", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("408")]
    [InlineData("65535")]
    [InlineData("0")]
    [InlineData("invalid")]
    public void ValidateString_UnsupportedOrUnresolvedProfile_ReportsCoverageGap(string type)
    {
        Check(Device(type)).Should().Contain(i => i.Code == "PRF004");
    }

    [Fact]
    public void ValidateString_Override_EnablesPassAndReportsConflictingDeclaration()
    {
        var options = new CanOpenIniValidationOptions { ProfileNumberOverride = 401 };
        var issues = CanOpenIniValidator.ValidateString(Device("0x00010198"), CanOpenIniFormat.Eds, "profile.eds", options);
        issues.Should().Contain(i => i.Code == "PRF001" && i.Message.Contains("6000", StringComparison.Ordinal));
        issues.Should().Contain(i => i.Code == "PRF003");
    }

    [Fact]
    public void ValidateString_MultipleLogicalDevices_ChecksEachOffsetAndReportsUnsupportedProfile()
    {
        var text = Device("0xFFFF0191", Scalar("67FF", 7, "ro", "0x00010191", 0),
            Array("6000", 5, "ro"), Scalar("6FFF", 7, "ro", "0x00020191", 0),
            Scalar("77FF", 7, "ro", "408", 0));
        var issues = Check(text);
        issues.Should().Contain(i => i.Code == "PRF001" && i.Message.Contains("6A00", StringComparison.Ordinal));
        issues.Should().Contain(i => i.Code == "PRF004" && i.Section == "77FF");
        issues.Should().NotContain(i => i.Code == "PRF001" && i.Message.Contains("6000", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_CompactArray_UsesGeneratedEntryAttributes()
    {
        const string input = "[6000]\nParameterName=Inputs\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=ro\nPDOMapping=1\n";
        Check(Device("0x00010191", input)).Should().BeEmpty();
        Check(Device("0x00010191", input.Replace("DataType=5", "DataType=6")))
            .Should().Contain(i => i.Code == "PRF002" && i.Key == "DataType");
    }

    [Fact]
    public void ValidateString_ProfileSeverityOverrides_ApplyAfterPass()
    {
        var options = new CanOpenIniValidationOptions
        {
            IncludeProfileValidation = true,
            SeverityOverrides = new Dictionary<string, IniValidationSeverity?> { ["prf001"] = IniValidationSeverity.Error },
        };
        CanOpenIniValidator.ValidateString(Device("0x00010191"), CanOpenIniFormat.Eds, "profile.eds", options)
            .Should().Contain(i => i.Code == "PRF001" && i.Severity == IniValidationSeverity.Error);
    }

    [Fact]
    public void ValidateString_CancelledProfilePass_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var act = () => CanOpenIniValidator.ValidateString(Device("0x00010191"), CanOpenIniFormat.Eds, null, Profiles, cts.Token);
        act.Should().Throw<OperationCanceledException>();
    }

    internal static string Device(string type, params string[] objects)
    {
        var text = Scalar("1000", 7, "ro", type, 0) + "\n[OptionalObjects]\nSupportedObjects="
            + objects.Length.ToString(CultureInfo.InvariantCulture) + "\n";
        for (var n = 0; n < objects.Length; n++)
            text += (n + 1).ToString(CultureInfo.InvariantCulture) + "=0x" + objects[n][1..objects[n].IndexOf(']')] + "\n";
        return text + "\n" + string.Join("\n", objects);
    }

    internal static string Array(string index, int type, string access, string? value = null, int count = 1)
    {
        var result = "[" + index + "]\nParameterName=Array\nObjectType=8\nSubNumber="
            + (count + 1).ToString(CultureInfo.InvariantCulture) + "\n";
        result += Scalar(index + "sub0", 5, "ro", count.ToString(CultureInfo.InvariantCulture), 0);
        for (var sub = 1; sub <= count; sub++)
            result += Scalar(index + "sub" + sub.ToString("X", CultureInfo.InvariantCulture), type, access, value, 1);
        return result;
    }

    internal static string Scalar(string section, int type, string access, string? value, int mapping)
        => "[" + section + "]\nParameterName=Entry\nObjectType=7\nDataType=" + type.ToString(CultureInfo.InvariantCulture)
            + "\nAccessType=" + access + "\nPDOMapping=" + mapping.ToString(CultureInfo.InvariantCulture)
            + (value is null ? "\n" : "\nDefaultValue=" + value + "\n");

    internal static IniValidationIssue[] Check(string text, CanOpenIniFormat format = CanOpenIniFormat.Eds)
        => CanOpenIniValidator.ValidateString(text, format, "profile.eds", Profiles)
            .Where(i => i.Code.StartsWith("PRF", StringComparison.Ordinal)).ToArray();
}
