namespace EdsDcfNet.Tests.IniValidation;

using EdsDcfNet.Models;
using EdsDcfNet.Tests.Integration;
using EdsDcfNet.Validation;

/// <summary>REF001 to REF009: a DCF checked against the EDS it is based on.</summary>
public class IniDataSheetTests
{
    private const string Setting =
        "[2000]\nParameterName=Setting\nObjectType=0x7\nDataType=0x0006\nAccessType=rw\nDefaultValue=100\nLowLimit=0\nHighLimit=1000\nPDOMapping=0\n";

    private const string Configured = Setting + "ParameterValue=800\n";

    private const string Record =
        "[2000]\nParameterName=Record\nObjectType=0x9\nSubNumber=3\n" +
        "[2000sub0]\nParameterName=Highest\nObjectType=0x7\nDataType=0x0005\nAccessType=ro\nDefaultValue=2\nPDOMapping=0\n" +
        "[2000sub1]\nParameterName=A\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nPDOMapping=0\n" +
        "[2000sub2]\nParameterName=B\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nPDOMapping=0\n";

    private const string ShortRecord =
        "[2000]\nParameterName=Record\nObjectType=0x9\nSubNumber=2\n" +
        "[2000sub0]\nParameterName=Highest\nObjectType=0x7\nDataType=0x0005\nAccessType=ro\nDefaultValue=2\nPDOMapping=0\n" +
        "[2000sub1]\nParameterName=A\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nPDOMapping=0\n";

    private const string Compact =
        "[2000]\nParameterName=List\nObjectType=0x8\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nLowLimit=0\nHighLimit=50\nPDOMapping=0\nCompactSubObj=3\n";

    private static string Eds(string objects) => CanOpenIniValidatorRuleSampleTests.Eds(objects);

    private static string Dcf(string objects) => CanOpenIniValidatorRuleSampleTests.Dcf(manufacturerObjects: objects);

    private static List<IniValidationIssue> Check(string dcf, string eds) => Check(dcf, CanOpenFile.Eds.ReadString(eds));

    private static List<IniValidationIssue> Check(string dcf, ElectronicDataSheet eds) =>
        CanOpenIniValidator.ValidateString(dcf, CanOpenIniFormat.Dcf, "node.dcf", new CanOpenIniValidationOptions { DataSheet = eds, DataSheetName = "device.eds" })
            .Where(i => i.Code.StartsWith("REF", StringComparison.Ordinal)).ToList();

    private static void ShouldBeOnly(List<IniValidationIssue> issues, string code, string cause, string section, string? key, string? value)
    {
        var issue = issues.Should().ContainSingle().Subject;
        (issue.Code, issue.Cause, issue.Section, issue.Key, issue.Value).Should().Be((code, code + "." + cause, section, key, value));
        issue.Line.Should().NotBeNull();
        issue.Message.Should().Contain("device.eds");
        CanOpenValidationRuleCatalog.TryGet(code, out var rule).Should().BeTrue();
        issue.Severity.Should().Be(rule!.DefaultSeverity);
        rule.Causes.Should().Contain(issue.Cause!);
    }

    [Theory]
    [InlineData(Setting, Configured)]
    [InlineData(Record, Record)]
    [InlineData(Compact, Compact)]
    public void Validate_FittingDcf_ReportsNothing(string eds, string dcf) => Check(Dcf(dcf), Eds(eds)).Should().BeEmpty();

    public static IEnumerable<object[]> CorpusEds() => CorpusFiles.Enumerate("eds");

    /// <summary>A DCF made from the EDS of a real device fits that EDS, except for a baud rate it does not list.</summary>
    [Theory]
    [MemberData(nameof(CorpusEds))]
    public void Validate_DcfMadeFromARealEds_ReportsNothing(string file)
    {
        if (file.Length == 0)
        {
            return;
        }

        var eds = CanOpenFile.Eds.ReadFile(file);
        var dcf = CanOpenFile.Dcf.WriteToString(CanOpenFile.Eds.ConvertToDcf(eds, nodeId: 5, new DateTime(2026, 1, 1)));

        Check(dcf, eds).Where(i => i.Code != "REF009").Should().BeEmpty();
    }

    [Fact]
    public void Validate_WithoutDataSheet_OrForAnEds_ReportsNothing()
    {
        var other = CanOpenFile.Eds.ReadString(Eds(Setting).Replace("HighLimit=1000", "HighLimit=10"));

        CanOpenIniValidator.ValidateString(Dcf(Configured), CanOpenIniFormat.Dcf).Should().NotContain(i => i.Code.StartsWith("REF"));
        CanOpenIniValidator.ValidateString(Eds(Setting), CanOpenIniFormat.Eds, null, new CanOpenIniValidationOptions { DataSheet = other })
            .Should().NotContain(i => i.Code.StartsWith("REF"));
    }

    [Theory]
    [InlineData("ObjectType=0x7", "ObjectType=0x2", "REF003", "object-type", "ObjectType", "0x7")]
    [InlineData("DataType=0x0006", "DataType=0x0007", "REF003", "data-type", "DataType", "0x0006")]
    [InlineData("AccessType=rw", "AccessType=ro", "REF004", "access-type", "AccessType", "rw")]
    [InlineData("PDOMapping=0", "PDOMapping=1", "REF004", "pdo-mapping", "PDOMapping", "0")]
    [InlineData("DefaultValue=100", "DefaultValue=150", "REF005", "default-value", "DefaultValue", "100")]
    [InlineData("LowLimit=0", "LowLimit=1", "REF005", "low-limit", "LowLimit", "0")]
    [InlineData("HighLimit=1000", "HighLimit=2000", "REF005", "high-limit", "HighLimit", "1000")]
    public void Validate_ContradictingAttribute_IsReportedAtItsLine(string own, string inEds, string code, string cause, string key, string value)
    {
        var dcf = Dcf(Setting);

        var issues = Check(dcf, Eds(Setting.Replace(own, inEds)));

        ShouldBeOnly(issues, code, cause, "2000", key, value);
        dcf.Split('\n')[issues[0].Line!.Value - 1].Should().Be(own);
    }

    [Theory]
    [InlineData("DefaultValue=100", "DefaultValue=0x64")]
    [InlineData("HighLimit=1000\n", "")]
    [InlineData("DefaultValue=100\n", "")]
    public void Validate_OtherSpellingOrLeftOut_ReportsNothing(string own, string replaced)
    {
        Check(Dcf(Setting.Replace(own, replaced)), Eds(Setting)).Should().BeEmpty("the DCF contradicts nothing");
        Check(Dcf(Setting), Eds(Setting.Replace(own, replaced))).Should().BeEmpty("the EDS states nothing else");
    }

    [Theory]
    [InlineData("$NODEID+0x200", "0x205", true)]
    [InlineData("$NODEID+0x200", "0x206", false)]
    [InlineData("$NODEID+0x200", "$NODEID+512", true)]
    [InlineData("$NODEID+0x200", "$NODEID+0x201", false)]
    public void Validate_NodeIdFormula_IsEvaluatedForTheNode(string inEds, string own, bool fits)
    {
        var issues = Check(
            Dcf(Setting.Replace("DefaultValue=100", "DefaultValue=" + own)),
            Eds(Setting.Replace("DefaultValue=100", "DefaultValue=" + inEds)));

        issues.Select(i => i.Code).Should().Equal(fits ? Array.Empty<string>() : new[] { "REF005" });
    }

    [Fact]
    public void Validate_NodeIdFormulaWithoutNodeId_IsNotComparedWithANumber()
    {
        var dcf = Dcf(Setting.Replace("DefaultValue=100", "DefaultValue=0x205")).Replace("NodeID=5\n", string.Empty);

        Check(dcf, Eds(Setting.Replace("DefaultValue=100", "DefaultValue=$NODEID+0x200"))).Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x0009", "5", true)]
    [InlineData("0x0006", "1", false)]
    [InlineData("0x0006", "127", false)]
    [InlineData("0x0006", "128", true)]
    [InlineData("0x0006", "device", true)]
    public void Validate_WithoutNodeId_OnlyTheNumberOfANodeMayStandForAFormula(string dataType, string value, bool isReported)
    {
        string Text(string text) =>
            "[2000]\nParameterName=Name\nObjectType=0x7\nDataType=" + dataType + "\nAccessType=rw\nPDOMapping=0\nDefaultValue=" + text + "\n";

        var issues = Check(Dcf(Text(value)).Replace("NodeID=5\n", string.Empty), Eds(Text("$NODEID")));

        issues.Select(i => i.Cause).Should().Equal(isReported ? new[] { "REF005.default-value" } : Array.Empty<string>());
    }

    [Theory]
    [InlineData("HighLimit=1000", "HighLimit=500", "above-maximum")]
    [InlineData("LowLimit=0", "LowLimit=900", "below-minimum")]
    public void Validate_ValueOutsideTheLimitsOfTheEds_IsAnError(string own, string inEds, string cause)
    {
        var issues = Check(Dcf(Configured.Replace(own + "\n", string.Empty)), Eds(Setting.Replace(own, inEds)));

        ShouldBeOnly(issues, "REF006", cause, "2000", "ParameterValue", "800");
    }

    [Theory]
    [InlineData("500", false)]
    [InlineData("501", true)]
    public void Validate_ValueAtTheLimitOfTheEds_AtMaxValue(string value, bool isReported)
    {
        var dcf = Dcf(Setting.Replace("HighLimit=1000\n", string.Empty) + "ParameterValue=" + value + "\n");

        Check(dcf, Eds(Setting.Replace("HighLimit=1000", "HighLimit=500"))).Should().HaveCount(isReported ? 1 : 0);
    }

    [Theory]
    [InlineData("0x001B", "0xFFFFFFFFFFFFFFFE", "0xFFFFFFFFFFFFFFFF")]
    [InlineData("0x0015", "9223372036854775806", "9223372036854775807")]
    [InlineData("0x0008", "1.5", "1.75")]
    public void Validate_WideAndRealTypes_AtMaxValue(string type, string limit, string value)
    {
        var entry = "[2000]\nParameterName=Wide\nObjectType=0x7\nDataType=" + type + "\nAccessType=rw\nPDOMapping=0\n";

        Check(Dcf(entry + "ParameterValue=" + limit + "\n"), Eds(entry + "HighLimit=" + limit + "\n")).Should().BeEmpty();
        ShouldBeOnly(Check(Dcf(entry + "ParameterValue=" + value + "\n"), Eds(entry + "HighLimit=" + limit + "\n")),
            "REF006", "above-maximum", "2000", "ParameterValue", value);
    }

    [Fact]
    public void Validate_ValueOutsideTheLimitsOfTheDcfItself_IsLeftToVal004()
    {
        foreach (var value in new[] { "5", "2000" })
        {
            var setting = Setting.Replace("LowLimit=0", "LowLimit=10");
            var dcf = Dcf(setting + "ParameterValue=" + value + "\n");

            Check(dcf, Eds(setting)).Should().BeEmpty();
            CanOpenIniValidator.ValidateString(dcf, CanOpenIniFormat.Dcf).Should().Contain(i => i.Code == "VAL004");
        }
    }

    [Theory]
    [InlineData(null, "REF006")]
    [InlineData(IniValidationSeverity.Warning, "VAL004")]
    public void Validate_ValueOutsideTheLimitsOfBoth_IsReportedOnceWhateverVal004IsSetTo(IniValidationSeverity? severity, string expected)
    {
        var options = new CanOpenIniValidationOptions
        {
            DataSheet = CanOpenFile.Eds.ReadString(Eds(Setting + Compact.Replace("2000", "2001"))),
            SeverityOverrides = new Dictionary<string, IniValidationSeverity?> { ["VAL004"] = severity },
        };
        var dcf = Dcf(Setting + "ParameterValue=2000\n" + Compact.Replace("2000", "2001")) + "\n[2001Value]\nNrOfEntries=1\n2=60\n";

        var codes = CanOpenIniValidator.ValidateString(dcf, CanOpenIniFormat.Dcf, "node.dcf", options)
            .Where(i => i.Code is "VAL004" or "REF006").Select(i => i.Code);

        codes.Should().Equal(expected, expected);
    }

    [Theory]
    [InlineData("5", false)]
    [InlineData("4", true)]
    [InlineData("256", false)]
    [InlineData("bogus", false)]
    [InlineData("0x-1", false)]
    [InlineData("200", false)]
    [InlineData("0", false)]
    public void Validate_FormulaValue_IsOnlyEvaluatedForANodeIdTheDcfStates(string nodeId, bool isReported)
    {
        var dcf = Dcf(Setting.Replace("LowLimit=0\n", string.Empty) + "ParameterValue=$NODEID+10\n").Replace("NodeID=5\n", "NodeID=" + nodeId + "\n");

        Check(dcf, Eds(Setting.Replace("LowLimit=0", "LowLimit=15"))).Select(i => i.Code)
            .Should().Equal(isReported ? new[] { "REF006" } : Array.Empty<string>());
    }

    [Fact]
    public void Validate_OverridesSetToNull_CountAsNone()
    {
        var options = new CanOpenIniValidationOptions { DataSheet = CanOpenFile.Eds.ReadString(Eds(Setting)), SeverityOverrides = null! };

        CanOpenIniValidator.ValidateString(Dcf(Setting + "ParameterValue=2000\n"), CanOpenIniFormat.Dcf, "node.dcf", options)
            .Select(i => i.Code).Should().Contain("VAL004").And.NotContain("REF006");
    }

    [Fact]
    public void Validate_ValueWithoutADataType_IsNotCompared()
    {
        var untyped = Setting.Replace("DataType=0x0006\n", string.Empty);

        Check(Dcf(untyped.Replace("HighLimit=1000\n", string.Empty) + "ParameterValue=2000\n"), Eds(untyped)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("70000")]
    public void Validate_InvalidValue_IsLeftToTheValueRules(string value)
        => Check(Dcf(Setting + "ParameterValue=" + value + "\n"), Eds(Setting)).Should().BeEmpty();

    [Fact]
    public void Validate_ValueOfACompactElement_IsCheckedInItsValueList()
    {
        var dcf = Dcf(Compact.Replace("HighLimit=50\n", string.Empty)) + "\n[2000Value]\nNrOfEntries=1\n2=60\n";

        ShouldBeOnly(Check(dcf, Eds(Compact)), "REF006", "above-maximum", "2000Value", "2", "60");
    }

    [Fact]
    public void Validate_ElementWithItsOwnSection_InheritsNoLimit()
    {
        const string element = "[2000sub2]\nParameterName=E\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nPDOMapping=0\n";

        var issues = Check(Dcf(Compact + element + "ParameterValue=60\n"), Eds(Compact + element + "HighLimit=40\n"));

        ShouldBeOnly(issues, "REF006", "above-maximum", "2000sub2", "ParameterValue", "60");
    }

    [Fact]
    public void Validate_ValueListOverASectionValue_IsReportedAtTheListEntry()
    {
        const string element = "[2000sub1]\nParameterName=E\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nPDOMapping=0\n";
        var dcf = Dcf(Compact + element + "ParameterValue=10\n") + "\n[2000Value]\nNrOfEntries=1\n1=60\n";

        ShouldBeOnly(Check(dcf, Eds(Compact)), "REF006", "above-maximum", "2000Value", "1", "60");
    }

    [Theory]
    [InlineData("ObjectType=0x7\n", "ObjectType=0x7", "ObjectType=0x2")]
    [InlineData("DataType=0x0006\n", "DataType=0x0006", "DataType=0x0007")]
    [InlineData("AccessType=rw\n", "AccessType=rw", "AccessType=wo")]
    [InlineData("PDOMapping=0\n", "PDOMapping=0", "PDOMapping=1")]
    public void Validate_AttributeTheDcfLeavesOut_IsNotReported(string leftOut, string inEds, string other)
        => Check(Dcf(Setting.Replace(leftOut, string.Empty)), Eds(Setting.Replace(inEds, other))).Should().BeEmpty();

    [Fact]
    public void Validate_DataTypeOnlyTheDcfStates_ContradictsNothing()
        => Check(Dcf(Setting), Eds(Setting.Replace("DataType=0x0006\n", string.Empty))).Where(i => i.Code == "REF003").Should().BeEmpty();

    [Fact]
    public void Validate_PdoMappingOnlyInTheDcf_NamesTheValueOfTheEds()
    {
        var issues = Check(Dcf(Setting.Replace("PDOMapping=0", "PDOMapping=1")), Eds(Setting));

        ShouldBeOnly(issues, "REF004", "pdo-mapping", "2000", "PDOMapping", "1");
        issues[0].Message.Should().Be("PDOMapping is 0 in device.eds.");
    }

    [Theory]
    [InlineData("DefaultValue=abc", "DefaultValue=100")]
    [InlineData("DefaultValue=100", "DefaultValue=abc")]
    public void Validate_DefaultThatIsNoNumber_DiffersFromANumber(string own, string inEds)
        => Check(Dcf(Setting.Replace("DefaultValue=100", own)), Eds(Setting.Replace("DefaultValue=100", inEds)))
            .Select(i => i.Code).Should().Equal("REF005");

    [Theory]
    [InlineData("NodeID=5\n", "")]
    [InlineData("NodeID=5\n", "NodeID=200\n")]
    public void Validate_FormulaAsValueWithoutAUsableNodeId_IsNotComparedWithTheLimits(string own, string replaced)
    {
        var dcf = Dcf(Setting.Replace("HighLimit=1000\n", string.Empty) + "ParameterValue=$NODEID+0x600\n");

        ShouldBeOnly(Check(dcf, Eds(Setting)), "REF006", "above-maximum", "2000", "ParameterValue", "$NODEID+0x600");
        Check(dcf.Replace(own, replaced), Eds(Setting)).Should().BeEmpty();
    }

    [Fact]
    public void Run_ModelWithoutAValueTheTextStates_ReportsNothing()
    {
        var findings = new List<IniValidationIssue>();
        new DataSheetChecker(
            "node.dcf",
            RawIniDocument.Parse(new StringReader(Dcf(Setting)), "node.dcf", new List<IniValidationIssue>(), CancellationToken.None),
            CanOpenFile.Dcf.ReadStringWithDiagnostics(Dcf(Setting.Replace("DefaultValue=100\n", string.Empty))),
            CanOpenFile.Eds.ReadString(Eds(Setting)),
            null,
            Array.Empty<IniValidationIssue>(),
            findings,
            CancellationToken.None).Run();

        findings.Should().BeEmpty();
    }

    [Theory]
    [InlineData("DataType=0x0006", "DataType=abc")]
    [InlineData("DefaultValue=100", "DefaultValue=")]
    [InlineData("PDOMapping=0\n", "PDOMapping=0\nParameterValue=\n")]
    public void Validate_EmptyOrInvalidEntry_IsLeftToTheOtherRules(string own, string replaced)
        => Check(Dcf(Setting.Replace(own, replaced)), Eds(Setting)).Should().BeEmpty();

    [Fact]
    public void Validate_Text_IsComparedAsWritten()
    {
        const string text = "[2000]\nParameterName=Text\nObjectType=0x7\nDataType=0x0009\nAccessType=rw\nDefaultValue=abc\nPDOMapping=0\n";

        Check(Dcf(text + "ParameterValue=xyz\n"), Eds(text)).Should().BeEmpty();
        ShouldBeOnly(Check(Dcf(text), Eds(text.Replace("abc", "abd"))), "REF005", "default-value", "2000", "DefaultValue", "abc");
    }

    [Fact]
    public void Validate_ValueOfAnotherType_IsReportedForItsTypeOnly()
        => Check(Dcf(Configured), Eds(Setting.Replace("DataType=0x0006", "DataType=0x0005").Replace("HighLimit=1000", "HighLimit=200")))
            .Select(i => i.Code).Should().BeEquivalentTo("REF003", "REF005");

    [Fact]
    public void Run_TextWithoutTheSections_ReportsFindingsWithoutALine()
    {
        var findings = new List<IniValidationIssue>();
        new DataSheetChecker(
            "node.dcf",
            RawIniDocument.Parse(new StringReader(string.Empty), "node.dcf", new List<IniValidationIssue>(), CancellationToken.None),
            CanOpenFile.Dcf.ReadStringWithDiagnostics(Dcf(Configured)),
            CanOpenFile.Eds.ReadString(Eds(Setting.Replace("AccessType=rw", "AccessType=ro").Replace("HighLimit=1000", "HighLimit=500"))),
            null,
            Array.Empty<IniValidationIssue>(),
            findings,
            CancellationToken.None).Run();

        var issue = findings.Should().ContainSingle("attributes the text does not state are not compared").Subject;
        (issue.Code, issue.Section, issue.Line).Should().Be(("REF006", "2000", (int?)null));
    }

    [Fact]
    public void Validate_BothCompact_ComparesTheElementOnlyTheEdsWritesOut()
    {
        const string element = "[2000sub2]\nParameterName=E\nObjectType=0x7\nDataType=0x0005\nAccessType=ro\nDefaultValue=1\nPDOMapping=0\n";

        var issues = Check(Dcf(Compact), Eds(Compact + element));
        ShouldBeOnly(issues, "REF004", "access-type", "2000", "AccessType", "rw");
        issues[0].Message.Should().StartWith("Sub-index 02h: ");

        issues = Check(Dcf(Compact), Eds(Compact.Replace("AccessType=rw", "AccessType=ro") + element));
        ShouldBeOnly(issues, "REF004", "access-type", "2000", "AccessType", "rw");
        issues[0].Message.Should().StartWith("AccessType is ro", "the object as a whole differs");
    }

    [Fact]
    public void Validate_CompactAgainstWrittenOut_ComparesTheElements()
    {
        var written = "[2000]\nParameterName=List\nObjectType=0x8\nSubNumber=4\n" +
            "[2000sub0]\nParameterName=Highest\nObjectType=0x7\nDataType=0x0005\nAccessType=ro\nDefaultValue=3\nPDOMapping=0\n" +
            string.Concat(new[] { 1, 2, 3 }.Select(n => "[2000sub" + n + "]\nParameterName=E\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nDefaultValue=1\nLowLimit=0\nHighLimit=50\nPDOMapping=0\n"));

        Check(Dcf(Compact), Eds(written)).Should().BeEmpty();
        Check(Dcf(written), Eds(Compact)).Should().BeEmpty();
        ShouldBeOnly(Check(Dcf(Compact), Eds(written.Replace("AccessType=rw", "AccessType=ro"))), "REF004", "access-type", "2000", "AccessType", "rw");

        // Only the last element of the EDS differs.
        var last = written.LastIndexOf("DataType=0x0005", StringComparison.Ordinal);
        var issues = Check(Dcf(Compact), Eds(written.Remove(last, 15).Insert(last, "DataType=0x0006")));
        ShouldBeOnly(issues, "REF003", "data-type", "2000", "DataType", "0x0005");
        issues[0].Message.Should().StartWith("Sub-index 03h: ");
    }

    [Fact]
    public void Validate_ObjectsOnOneSideOnly_AreReported()
    {
        ShouldBeOnly(Check(Dcf(Setting), Eds(string.Empty)), "REF001", "object-unknown", "2000", null, null);
        ShouldBeOnly(Check(Dcf(Record), Eds(ShortRecord)), "REF001", "sub-index-unknown", "2000sub2", null, null);
        ShouldBeOnly(Check(Dcf(ShortRecord), Eds(Record)), "REF002", "sub-indices-missing", "2000", null, null);
        ShouldBeOnly(Check(Dcf(Compact), Eds(Compact.Replace("CompactSubObj=3", "CompactSubObj=2"))), "REF001", "sub-index-unknown", "2000", null, null);

        var missing = Check(Dcf(string.Empty), Eds(Setting)).Should().ContainSingle().Subject;
        (missing.Code, missing.Cause, missing.Line).Should().Be(("REF002", "REF002.objects-missing", (int?)null));
        missing.Message.Should().Contain("2000");
    }

    [Fact]
    public void Validate_ManyMissingObjects_AreOneFindingThatCountsTheRest()
    {
        var eds = CanOpenFile.Eds.ReadString(Eds(string.Empty));
        for (ushort index = 0x2000; index < 0x200C; index++)
        {
            eds.ObjectDictionary.Objects[index] = new CanOpenObject { Index = index };
        }

        Check(Dcf(string.Empty), eds).Should().ContainSingle().Which.Message.Should().Contain("2009 and 2 more").And.NotContain("200A");
    }

    [Fact]
    public void Validate_ObjectsOfModulesAndDynamicChannels_AreNotUnknown()
    {
        var modular = CanOpenFile.Eds.ReadString(Eds(string.Empty));
        modular.SupportedModules.Add(new ModuleInfo());
        Check(Dcf(Setting), modular).Should().BeEmpty();

        var dynamic = CanOpenFile.Eds.ReadString(Eds(string.Empty));
        dynamic.DynamicChannels = new DynamicChannels();
        dynamic.DynamicChannels.Segments.Add(new DynamicChannelSegment());
        Check(Dcf(Setting), dynamic).Select(i => i.Code).Should().Equal("REF001");
        Check(Dcf(string.Empty) + "\n[OptionalObjects]\nSupportedObjects=1\n1=0xA000\n\n" + Setting.Replace("[2000]", "[A000]"), dynamic).Should().BeEmpty();
    }

    [Theory]
    [InlineData("VendorNumber=0x10", "VendorNumber=0x11", "vendor-number", "VendorNumber", "0x10")]
    [InlineData("ProductNumber=0x20", "ProductNumber=0x21", "product-number", "ProductNumber", "0x20")]
    public void Validate_AnotherDevice_IsTheOnlyFinding(string own, string inEds, string cause, string key, string value)
        => ShouldBeOnly(Check(Dcf(Setting), Eds(string.Empty).Replace(own, inEds)), "REF007", cause, "DeviceInfo", key, value);

    [Fact]
    public void Validate_ZeroIdentity_SaysNothingAboutTheDevice()
        => Check(Dcf(Setting), Eds(Setting).Replace("VendorNumber=0x10", "VendorNumber=0").Replace("ProductNumber=0x20", "ProductNumber=0").Replace("RevisionNumber=0x30", "RevisionNumber=0"))
            .Should().BeEmpty();

    [Fact]
    public void Validate_AnotherRevision_IsAWarning()
        => ShouldBeOnly(Check(Dcf(Setting), Eds(Setting).Replace("RevisionNumber=0x30", "RevisionNumber=0x31")), "REF008", "revision-number", "DeviceInfo", "RevisionNumber", "0x30");

    [Fact]
    public void Validate_UnsupportedBaudRate_IsAnError()
    {
        var eds = Eds(Setting).Replace("BaudRate_250=1", "BaudRate_250=0").Replace("BaudRate_500=0", "BaudRate_500=1");

        ShouldBeOnly(Check(Dcf(Setting), eds), "REF009", "baud-rate-unsupported", "DeviceComissioning", "Baudrate", "250");
        Check(Dcf(Setting).Replace("Baudrate=250\n", string.Empty), eds).Should().BeEmpty("the reader's default is not configured");
        Check(Dcf(Setting).Replace("Baudrate=250\n", "Baudrate=0\n"), eds).Should().BeEmpty("0 names no rate");
        Check(Dcf(Setting).Replace("Baudrate=250\n", "Baudrate=fast\n"), eds).Should().BeEmpty("the value itself is reported");
        Check(Dcf(Setting), Eds(Setting).Replace("BaudRate_250=1", "BaudRate_250=0")).Should().BeEmpty("the EDS lists none");
    }

    [Fact]
    public void Validate_SeverityOverride_AppliesToTheseRules()
    {
        var options = new CanOpenIniValidationOptions
        {
            DataSheet = CanOpenFile.Eds.ReadString(Eds(string.Empty)),
            SeverityOverrides = new Dictionary<string, IniValidationSeverity?> { ["REF001"] = IniValidationSeverity.Warning },
        };

        var issue = CanOpenIniValidator.ValidateString(Dcf(Setting), CanOpenIniFormat.Dcf, null, options).Single(i => i.Code == "REF001");

        issue.Severity.Should().Be(IniValidationSeverity.Warning);
        issue.Message.Should().Contain("the EDS", "no name was given");
        CanOpenValidationConfiguration.Parse("{\"severity\":{\"REF001\":\"none\"}}", Path.GetTempPath()).GetSeverityOverrides("x.dcf").Should().ContainKey("REF001");
    }

    [Fact]
    public void ValidateFile_ChecksAgainstTheDataSheetToo()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Dcf(Setting));
            CanOpenIniValidator.ValidateFile(path, CanOpenIniFormat.Dcf, new CanOpenIniValidationOptions { DataSheet = CanOpenFile.Eds.ReadString(Eds(string.Empty)) })
                .Should().Contain(i => i.Code == "REF001" && i.File == path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Validate_DcfTheReaderCannotLoad_ReportsLib002Once()
    {
        const string withoutDeviceInfo = "[DeviceComissioning]\nNodeID=200\n";

        var issues = CanOpenIniValidator.ValidateString(withoutDeviceInfo, CanOpenIniFormat.Dcf, null, new CanOpenIniValidationOptions
        {
            DataSheet = new ElectronicDataSheet(),
            IncludeReaderDiagnostics = true,
        });

        issues.Should().ContainSingle(i => i.Code == "LIB002");
        CanOpenIniValidator.ValidateString(withoutDeviceInfo, CanOpenIniFormat.Dcf, null, new CanOpenIniValidationOptions { DataSheet = new ElectronicDataSheet() })
            .Should().ContainSingle(i => i.Code == "LIB002");
    }

    [Fact]
    public void Validate_EdsWithNullStores_HasNoEntries()
    {
        var eds = new ElectronicDataSheet { DeviceInfo = null!, ObjectDictionary = null! };
        Check(Dcf(Setting), eds).Should().OnlyContain(i => i.Code == "REF001").And.Contain(i => i.Section == "2000");

        var described = CanOpenFile.Eds.ReadString(Eds(Setting));
        described.DeviceInfo.SupportedBaudRates = null!;
        Check(Dcf(Configured), described).Should().BeEmpty();
    }

    [Theory]
    [InlineData(Setting)]
    [InlineData(Record)]
    public void Run_CancelledWhileComparing_Throws(string objects)
    {
        using var source = new CancellationTokenSource();
        var text = Dcf(objects);
        var checker = new DataSheetChecker(
            "node.dcf",
            RawIniDocument.Parse(new StringReader(text), "node.dcf", new List<IniValidationIssue>(), CancellationToken.None),
            CanOpenFile.Dcf.ReadStringWithDiagnostics(text),
            CanOpenFile.Eds.ReadString(Eds(objects)),
            null,
            Array.Empty<IniValidationIssue>(),
            new List<IniValidationIssue>(),
            source.Token);
        source.Cancel();

        checker.Invoking(c => c.Run()).Should().Throw<OperationCanceledException>();
    }
}
