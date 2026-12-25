namespace EdsDcfNet.Tests.IniValidation;

using EdsDcfNet.Validation;

/// <summary>COB001..COB003: the CAN-IDs that COB-ID parameters result in.</summary>
public class IniCobIdTests
{
    [Theory]
    [InlineData("0x7FF", false)]
    [InlineData("0x800", true)]
    [InlineData("0x1FFFFFFF", true)]
    [InlineData("0x20000800", false)]
    [InlineData("0x3FFFFFFF", false)]
    [InlineData("0x80000800", false)]
    public void ValidateString_Identifier_AtMaxValue_NeedsBit29Above11Bits(string cobId, bool expected) =>
        Issues(Pdo("1800", cobId)).Any(i => i.Code == "COB001").Should().Be(expected);

    [Fact]
    public void ValidateString_FormulaTooLongForSomeNodes_NamesThem()
    {
        var issue = Issues(Pdo("1800", "$NODEID+0x7A0")).Single(i => i.Code == "COB001");

        (issue.Severity, issue.Cause, issue.Section, issue.Key).Should().Be(
            (IniValidationSeverity.Error, "COB001.identifier-too-long", "1800sub1", "DefaultValue"));
        issue.Line.Should().NotBeNull();
        issue.Message.Should().Be(
            "CAN-ID 0x800 needs more than 11 bits, but bit 29 (29-bit CAN-ID) is not set (node-ID 96; affects node-IDs 96..127).");
    }

    [Theory]
    [InlineData(0x000, true)]
    [InlineData(0x07F, true)]
    [InlineData(0x080, false)]
    [InlineData(0x100, false)]
    [InlineData(0x101, true)]
    [InlineData(0x180, true)]
    [InlineData(0x181, false)]
    [InlineData(0x580, false)]
    [InlineData(0x581, true)]
    [InlineData(0x5FF, true)]
    [InlineData(0x600, false)]
    [InlineData(0x601, true)]
    [InlineData(0x67F, true)]
    [InlineData(0x680, false)]
    [InlineData(0x6DF, false)]
    [InlineData(0x6E0, true)]
    [InlineData(0x6FF, true)]
    [InlineData(0x700, false)]
    [InlineData(0x701, true)]
    [InlineData(0x7FF, true)]
    public void ValidateString_RestrictedRanges_AtMinAndMaxValue(int identifier, bool expected)
    {
        var text = identifier.ToString(System.Globalization.CultureInfo.InvariantCulture);

        Issues(Pdo("1400", text)).Any(i => i.Code == "COB002").Should().Be(expected);
        Issues(Pdo("1400", (identifier | 0x20000000).ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Should().BeEmpty("the restriction is for 11-bit CAN-IDs");
    }

    [Fact]
    public void ValidateString_FormulaRestrictedBetweenTheBounds_IsFound()
    {
        // 0x0F1 for node-ID 1 and 0x16F for 127: node-IDs 17 and up hit 0x101..0x180.
        Issues(Pdo("1800", "$NODEID+0xF0")).Should().ContainSingle()
            .Which.Message.Should().Be("CAN-ID 0x101 is restricted by CiA 301 and must not be used here (node-ID 17; affects node-IDs 17..127).");

        // 0x660 for node-ID 1 is a CAN-ID of the default SDO, 0x6DE for 127 is free.
        Issues(Pdo("1800", "$NODEID+0x65F")).Should().ContainSingle()
            .Which.Message.Should().Contain("affects node-IDs 1..32)");
    }

    [Theory]
    [InlineData("1200", 0)]
    [InlineData("1201", 2)]
    [InlineData("1280", 0)]
    [InlineData("12FF", 0)]
    public void ValidateString_DefaultSdoIdentifiers_BelongToTheFirstServerAndToClients(string index, int expected)
    {
        var issues = Issues(Record(index, "$NODEID+0x600", "$NODEID+0x580"));

        issues.Should().HaveCount(expected).And.OnlyContain(i => i.Code == "COB002");
        issues.Should().OnlyContain(i => i.Message.EndsWith("(node-ID 1; affects every node-ID).", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("1200")]
    [InlineData("1280")]
    public void ValidateString_DefaultSdoIdentifiersSwapped_AreRestricted(string index)
    {
        var issues = Issues(Record(index, "$NODEID+0x580", "$NODEID+0x600"));

        issues.Select(i => (i.Code, i.Section)).Should().Equal(("COB002", index + "sub1"), ("COB002", index + "sub2"));
        issues.Should().OnlyContain(i => i.Message.EndsWith("(node-ID 1; affects every node-ID).", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("$NODEID+0x601", "$NODEID+0x581")]
    [InlineData("0x606", "0x586")]
    public void ValidateString_DefaultServerWithTheIdentifiersOfAnotherNode_IsRestricted(string receive, string transmit)
    {
        Issues(Record("1200", receive, transmit) + Node("5"), CanOpenIniFormat.Dcf).Should().HaveCount(2)
            .And.OnlyContain(i => i.Code == "COB002" && i.Message.EndsWith("(node-ID 5).", StringComparison.Ordinal));
        Issues(Record("1280", receive, transmit) + Node("5"), CanOpenIniFormat.Dcf).Should().BeEmpty("a client talks to another node");
    }

    [Fact]
    public void ValidateString_DefaultServerWithNumbers_FitsOneNode()
    {
        var text = Record("1200", "0x605", "0x585");

        Issues(text + Node("5"), CanOpenIniFormat.Dcf).Should().BeEmpty();
        Issues(text).Should().HaveCount(2)
            .And.OnlyContain(i => i.Message.EndsWith("(node-ID 1; affects node-IDs 1..4, 6..127).", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateString_PredefinedConnectionSet_IsClean() =>
        Issues(
            Var("1005", "0x80") + Var("1012", "0x80000100") + Var("1014", "$NODEID+0x80") +
            Record("1200", "$NODEID+0x600", "$NODEID+0x580") +
            Pdo("1400", "$NODEID+0x200") + Pdo("1401", "$NODEID+0x300") + Pdo("1402", "$NODEID+0x400") + Pdo("1403", "$NODEID+0x500") +
            Pdo("1800", "$NODEID+0x40000180") + Pdo("1801", "$NODEID+0x280") + Pdo("1802", "$NODEID+0x380") + Pdo("1803", "$NODEID+0x480"))
            .Should().BeEmpty();

    [Fact]
    public void ValidateString_SameIdentifierForOneNode_WarnsAtTheLaterObject()
    {
        var issue = Issues(Pdo("1800", "0x185") + Pdo("1801", "$NODEID+0x180")).Should().ContainSingle().Which;

        (issue.Severity, issue.Cause, issue.Section).Should().Be(
            (IniValidationSeverity.Warning, "COB003.identifier-repeated", "1801sub1"));
        issue.Message.Should().Be("CAN-ID 0x185 is already used by 0x1800sub1 of the same device (node-ID 5).");
    }

    [Theory]
    [InlineData("1400", "1401", 0)]
    [InlineData("1400", "1800", 1)]
    [InlineData("1800", "1801", 1)]
    public void ValidateString_SameIdentifier_WarnsOnlyWhenOneOfThemSends(string first, string second, int expected) =>
        Issues(Pdo(first, "0x200") + Pdo(second, "0x200")).Should().HaveCount(expected);

    [Fact]
    public void ValidateString_SameIdentifierInThreeObjects_FindsTheSenderBehindAReceiver()
    {
        // 1400 and 1401 both receive the SYNC the device sends; the two receivers do not conflict.
        var issues = Issues(Var("1005", "0x40000080") + Pdo("1400", "0x80") + Pdo("1401", "0x80"));

        issues.Select(i => i.Section).Should().Equal("1400sub1", "1401sub1");
        issues.Should().OnlyContain(i => i.Message == "CAN-ID 0x080 is already used by 0x1005 of the same device.");
    }

    [Fact]
    public void ValidateString_SameNumberWith11And29Bits_DoesNotWarn() =>
        Issues(Pdo("1800", "0x200") + Pdo("1801", "0x20000200")).Should().BeEmpty();

    [Fact]
    public void ValidateString_SameFormulaInTwoObjects_IsOneFindingForEveryNode() =>
        Issues(Pdo("1800", "$NODEID+0x180") + Pdo("1801", "$NODEID+0x180")).Should().ContainSingle()
            .Which.Message.Should().Be("CAN-ID 0x181 is already used by 0x1800sub1 of the same device (node-ID 1; affects every node-ID).");

    [Fact]
    public void ValidateString_ConflictWithDifferentObjectsPerNode_IsOneFindingForEach()
    {
        var issues = Issues(Pdo("1800", "0x185") + Pdo("1801", "0x187") + Pdo("1802", "$NODEID+0x180"));

        issues.Select(i => i.Message).Should().Equal(
            "CAN-ID 0x185 is already used by 0x1800sub1 of the same device (node-ID 5).",
            "CAN-ID 0x187 is already used by 0x1801sub1 of the same device (node-ID 7).");
    }

    [Fact]
    public void Check_SeparateNodeIds_AreListedOneByOne()
    {
        var entries = new[] { new CobIdEntry(0x1800, 1, new RawSection("1800sub1", 1), new RawEntry("DefaultValue", "$NODEID+0xF0", 2), "$NODEID+0xF0") };
        var findings = new List<IniValidationIssue>();

        CobIdRules.Check("a.eds", entries, [1, 17, 20, 21], findings, CancellationToken.None);

        findings.Should().ContainSingle().Which.Message.Should().EndWith("(node-ID 17; affects node-IDs 17, 20..21).");
    }

    [Fact]
    public void ValidateString_CompactRecordOfDcf_ReadsTheConfiguredValue()
    {
        var text = "[1800]\nObjectType=9\nDataType=7\nAccessType=rw\nCompactSubObj=1\nDefaultValue=0x80000000\n[1800Value]\nNrOfEntries=1\n1=$NODEID+0x6E0\n" + Node("5");

        Issues(text, CanOpenIniFormat.Dcf).Should().ContainSingle().Which.Section.Should().Be("1800Value");
    }

    [Fact]
    public void ValidateString_SubObjectsWithoutParentObject_AreChecked() =>
        Issues("[1800sub1]\nObjectType=7\nDataType=7\nAccessType=rw\nDefaultValue=0x101\n").Should().ContainSingle();

    [Fact]
    public void ValidateString_VarCobIdWithoutItsObject_IsNotRead() =>
        Issues("[1014sub1]\nObjectType=7\nDataType=7\nAccessType=rw\nDefaultValue=0x101\n", CanOpenIniFormat.Dcf).Should().BeEmpty();

    [Fact]
    public void ValidateString_VarCobIdWithoutValue_IsNotRead() =>
        Issues("[1014]\nObjectType=7\nDataType=7\nAccessType=rw\n").Should().BeEmpty();

    [Fact]
    public void ValidateString_SwitchedOffObjects_AreSkipped() =>
        Issues(Var("1012", "0x0") + Var("1014", "0x80000000") + Pdo("1800", "0x80000000") + Pdo("1801", "0x80000000"))
            .Should().BeEmpty();

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0x-1")]
    [InlineData("0x -1")]
    [InlineData("$NODEID+0x -1")]
    [InlineData("0x180+$NODEID")]
    [InlineData("$NODEID+0xFFFFFFFF")]
    [InlineData("$NODEID-200")]
    public void ValidateString_UnreadableValue_IsLeftToTheOtherRules(string cobId) =>
        Issues(Pdo("1800", cobId)).Should().BeEmpty();

    [Fact]
    public void ValidateString_Dcf_ChecksTheConfiguredValueForItsNode()
    {
        // The default would be restricted for node-IDs 96 and up, the configured value is for 100.
        var text = Pdo("1800", "$NODEID+0x680") + Pdo("1801", "$NODEID+0x280\nParameterValue=$NODEID+0x680");

        Issues(text + Node("5"), CanOpenIniFormat.Dcf).Should().ContainSingle()
            .Which.Should().Match<IniValidationIssue>(i => i.Code == "COB003" && i.Key == "ParameterValue" && i.Message.EndsWith("(node-ID 5).", StringComparison.Ordinal));
        Issues(text + Node("100"), CanOpenIniFormat.Dcf).Select(i => i.Code).Should().BeEquivalentTo("COB002", "COB002", "COB003");
        Issues(text).Should().ContainSingle("an EDS has no configured values").Which.Section.Should().Be("1800sub1");
    }

    [Fact]
    public void ValidateString_DcfWithoutNodeId_ChecksEveryNodeId() =>
        Issues(Pdo("1800", "$NODEID+0x680"), CanOpenIniFormat.Dcf).Should().ContainSingle()
            .Which.Message.Should().Contain("affects node-IDs 96..127");

    [Fact]
    public void ValidateString_DcfValueSection_CountsInsteadOfTheDefault()
    {
        var issue = Issues(Pdo("1800", "$NODEID+0x180") + "[1800Value]\nNrOfEntries=1\n1=0x101\n" + Node("5"), CanOpenIniFormat.Dcf)
            .Should().ContainSingle().Which;

        (issue.Code, issue.Section, issue.Key).Should().Be(("COB002", "1800Value", "1"));
    }

    [Fact]
    public void ValidateString_ConfiguredVar_CountsInsteadOfTheDefault() =>
        Issues(Var("1014", "$NODEID+0x80\nParameterValue=0x701") + Node("5"), CanOpenIniFormat.Dcf).Should().ContainSingle()
            .Which.Should().Match<IniValidationIssue>(i => i.Code == "COB002" && i.Section == "1014" && i.Key == "ParameterValue");

    [Fact]
    public void ValidateString_ObjectsWithoutCobId_AreNotChecked() =>
        Issues(Var("1006", "0") + Var("2000", "0") + Pdo("1600", "0") + Pdo("1A00", "0")).Should().BeEmpty();

    [Fact]
    public void Check_CancelledToken_Throws()
    {
        var section = new RawSection("1014", 1);
        var entry = new CobIdEntry(0x1014, 0, section, new RawEntry("DefaultValue", "$NODEID+0x80", 2), "$NODEID+0x80");

        var act = () => CobIdRules.Check("a.eds", [entry], [1], [], new CancellationToken(canceled: true));

        act.Should().Throw<OperationCanceledException>();
    }

    private static List<IniValidationIssue> Issues(string text, CanOpenIniFormat format = CanOpenIniFormat.Eds) =>
        CanOpenIniValidator.ValidateString(text, format).Where(i => i.Code.StartsWith("COB", StringComparison.Ordinal)).ToList();

    private static string Node(string nodeId) => "[DeviceComissioning]\nNodeID=" + nodeId + "\n";

    private static string Var(string index, string value) =>
        "[" + index + "]\nObjectType=7\nDataType=7\nAccessType=rw\nDefaultValue=" + value + "\n";

    private static string Pdo(string index, string cobId) => Record(index, cobId);

    private static string Record(string index, params string[] values) =>
        "[" + index + "]\nObjectType=9\n" + string.Concat(values.Select((value, i) =>
            "[" + index + "sub" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) +
            "]\nObjectType=7\nDataType=7\nAccessType=rw\nDefaultValue=" + value + "\n"));
}
