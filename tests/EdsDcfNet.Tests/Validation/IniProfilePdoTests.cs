namespace EdsDcfNet.Tests;

using System.Globalization;
using AwesomeAssertions;
using EdsDcfNet.Validation;
using Xunit;
using static EdsDcfNet.Tests.IniCia408ProfileTests;
using static EdsDcfNet.Tests.IniProfileValidationTests;

public sealed class IniProfilePdoTests
{
    [Theory]
    [InlineData("1600", "0x62000108", "0x62020108", "1600sub1")]
    [InlineData("1A00", "0x60000208", "0x60020108", "1A00sub2")]
    public void ValidateString_Cia401PolarityInsteadOfProcessData_ReportsFactoryWord(
        string index, string expected, string actual, string section)
    {
        var mapping = index == "1600" ? Mapping(index, expected) : Mapping(index, "0x60000108", expected);
        var original = Digital(mapping);
        Check(original).Should().BeEmpty();

        var changed = original.Replace(expected, actual);
        AssertNoGenericPdoError(changed);
        var issue = Check(changed).Should().ContainSingle().Which;
        AssertWord(issue, changed, section, expected, actual);
    }

    [Theory]
    [InlineData("1601", "0x60400010", "0x63000110", "0x63800110")]
    [InlineData("1A01", "0x60410010", "0x63010110", "0x63810110")]
    public void ValidateString_PqValveSwappedProcessValues_ReportsBothFactoryWords(
        string index, string first, string second, string third)
    {
        Check(Valve(Mapping(index, first, second, third))).Should().BeEmpty();

        var changed = Valve(Mapping(index, first, third, second));
        AssertNoGenericPdoError(changed);
        var issues = Check(changed);
        issues.Should().HaveCount(2);
        AssertWord(issues[0], changed, index + "sub2", second, third);
        AssertWord(issues[1], changed, index + "sub3", third, second);
    }

    [Fact]
    public void ValidateString_Cia401ManufacturerMapping_SkipsGenericLayout()
    {
        var text = Digital(Mapping("1A00", "0x60000108", "0x60020108"), "0x00830191");
        Check(text).Should().BeEmpty();
    }

    [Theory]
    [InlineData("1600", "0x62000808")]
    [InlineData("1A00", "0x60000808")]
    [InlineData("1601", "0x64110410")]
    [InlineData("1A01", "0x64010410")]
    [InlineData("1602", "0x64110810")]
    [InlineData("1A02", "0x64010810")]
    [InlineData("1603", "0x64110C10")]
    [InlineData("1A03", "0x64010C10")]
    public void ValidateString_LastEntryOfEachGenericMapping_AtMaxValue(string index, string expected)
    {
        // The other active entries omit their optional DefaultValue.
        var words = new string?[index.EndsWith("0", StringComparison.Ordinal) ? 8 : 4];
        words[^1] = Convert.ToUInt32(expected, 16).ToString(CultureInfo.InvariantCulture);
        string Description() => Device("0x000F0191", Array("6200", 5, "rw", "0", 8), Array("6000", 5, "ro", count: 8),
            Array("6401", 3, "ro", count: 12), Scalar("6423", 1, "rw", "0", 0), Array("6411", 3, "rw", "0", 12),
            Mapping(index, words));
        Check(Description()).Should().BeEmpty();

        words[^1] = "0xFFFFFFFF";
        Check(Description()).Should().ContainSingle().Which.Message.Should().Contain(expected);
    }

    [Theory]
    [InlineData("1600", "0")]
    [InlineData("1A00", "9")]
    [InlineData("1601", "5")]
    [InlineData("1A03", "255")]
    public void ValidateString_Cia401CountOutsideFactoryRange_ReportsSubZero(string index, string count)
    {
        var pdo = Mapping(index, (string?)null).Replace("DefaultValue=1\n", "DefaultValue=" + count + "\n");
        var issue = Check(Device("0x000F0191", pdo)).Should().ContainSingle(i => i.Code == "PRF002").Which;
        issue.Section.Should().Be(index + "sub0");
        issue.Key.Should().Be("DefaultValue");
    }

    [Fact]
    public void ValidateString_OversizedAnalogMapping_OnlyChecksWordsThatFitInThePdo()
    {
        var mapping = Mapping("1601", "0x64110110", "0x64110210", "0x64110310", "0x64110110", "0x64110110");
        var text = Device("0x00080191", Array("6411", 3, "rw", "0", 5), mapping);

        Check(text).Select(i => i.Section).Should().Equal("1601sub0", "1601sub4");
    }

    [Fact]
    public void ValidateString_OnlyActiveFactoryEntriesOfGenericPdos_AreCompared()
    {
        var active = Mapping("1A00", "0x60000108", "0x60020108").Replace("DefaultValue=2\n", "DefaultValue=1\n");
        Check(Digital(active)).Should().BeEmpty();
        Check(Digital(Mapping("1604", "0x62020108"))).Should().BeEmpty();
        Check(Digital(Mapping("1A00", "0x60020108").Replace("DefaultValue=1\n", ""))).Should().BeEmpty();
    }

    [Theory]
    [InlineData(401)]
    [InlineData(408)]
    public void ValidateString_ProfileOverrideWithoutDeviceType_DoesNotInferMappingCapabilities(ushort profile)
    {
        var mapping = profile == 401
            ? Mapping("1600", "0x62020108")
            : Scalar("6043", 2, "ro", "5", 0) + Mapping("1600", "0x60400010", "0x63800110", "0x63000110");
        var options = new CanOpenIniValidationOptions { ProfileNumberOverride = profile };

        var issues = CanOpenIniValidator.ValidateString(mapping, CanOpenIniFormat.Eds, "profile.eds", options);

        issues.Should().Contain(i => i.Code == "PRF004" && i.Message.Contains("1000h", StringComparison.Ordinal));
        issues.Should().NotContain(i => i.Code == "PRF002" && i.Section != null && i.Section.StartsWith("1600", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_DcfWithoutFactoryDeviceType_UsesDeclaredFunctionsForMapping()
    {
        var text = Digital(Mapping("1600", "0x62020108"))
            .Replace("DefaultValue=0x00030191", "ParameterValue=0x00030191");

        var issue = Check(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        AssertWord(issue, text, "1600sub1", "0x62000108", "0x62020108");
    }

    [Fact]
    public void ValidateString_InvalidFactoryDeviceType_DoesNotInheritConfiguredMappingFlags()
    {
        var text = Digital(Mapping("1600", "0x62020108"), "invalid\nParameterValue=0x00030191");

        Check(text, CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_DcfRemapping_NeitherCreatesNorHidesFactoryFindings()
    {
        var good = Mapping("1600", "0x62000108")
            .Replace("DefaultValue=1\n", "DefaultValue=1\nParameterValue=0\n") + "ParameterValue=0x62020108\n";
        Check(Digital(good), CanOpenIniFormat.Dcf).Should().BeEmpty();

        var bad = good.Replace("DefaultValue=0x62000108", "DefaultValue=0x62020108")
            + "[1600Value]\nNrOfEntries=1\n1=0x62000108\n";
        var issue = Check(Digital(bad), CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        AssertWord(issue, Digital(bad), "1600sub1", "0x62000108", "0x62020108");
    }

    [Fact]
    public void ValidateString_DcfDeviceType_UsesFactoryMappingFlagForFactoryWords()
    {
        var mapping = Mapping("1600", "0x62020108");
        var vendor = Digital(mapping, "0x00830191\nParameterValue=0x00030191");
        Check(vendor, CanOpenIniFormat.Dcf).Should().BeEmpty();

        var generic = Digital(mapping, "0x00030191\nParameterValue=0x00830191");
        var issue = Check(generic, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
        AssertWord(issue, generic, "1600sub1", "0x62000108", "0x62020108");
    }

    [Fact]
    public void ValidateString_DcfWithoutFactoryWord_DoesNotTreatConfiguredSlotAsDefault()
    {
        var mapping = Mapping("1600", (string?)null) + "ParameterValue=0x62020108\n";
        Check(Digital(mapping), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Check(Digital(mapping.Replace("ParameterValue", "DefaultValue")), CanOpenIniFormat.Dcf)
            .Should().ContainSingle().Which.Section.Should().Be("1600sub1");
    }

    [Fact]
    public void ValidateString_CompactDefaults_RespectExplicitOverridesAndTemplateLocations()
    {
        const string compact = "[1A00]\nObjectType=9\nCompactSubObj=2\nDataType=7\nAccessType=rw\nDefaultValue=0x60000108\n";
        var issue = Check(Digital(compact)).Should().ContainSingle().Which;
        issue.Section.Should().Be("1A00");
        issue.Message.Should().Contain("0x60000208");
        Check(Digital(compact + Scalar("1A00sub2", 7, "rw", "0x60000208", 0))).Should().BeEmpty();
        Check(Digital(compact + Scalar("1A00sub2", 7, "rw", null, 0))).Should().BeEmpty();
        Check(Digital(compact + Scalar("1A00sub0", 5, "rw", "1", 0))).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_CompactCountOutsideRange_ReportsTemplateCount()
    {
        var issue = Check(Digital("[1600]\nObjectType=9\nCompactSubObj=9\nDataType=7\nAccessType=rw\n"))
            .Should().ContainSingle().Which;
        issue.Section.Should().Be("1600");
        issue.Key.Should().Be("CompactSubObj");
    }

    [Fact]
    public void ValidateString_LogicalDeviceOffsetsAndMappingFlags_AreIndependent()
    {
        var text = Device("0xFFFF0191", Scalar("67FF", 7, "ro", "0x00810191", 0), Array("6000", 5, "ro"),
            Mapping("1A00", "0x60020108"), Scalar("6FFF", 7, "ro", "0x00020191", 0), Array("6A00", 5, "rw", "0"),
            Mapping("1640", "0x62000108"));
        AssertWord(Check(text).Should().ContainSingle().Which, text, "1640sub1", "0x6A000108", "0x62000108");
        Check(text.Replace("0x62000108", "0x6A000108")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("1600", "0x60400010", "0x63800110", "0x63000110")]
    [InlineData("1BFF", "0x60410010", "0x63810110", "0x63010110")]
    public void ValidateString_PqMappingHasNoFixedPdoNumber_UsesFactoryMode(
        string index, string first, string second, string third)
    {
        var pdo = Mapping(index, first, second, third);
        var text = Valve(pdo, "0x62800198", configuredMode: "1");
        Check(text, CanOpenIniFormat.Dcf).Select(i => i.Section).Should().Equal(index + "sub2", index + "sub3");
        var other = Valve(pdo, "0x22800198", mode: "1", configuredMode: "5");
        Check(other, CanOpenIniFormat.Dcf).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_PqSignature_ChecksDirectionSubIndexAndWidth()
    {
        var wrong = Mapping("1602", "0x60410010", "0x63000210", "0x63800120");
        Check(Valve(wrong)).Select(i => i.Section).Should().Equal("1602sub1", "1602sub2", "1602sub3");
    }

    [Fact]
    public void ValidateString_MultipleDevices_ScopePqReceiveMappingToItsLogicalSlot()
    {
        var text = Device("0xFFFF0191",
            Scalar("67FF", 7, "ro", "0x00810191", 0), Scalar("6FFF", 7, "ro", "0x22000198", 0),
            Scalar("6843", 2, "ro", "5", 0),
            Mapping("1600", "0x68400010", "0x6B800110", "0x6B000110"),
            Mapping("1640", "0x68400010", "0x6B800110", "0x6B000110"),
            Mapping("1A40", "0x68410010", "0x6B810110", "0x6B010110"));
        // Only the mapping diagnostics matter for this partial module description.
        Check(text).Where(i => i.Code == "PRF002").Select(i => i.Section)
            .Should().Equal("1640sub2", "1640sub3");
    }

    [Fact]
    public void ValidateString_PqValve_DoesNotImposeMappingFourOnOtherLayouts()
    {
        Check(Valve(Mapping("1601", "0x60400010"))).Should().BeEmpty();
        Check(Valve(Mapping("1601", "0x60400010", "0x67000110", "0x63800110"))).Should().BeEmpty();
        Check(Valve(Mapping("1601", "0x60400010", "0x63000110", "0x67000110"))).Should().BeEmpty();
        Check(Valve(Mapping("1601", "0x67000110", "0x63000110", "0x63800110"))).Should().BeEmpty();
        Check(Valve(Mapping("1A01", "0x60410010", null, "0x63010110"))).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_PqCapabilityWithoutControlMode_ReportsGapAndSkipsMapping()
    {
        var text = Valve(Mapping("1601", "0x60400010", "0x63800110", "0x63000110"), mode: null);

        var gap = Check(text).Should().ContainSingle().Which;
        gap.Code.Should().Be("PRF004");
        gap.Section.Should().Be("1000");
    }

    [Fact]
    public void ValidateString_MappingWithoutSubZero_DoesNotAssumeActiveEntries()
    {
        var digital = Mapping("1600", "0x62020108").Replace(Scalar("1600sub0", 5, "rw", "1", 0), "");
        var valve = Mapping("1601", "0x60400010", "0x63800110", "0x63000110")
            .Replace(Scalar("1601sub0", 5, "rw", "3", 0), "");

        Check(Digital(digital)).Should().ContainSingle().Which.Message.Should().Contain("sub-index 0");
        Check(Valve(valve)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_PqMappingMissingMemberSection_DoesNotInferMappingFour()
    {
        var incomplete = Mapping("1601", "0x60400010", "0x63800110", "0x63000110")
            .Replace(Scalar("1601sub3", 7, "rw", "0x63000110", 0), "");

        Check(Valve(incomplete)).Should().BeEmpty();
    }

    [Fact]
    public void ValidateString_DigitalPdoParameterAndFactoryDefault_ValidatedRoundTrip()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Profiles", "cia401-digital.eds");
        var eds = CanOpenFile.Eds.ReadFile(path);
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 17, new DateTime(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc));
        var entry = dcf.ObjectDictionary.Objects[0x1A00].SubObjects[1];
        entry.ParameterValue = "0x60020108";
        var configured = CanOpenFile.Dcf.WriteToString(dcf, CanOpenWriteOptions.Validated);
        Check(configured, CanOpenIniFormat.Dcf).Should().BeEmpty();
        CanOpenFile.Dcf.ReadString(configured).ObjectDictionary.Objects[0x1A00].SubObjects[1].ParameterValue
            .Should().Be("0x60020108");

        entry.DefaultValue = "0x60020108";
        entry.ParameterValue = "0x60000108";
        foreach (var options in new[] { CanOpenWriteOptions.Default, CanOpenWriteOptions.Validated })
        {
            var rewritten = CanOpenFile.Dcf.WriteToString(dcf, options);
            AssertNoGenericPdoError(rewritten, CanOpenIniFormat.Dcf);
            var issue = Check(rewritten, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;
            issue.Section.Should().Be("1A00sub1");
            issue.Key.Should().Be("DefaultValue");
        }
    }

    [Fact]
    public void Find_CancelledBetweenMappingRecords_StopsBeforeNextLookup()
    {
        using var cts = new CancellationTokenSource();
        var issues = new List<IniValidationIssue>();
        var text = Digital(Mapping("1600", "0x62000108"));
        var document = RawIniDocument.Parse(new StringReader(text), "input.eds", issues, cts.Token);
        var context = new ProfileCheckContext("input.eds", document, false, issues, cts.Token);
        FactoryPdoMapping.Find(context, 0x1600).Should().NotBeNull();
        cts.Cancel();
        var act = () => FactoryPdoMapping.Find(context, 0x1601);
        act.Should().Throw<OperationCanceledException>();
    }

    private static void AssertNoGenericPdoError(string text, CanOpenIniFormat format = CanOpenIniFormat.Eds)
        => CanOpenIniValidator.ValidateString(text, format)
            .Should().NotContain(i => i.Code.StartsWith("PDO", StringComparison.Ordinal)
                || i.Code.StartsWith("PRF", StringComparison.Ordinal));

    private static void AssertWord(IniValidationIssue issue, string text, string section, string expected, string actual)
    {
        issue.Code.Should().Be("PRF002");
        issue.Severity.Should().Be(IniValidationSeverity.Warning);
        issue.File.Should().Be("profile.eds");
        issue.Section.Should().Be(section);
        issue.Key.Should().Be("DefaultValue");
        issue.Value.Should().Be(actual);
        text.Split('\n')[issue.Line!.Value - 1].Should().Be("DefaultValue=" + actual);
        issue.Message.Should().Contain(expected);
    }

    private static string Digital(string mapping, string type = "0x00030191")
        => Device(type, Array("6000", 5, "ro", count: 2), Array("6002", 5, "rw", "0", 2),
            Array("6200", 5, "rw", "0"), Array("6202", 5, "rw", "0"), mapping);

    private static string Valve(string mapping, string type = "0x22000198", string? mode = "5", string? configuredMode = null)
    {
        var entries = Core();
        Set(entries, "1000", "DefaultValue", type);
        if (mode is null)
            Drop(entries, "6043");
        else
        {
            Set(entries, "6043", "DefaultValue", mode);
            if (configuredMode is not null) Set(entries, "6043", "ParameterValue", configuredMode);
        }
        Add(entries, "6044", 7, "rw", "0", 1);
        Add(entries, "6045", 7, "ro", null, 1);
        Record(entries, "6301", 3, "ro", null);
        Record(entries, "6380", 3, "rw", "0");
        Record(entries, "6381", 3, "ro", null);
        Set(entries, "6300sub1", "PDOMapping", "1");
        Set(entries, "6380sub1", "PDOMapping", "1");
        Add(entries, "640D", 7, "rw", "0x00010001", 0);
        Record(entries, "640E", 3, "ro", "0");
        return Text(entries) + "\n" + mapping;
    }

    internal static string Mapping(string index, params string?[] words)
    {
        var count = words.Length.ToString(CultureInfo.InvariantCulture);
        var result = "[" + index + "]\nParameterName=Mapping\nObjectType=9\nSubNumber="
            + (words.Length + 1).ToString(CultureInfo.InvariantCulture) + "\n"
            + Scalar(index + "sub0", 5, "rw", count, 0);
        for (var n = 0; n < words.Length; n++)
            result += Scalar(index + "sub" + (n + 1).ToString("X", CultureInfo.InvariantCulture), 7, "rw", words[n], 0);
        return result;
    }
}
