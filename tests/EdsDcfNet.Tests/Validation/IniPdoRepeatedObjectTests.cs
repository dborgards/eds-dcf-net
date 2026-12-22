namespace EdsDcfNet.Tests.IniValidation;

using EdsDcfNet.Validation;

/// <summary>PDO005: an object that one PDO maps more than once.</summary>
public class IniPdoRepeatedObjectTests
{
    private const string Objects =
        "[2000]\nObjectType=7\nDataType=5\nAccessType=ro\nPDOMapping=1\n" +
        "[2001]\nObjectType=7\nDataType=5\nAccessType=ro\nPDOMapping=1\n" +
        "[2002]\nObjectType=8\nSubNumber=3\n" +
        "[2002sub0]\nObjectType=7\nDataType=5\nAccessType=ro\nDefaultValue=2\nPDOMapping=0\n" +
        "[2002sub1]\nObjectType=7\nDataType=5\nAccessType=ro\nPDOMapping=1\n" +
        "[2002sub2]\nObjectType=7\nDataType=5\nAccessType=ro\nPDOMapping=1\n";

    [Fact]
    public void ValidateString_ObjectTwiceInOnePdo_WarnsAtEachFurtherEntry()
    {
        var issues = Repeats(Objects + Mapping("1A00", "4", "0x20000008", "0x20010008", "0x20000008", "0x20000008"));

        issues.Select(i => i.Section).Should().Equal("1A00sub3", "1A00sub4");
        issues.Should().OnlyContain(i => i.Severity == IniValidationSeverity.Warning && i.Key == "DefaultValue" && i.Line != null);
        issues[0].Message.Should().Be("Mapped object 0x2000sub0 is already mapped by sub-index 0x01 of the same PDO.");
    }

    [Fact]
    public void ValidateString_SameObjectInTwoPdos_DoesNotWarn() =>
        Repeats(Objects + Mapping("1A00", "1", "0x20000008") + Mapping("1A01", "1", "0x20000008")).Should().BeEmpty();

    [Fact]
    public void ValidateString_DifferentSubObjectsOfOneObject_DoesNotWarn() =>
        Repeats(Objects + Mapping("1A00", "2", "0x20020108", "0x20020208")).Should().BeEmpty();

    [Fact]
    public void ValidateString_RepeatedDummyEntry_DoesNotWarn() =>
        Repeats(Objects + Mapping("1600", "2", "0x00050008", "0x00050008")).Should().BeEmpty();

    [Theory]
    [InlineData("0x001F0008", 0)]
    [InlineData("0x00200008", 1)]
    [InlineData("0xFFFFFF08", 1)]
    public void ValidateString_RepeatedMapping_AtMaxValue_WarnsAboveTheDummyRange(string entry, int expected) =>
        Repeats(Objects + Mapping("1600", "2", entry, entry)).Should().HaveCount(expected);

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    public void ValidateString_RepeatBehindNumberOfEntries_DoesNotWarn(string count) =>
        Repeats(Objects + Mapping("1A00", count, "0x20000008", "0x20000008")).Should().BeEmpty();

    [Fact]
    public void ValidateString_EmptyEntries_DoesNotWarn() =>
        Repeats(Objects + Mapping("1A00", "3", "0", "0", "0x20000008")).Should().BeEmpty();

    [Fact]
    public void ValidateString_CompactTemplate_WarnsOnce() =>
        Repeats(Objects + "[1A00]\nObjectType=8\nDataType=7\nAccessType=rw\nCompactSubObj=8\nDefaultValue=0x20000008\n")
            .Should().ContainSingle().Which.Section.Should().Be("1A00");

    [Fact]
    public void ValidateString_CompactValuesOfDcf_WarnsAtTheValue()
    {
        var text = Objects + "[1A00]\nObjectType=8\nDataType=7\nAccessType=rw\nCompactSubObj=2\nDefaultValue=0\n" +
            "[1A00Value]\nNrOfEntries=2\n1=0x20010008\n2=0x20010008\n";

        var issue = Repeats(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which;

        (issue.Section, issue.Key).Should().Be(("1A00Value", "2"));
    }

    [Fact]
    public void ValidateString_ConfiguredValueOfDcf_CountsInsteadOfTheDefault()
    {
        var mapping = Mapping("1A00", "2", "0x20000008", "0x20000008\nParameterValue=0x20010008");

        Repeats(Objects + mapping, CanOpenIniFormat.Dcf).Should().BeEmpty();
        Repeats(Objects + mapping).Should().ContainSingle();
    }

    [Theory]
    [InlineData("0x20010008", "0x20000008", null)]
    [InlineData("0x20000008", "0x20010008", "02")]
    public void ValidateString_TwoKeysForOneCompactSlot_LastOneCounts(string first, string last, string? expectedKey)
    {
        // Slot 1 maps 0x2001; "2" and "02" both address slot 2.
        var text = Objects + "[1A00]\nObjectType=8\nDataType=7\nAccessType=rw\nCompactSubObj=2\nDefaultValue=0\n" +
            "[1A00Value]\nNrOfEntries=3\n1=0x20010008\n2=" + first + "\n02=" + last + "\n";

        Repeats(text, CanOpenIniFormat.Dcf).Select(i => i.Key).Should().Equal(expectedKey is null ? [] : [expectedKey]);

        var slot = CanOpenFile.Dcf.ReadString(text + ReadableDcf).ObjectDictionary.Objects[0x1A00].SubObjects[2];
        slot.ParameterValue.Should().Be(last, "the checker follows the reader");
    }

    [Theory]
    [InlineData("5", 1)]
    [InlineData("4", 0)]
    [InlineData("", 0)]
    public void ValidateString_MappingWordWithNodeId_IsResolvedForTheConfiguredNode(string nodeId, int expected)
    {
        // 0x2002sub1 for node 5, sub-index 0 for node 4.
        var text = Objects + Mapping("1A00", "2", "0x20020108", "$NODEID+0x200200FB") + Node(nodeId);

        Repeats(text, CanOpenIniFormat.Dcf).Should().HaveCount(expected);
        Repeats(text).Should().BeEmpty("an EDS has no node-ID");
    }

    [Theory]
    [InlineData("1", 0)]
    [InlineData("2", 1)]
    [InlineData("127", 1)]
    [InlineData("", 0)]
    public void ValidateString_NumberOfEntriesWithNodeId_IsResolvedForTheConfiguredNode(string nodeId, int expected)
    {
        var text = Objects + "[1A00]\nObjectType=8\nDataType=7\nAccessType=rw\nCompactSubObj=2\nDefaultValue=0\n" +
            "[1A00sub0]\nObjectType=7\nDataType=5\nAccessType=rw\nDefaultValue=2\nParameterValue=$NODEID\n" +
            "[1A00Value]\nNrOfEntries=2\n1=0x20000008\n2=0x20000008\n" + Node(nodeId);

        Repeats(text, CanOpenIniFormat.Dcf).Should().HaveCount(expected);
    }

    [Fact]
    public void ValidateString_NumberOfEntriesUnreadable_DoesNotWarn() =>
        Repeats(Objects + Mapping("1A00", "$NODEID", "0x20000008", "0x20000008")).Should().BeEmpty();

    [Fact]
    public void ValidateString_MappingWordWithNodeId_IsCheckedByTheOtherPdoRules()
    {
        var text = Objects + Mapping("1A00", "1", "$NODEID+0x30000003") + Node("5");

        CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Dcf).Should().Contain(i => i.Code == "PDO001" && i.Section == "1A00sub1");
        CanOpenIniValidator.ValidateString(text, CanOpenIniFormat.Eds).Should().NotContain(i => i.Code == "PDO001");
    }

    [Fact]
    public void ValidateString_RuleTurnedOff_DoesNotWarn()
    {
        var configuration = CanOpenValidationConfiguration.Parse("{\"severity\":{\"PDO005\":\"none\"}}", Path.GetTempPath());
        var options = configuration.Apply(Path.Combine(Path.GetTempPath(), "a.eds"), new CanOpenIniValidationOptions());

        CanOpenIniValidator.ValidateString(Objects + Mapping("1A00", "2", "0x20000008", "0x20000008"), CanOpenIniFormat.Eds, null, options)
            .Should().NotContain(i => i.Code == "PDO005");
    }

    private static List<IniValidationIssue> Repeats(string text, CanOpenIniFormat format = CanOpenIniFormat.Eds) =>
        CanOpenIniValidator.ValidateString(text, format).Where(i => i.Code == "PDO005").ToList();

    // What the reader needs to load [1A00].
    private const string ReadableDcf = "[DeviceInfo]\nVendorName=Vendor\n[OptionalObjects]\nSupportedObjects=1\n1=0x1A00\n[DeviceComissioning]\nNodeID=5\n";

    private static string Node(string nodeId) => "[DeviceComissioning]\nNodeID=" + nodeId + "\n";

    private static string Mapping(string index, string count, params string[] entries) =>
        "[" + index + "]\nObjectType=9\n[" + index + "sub0]\nObjectType=7\nDataType=5\nAccessType=rw\nDefaultValue=" + count + "\n" +
        string.Concat(entries.Select((entry, i) =>
            "[" + index + "sub" + (i + 1).ToString("X", System.Globalization.CultureInfo.InvariantCulture) +
            "]\nObjectType=7\nDataType=7\nAccessType=rw\nDefaultValue=" + entry + "\n"));
}
