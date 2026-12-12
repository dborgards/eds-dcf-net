namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniCia408BoundaryTests
{
    [Theory]
    [InlineData("6300", "4", "PRF003")]
    [InlineData("6300", "255", "PRF003")]
    [InlineData("1029", "3", "PRF002")]
    [InlineData("1029", "255", "PRF002")]
    public void ValidateString_ExplicitCount_DoesNotMaskExcessCompactMembers(string section, string compact, string code)
    {
        var entries = Core();
        if (section == "1029")
        {
            entries[section] = "[1029]\nObjectType=8\nDataType=5\nAccessType=rw\nDefaultValue=1\n";
            Add(entries, "1029sub0", 5, "ro", "2", 0);
        }
        Set(entries, section, "CompactSubObj", compact);
        foreach (var format in new[] { CanOpenIniFormat.Eds, CanOpenIniFormat.Dcf })
        {
            var issue = Check(Text(entries), format)
                .Should().ContainSingle(i => i.Code == code && i.Section == section && i.Key == "CompactSubObj").Which;
            issue.Value.Should().Be(compact);
            issue.Line.Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public void ValidateString_PartiallyCompactErrorArray_AllowsExplicitCompletion()
    {
        var entries = Core();
        entries["1029"] = "[1029]\nObjectType=8\nCompactSubObj=1\nDataType=5\nAccessType=rw\nDefaultValue=1\n";
        Add(entries, "1029sub0", 5, "ro", "2", 0);
        Add(entries, "1029sub2", 5, "rw", "1", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "1029sub0", "DefaultValue", "3");
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF003" && i.Section == "1029sub0");
    }

    [Theory]
    [InlineData(CanOpenIniFormat.Eds)]
    [InlineData(CanOpenIniFormat.Dcf)]
    public void ValidateString_CompactIdentity_ResolvesRequiredMembersAndOverrides(CanOpenIniFormat format)
    {
        var entries = Core();
        Drop(entries, "1018");
        entries["1018"] = "[1018]\nObjectType=9\nCompactSubObj=3\nDataType=7\nAccessType=ro\nDefaultValue=0\n";
        Check(Text(entries), format).Should().BeEmpty();
        Set(entries, "1018", "CompactSubObj", "2");
        Check(Text(entries), format).Should().ContainSingle().Which.Message.Should().Contain("sub-index 3");
        Add(entries, "1018sub3", 7, "ro", "0", 0);
        Check(Text(entries), format).Should().BeEmpty();
        Set(entries, "1018sub3", "DataType", "5");
        Check(Text(entries), format).Should().ContainSingle().Which.Section.Should().Be("1018sub3");
    }

    [Fact]
    public void ValidateString_AbsentAccessAndOptionalValues_ReportOnlyTheMissingAccess()
    {
        var entries = Core();
        Set(entries, "6042", "AccessType", null);
        Set(entries, "6042", "DefaultValue", null);
        Set(entries, "6300sub0", "DefaultValue", null);
        var issue = Check(Text(entries)).Should().ContainSingle().Which;
        issue.Section.Should().Be("6042");
        issue.Key.Should().Be("AccessType");
    }

    [Fact]
    public void ValidateString_ErrorMembersWithoutOptionalDefaults_DoNotInventConfiguredValues()
    {
        var entries = Core();
        entries["1029"] = "[1029]\nObjectType=8\nSubNumber=3\n";
        Add(entries, "1029sub0", 5, "ro", null, 0);
        Add(entries, "1029sub1", 5, "rw", null, 0);
        Add(entries, "1029sub2", 5, "rw", null, 0);
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove("1029sub0");
        Check(Text(entries)).Should().ContainSingle().Which.Code.Should().Be("PRF001");
    }

    [Theory]
    [InlineData("0x60810198")]
    [InlineData("0x20000198")]
    public void ValidateString_MixedOrUnspecifiedDeviceKind_HasNoInventedLocalSourceDefault(string type)
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", type);
        Add(entries, "6044", 7, "rw", "0", 1);
        Add(entries, "6045", 7, "ro", null, 1);
        Add(entries, "604F", 2, "ro", "1", 0);
        IniCia408ProcessTests.AddProcess(entries, "6480");
        Check(Text(entries)).Should().NotContain(i => i.Code == "PRF002" && i.Section == "604F");
    }

    [Fact]
    public void ValidateString_CompactProcessRecord_ChecksGeneratedMembersAndExplicitOverrides()
    {
        var entries = Core();
        Drop(entries, "6300");
        entries["6300"] = "[6300]\nObjectType=9\nCompactSubObj=1\nDataType=3\nAccessType=rw\nPDOMapping=0\nDefaultValue=0\n";
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6300", "CompactSubObj", "2");
        Check(Text(entries)).Should().ContainSingle().Which.Key.Should().Be("DataType");
        Add(entries, "6300sub2", 5, "ro", null, 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6300", "CompactSubObj", "3");
        Check(Text(entries)).Should().ContainSingle().Which.Key.Should().Be("DataType");
        Add(entries, "6300sub3", 2, "rw", "0", 0);
        Check(Text(entries)).Should().BeEmpty();
        Set(entries, "6300sub3", "DefaultValue", "1");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("6300sub3");
    }

    [Theory]
    [InlineData("4")]
    [InlineData("255")]
    public void ValidateString_CompactProcessCountAboveThree_ReportsTemplateLocation(string count)
    {
        var entries = Core();
        Drop(entries, "6300");
        entries["6300"] = "[6300]\nObjectType=9\nCompactSubObj=" + count + "\nDataType=3\nAccessType=rw\nDefaultValue=0\n";
        Check(Text(entries)).Should().Contain(i => i.Code == "PRF003" && i.Section == "6300" && i.Key == "CompactSubObj");
    }

    [Fact]
    public void ValidateString_ConfiguredErrorCount_MustRemainTwo()
    {
        var entries = Core();
        entries["1029"] = "[1029]\nObjectType=8\nSubNumber=3\n";
        Add(entries, "1029sub0", 5, "ro", "2", 0);
        Add(entries, "1029sub1", 5, "rw", "1", 0);
        Add(entries, "1029sub2", 5, "rw", "1", 0);
        Set(entries, "1029sub0", "ParameterValue", "3");
        Check(Text(entries), CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Code.Should().Be("PRF003");
    }

    [Fact]
    public void ValidateString_WideValve_DoesNotGainDriveDeviceModes()
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", "0x40800198");
        Set(entries, "6042", "DefaultValue", "3");
        Add(entries, "6044", 7, "rw", "0", 1);
        Add(entries, "6045", 7, "ro", null, 1);
        Drop(entries, "6300");
        Record(entries, "6308", 4, "rw", "0");
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("6042");
    }

    [Theory]
    [InlineData("2")]
    [InlineData("02")]
    public void ValidateString_CompactDcfErrorValue_UsesConfiguredListAndLocation(string key)
    {
        var entries = Core();
        entries["1029"] = "[1029]\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=rw\nPDOMapping=0\nDefaultValue=1\n";
        var text = Text(entries) + "\n[1029Value]\nNrOfEntries=1\n" + key + "=3\n";
        Check(text).Should().BeEmpty();
        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        issue.Code.Should().Be("PRF003");
        issue.Section.Should().Be("1029Value");
        issue.Key.Should().Be(key);
    }

    [Fact]
    public void ValidateString_CompactErrorBehavior_UsesTemplateAndExplicitOverrides()
    {
        var entries = Core();
        entries["1029"] = "[1029]\nObjectType=8\nCompactSubObj=2\nDataType=5\nAccessType=rw\nPDOMapping=0\nDefaultValue=1\n";
        Check(Text(entries)).Should().BeEmpty();
        Add(entries, "1029sub2", 5, "rw", "0", 0);
        Check(Text(entries)).Should().ContainSingle().Which.Section.Should().Be("1029sub2");
        entries.Remove("1029sub2");
        Set(entries, "1029", "DefaultValue", "0");
        Check(Text(entries)).Count(i => i.Code == "PRF002" && i.Section == "1029" && i.Key == "DefaultValue").Should().Be(1);
    }

    [Fact]
    public void ValidateString_MixedLogicalDevices_DoNotShareFunctionBitsOrShiftNodeObjects()
    {
        var entries = Shift(Core(), 0x800);
        Set(entries, "1000", "DefaultValue", "0xFFFF0191");
        Add(entries, "67FF", 7, "ro", "0x00010191", 0);
        Add(entries, "6FFF", 7, "ro", "0x20800198", 0);
        entries["6000"] = Array("6000", 5, "ro");
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove("6840");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("6840");
    }

    [Fact]
    public void ValidateString_LogicalDeviceOffset_AtMaxValue()
    {
        var entries = Shift(Core(), 0x3800);
        Set(entries, "1000", "DefaultValue", "0xFFFF0198");
        for (var slot = 0; slot < 8; slot++)
        {
            var shifted = Shift(Core(), slot * 0x800);
            foreach (var item in shifted.Where(e => e.Key != "1000" && !e.Key.StartsWith("1018", StringComparison.Ordinal)))
                entries[item.Key] = item.Value;
            Add(entries, (0x67FF + slot * 0x800).ToString("X", CultureInfo.InvariantCulture), 7, "ro", "0x20800198", 0);
        }
        Check(Text(entries)).Should().BeEmpty();
        entries.Remove("9841");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("9841");
    }

    [Fact]
    public void ValidateString_Multiple408Devices_ReportNodeDefectOnce()
    {
        var entries = Core();
        foreach (var item in Shift(Core(), 0x800).Where(e => e.Key != "1000" && !e.Key.StartsWith("1018", StringComparison.Ordinal)))
            entries[item.Key] = item.Value;
        Set(entries, "1000", "DefaultValue", "0xFFFF0198");
        Add(entries, "67FF", 7, "ro", "0x20800198", 0);
        Add(entries, "6FFF", 7, "ro", "0x20800198", 0);
        entries.Remove("1018sub2");
        Check(Text(entries)).Should().ContainSingle().Which.Message.Should().Contain("1018");
    }

    [Fact]
    public void ValidateString_ProfileListPlacement_IsChecked()
        => Check(Text(Core()).Replace("OptionalObjects", "MandatoryObjects"))
            .Should().Contain(i => i.Code == "PRF002" && i.Section == "6040");

    [Fact]
    public void ValidateString_DefaultAndValidatedWriting_KeepTheProfilePassOptIn()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", "cia408-valve.eds");
        var options = new CanOpenIniValidationOptions { IncludeProfileValidation = true, IncludeModelValidation = true, IncludeReaderDiagnostics = true };
        CanOpenIniValidator.ValidateFile(path, CanOpenIniFormat.Eds, options).Should().BeEmpty();
        var eds = CanOpenFile.Eds.ReadFile(path);
        foreach (var writeOptions in new[] { CanOpenWriteOptions.Default, CanOpenWriteOptions.Validated })
        {
            var rewritten = CanOpenFile.Eds.WriteToString(eds, writeOptions);
            CanOpenIniValidator.ValidateString(rewritten, CanOpenIniFormat.Eds, null, options).Should().BeEmpty();
        }
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 1, new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc));
        dcf.FileInfo.ModificationTime = "10:00AM";
        dcf.FileInfo.ModificationDate = "12-12-2026";
        dcf.FileInfo.ModifiedBy = "Profile test";
        var text = CanOpenFile.Dcf.WriteToString(dcf, CanOpenWriteOptions.Validated);
        CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Dcf, null, options).Should().BeEmpty();
        eds.ObjectDictionary.Objects.Remove(0x6040);
        eds.ObjectDictionary.OptionalObjects.Remove(0x6040);
        var incomplete = CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated);
        CanOpenIniValidator.ValidateString(incomplete, CanOpenIniFormat.Eds).Should().NotContain(i => i.Code.StartsWith("PRF", StringComparison.Ordinal));
        Check(incomplete).Should().Contain(i => i.Code == "PRF001");
    }

    [Fact]
    public void Check_CancellationAfterSelection_Stops408Pass()
    {
        using var cts = new CancellationTokenSource();
        var issues = new List<IniValidationIssue>();
        var document = RawIniDocument.Parse(new StringReader(Text(Core())), "cancel.eds", issues, CancellationToken.None);
        var checker = new Cia408ProfileChecker(new ProfileCheckContext("cancel.eds", document, false, issues, cts.Token));
        cts.Cancel();
        var act = () => checker.Check(0x2080, 0, document.Get("1000"));
        act.Should().Throw<OperationCanceledException>();
    }

    private static Dictionary<string, string> Shift(Dictionary<string, string> source, int offset)
    {
        var result = new Dictionary<string, string>();
        foreach (var entry in source)
        {
            var index = int.Parse(entry.Key[..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var key = index >= 0x6000 ? (index + offset).ToString("X", CultureInfo.InvariantCulture) + entry.Key[4..] : entry.Key;
            result[key] = entry.Value.Replace("[" + entry.Key + "]", "[" + key + "]");
        }
        return result;
    }
}
