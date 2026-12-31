namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
using EdsDcfNet.Checker;
using EdsDcfNet.Compatibility;
using Xunit;

[Collection("CheckerConsole")]
public sealed class CompatibilityCommandTests : IDisposable
{
    private const string Added = """

        [2000]
        ParameterName=Setting
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        HighLimit=100
        PDOMapping=0

        [OptionalObjects]
        SupportedObjects=0

        [ManufacturerObjects]
        SupportedObjects=1
        1=0x2000

        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "edsdcf-compat-" + Guid.NewGuid().ToString("N"));
    private readonly string _previousDirectory = Directory.GetCurrentDirectory();

    public CompatibilityCommandTests()
    {
        Directory.CreateDirectory(_dir);
        Directory.SetCurrentDirectory(_dir);
        File.WriteAllText("old.eds", Samples.CleanEds + Added);
        File.WriteAllText("same.eds", Samples.CleanEds + Added);
        File.WriteAllText("review.eds", Samples.CleanEds + Added.Replace("HighLimit=100", "HighLimit=50", StringComparison.Ordinal));
        File.WriteAllText("broken.eds", (Samples.CleanEds + Added)
            .Replace("DataType=0x0005\r\nAccessType=rw", "DataType=0x0006\r\nAccessType=rw", StringComparison.Ordinal)
            .Replace("DataType=0x0005\nAccessType=rw", "DataType=0x0006\nAccessType=rw", StringComparison.Ordinal)
            .Replace("BaudRate_250=1", "BaudRate_250=0", StringComparison.Ordinal)
            .Replace("Product code", "Code", StringComparison.Ordinal));
    }

    public void Dispose()
    {
        Directory.SetCurrentDirectory(_previousDirectory);
        Directory.Delete(_dir, recursive: true);
    }

    private static (int ExitCode, string Stdout, string Stderr) Run(params string[] args) => Cli.Run(["compatibility", .. args]);

    private static int LineOf(string file, string text) => Array.FindIndex(File.ReadAllLines(file), l => l.StartsWith(text, StringComparison.Ordinal)) + 1;

    [Theory]
    [InlineData("same.eds", "breaking", 0, "COMPATIBLE")]
    [InlineData("same.eds", "review", 0, "COMPATIBLE")]
    [InlineData("review.eds", "breaking", 0, "REVIEW NEEDED")]
    [InlineData("review.eds", "review", 1, "REVIEW NEEDED")]
    [InlineData("broken.eds", "breaking", 1, "NOT COMPATIBLE")]
    [InlineData("broken.eds", "never", 0, "NOT COMPATIBLE")]
    public void Run_FailOn_DecidesTheExitCode(string candidate, string failOn, int exitCode, string verdict)
    {
        var result = Run("--baseline", "old.eds", "--candidate", candidate, "--fail-on", failOn);

        result.ExitCode.Should().Be(exitCode);
        result.Stdout.Should().StartWith("old.eds -> " + candidate + ": " + verdict);
    }

    [Fact]
    public void Run_Text_ListsTheMostSevereFirst()
    {
        var lines = Run("--baseline", "old.eds", "--candidate", "broken.eds").Stdout.Split('\n').Select(l => l.TrimEnd()).ToArray();

        lines[1].Should().StartWith("  breaking CMP020 [DeviceInfo]: BaudRate_250 1 -> 0.");
        lines[2].Should().StartWith("  breaking CMP004 0x2000 Setting: DataType UNSIGNED8 -> UNSIGNED16.");
        lines[3].Should().StartWith("  editorial CMP028 0x1018:02 Code: ParameterName Product code -> Code.");
        lines[5].Should().Be("3 change(s): 2 breaking, 0 to review, 0 extension(s), 1 editorial.");
        Run("--baseline", "old.eds", "--candidate", "broken.eds", "-q").Stdout.Should().NotContain("CMP028");
        Run("--baseline", "old.eds", "--candidate", "broken.eds", "--quiet", "--format", "text").Stdout.Should().NotContain("CMP028");
    }

    [Fact]
    public void Run_Json_HasCountsAndFindings()
    {
        var result = Run("--baseline", "old.eds", "--candidate", "broken.eds", "--json");

        using var json = JsonDocument.Parse(result.Stdout);
        var root = json.RootElement;
        root.GetProperty("compatible").GetBoolean().Should().BeFalse();
        root.GetProperty("breaking").GetInt32().Should().Be(2);
        var finding = root.GetProperty("findings").EnumerateArray().Single(f => f.GetProperty("code").GetString() == "CMP004");
        finding.GetProperty("impact").GetString().Should().Be("breaking");
        finding.GetProperty("address").GetString().Should().Be("0x2000");
        finding.GetProperty("candidate").GetString().Should().Be("UNSIGNED16");
        finding.GetProperty("affected").EnumerateArray().Select(a => a.GetString()).Should().Equal("controlProgram", "existingConfigurations", "commissioning", "service");
    }

    [Fact]
    public void Run_Sarif_PointsAtTheLinesOfTheCandidate()
    {
        var result = Run("--baseline", "old.eds", "--candidate", "broken.eds", "--format", "sarif", "-o", "out.sarif");

        result.ExitCode.Should().Be(1);
        result.Stdout.Should().BeEmpty();
        using var json = JsonDocument.Parse(File.ReadAllText("out.sarif"));
        ReportSnapshotTests.SarifSchema.Value.Evaluate(json.RootElement).IsValid.Should().BeTrue();
        var results = json.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray()
            .ToDictionary(r => r.GetProperty("ruleId").GetString()!, r => r);
        Line(results["CMP020"]).Should().Be(LineOf("broken.eds", "BaudRate_250"));
        Line(results["CMP004"]).Should().Be(LineOf("broken.eds", "[2000]") + 3);
        results["CMP004"].GetProperty("level").GetString().Should().Be("error");
        results["CMP028"].GetProperty("level").GetString().Should().Be("note");
        results["CMP004"].GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("artifactLocation").GetProperty("uri").GetString().Should().Be("broken.eds");

        static int Line(JsonElement result)
            => result.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32();
    }

    [Fact]
    public void Run_SarifOfCommentedHeaderAndRepeatedKey_PointsAtTheValueThatCounts()
    {
        File.WriteAllText("odd.eds", File.ReadAllText("broken.eds")
            .Replace("[2000]", "[2000] ; the pressure", StringComparison.Ordinal));
        var type = LineOf("odd.eds", "[2000]") + 3;
        var lines = File.ReadAllLines("odd.eds").ToList();
        lines.Insert(type, lines[type - 1]);
        File.WriteAllLines("odd.eds", lines);

        using var json = JsonDocument.Parse(Run("--baseline", "old.eds", "--candidate", "odd.eds", "--format", "sarif").Stdout);

        json.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray()
            .Single(r => r.GetProperty("ruleId").GetString() == "CMP004")
            .GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32()
            .Should().Be(type + 1);
    }

    [Fact]
    public void Run_SarifOfRemovedEntries_FallsBackToWhatIsThere()
    {
        File.WriteAllText("less.eds", (Samples.CleanEds + Added)
            .Replace("[2000]", "[2001]", StringComparison.Ordinal).Replace("1=0x2000", "1=0x2001", StringComparison.Ordinal)
            .Replace("[1018sub3]", ";[1018sub3]", StringComparison.Ordinal).Replace("SubNumber=4", "SubNumber=3", StringComparison.Ordinal));

        using var json = JsonDocument.Parse(Run("--baseline", "old.eds", "--candidate", "less.eds", "--format", "sarif").Stdout);
        var removed = json.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray()
            .Where(r => r.GetProperty("ruleId").GetString() == "CMP001")
            .Select(r => r.GetProperty("locations")[0])
            .ToDictionary(
                l => l.GetProperty("logicalLocations")[0].GetProperty("name").GetString()!,
                l => l.GetProperty("physicalLocation").TryGetProperty("region", out var region) ? region.GetProperty("startLine").GetInt32() : 0);

        removed["0x1018:03"].Should().Be(LineOf("less.eds", "[1018]"));
        removed["0x2000"].Should().Be(0);

        using var report = JsonDocument.Parse(Run("--baseline", "old.eds", "--candidate", "less.eds", "--format", "json").Stdout);
        report.RootElement.GetProperty("findings").EnumerateArray()
            .Where(f => f.GetProperty("code").GetString() == "CMP001").Should().AllSatisfy(f => HasNoAttribute(f).Should().BeTrue());
        CanOpenFile.Xdd.WriteFile(CanOpenFile.Eds.ReadFile("less.eds"), "less.xdd");
        Run("--baseline", "old.eds", "--candidate", "less.xdd", "--format", "sarif").Stdout.Should().NotContain("startLine");

        static bool HasNoAttribute(JsonElement finding)
            => !finding.TryGetProperty("attribute", out _) && !finding.TryGetProperty("baseline", out _) && !finding.TryGetProperty("candidate", out _);
    }

    [Fact]
    public void Run_XmlAndConfigurations_AreRead()
    {
        var eds = CanOpenFile.Eds.ReadFile("old.eds");
        CanOpenFile.Xdd.WriteFile(eds, "new.xdd");
        var dcf = CanOpenFile.Eds.ConvertToDcf(eds, 5, 250);
        CanOpenFile.Dcf.WriteFile(dcf, "old.dcf");
        dcf.ObjectDictionary.Objects[0x2000].ParameterValue = "7";
        CanOpenFile.Xdc.WriteFile(dcf, "new.xdc");

        Run("--baseline", "old.eds", "--candidate", "new.xdd", "--format", "sarif").ExitCode.Should().Be(0);
        Run("--baseline", "old.dcf", "--candidate", "new.xdc", "--fail-on", "review").Stdout.Should().Contain("CMP017 0x2000");
    }

    [Theory]
    [InlineData("needs a value", "--baseline")]
    [InlineData("Unknown level", "--fail-on", "all")]
    [InlineData("Unknown format", "--format", "xml")]
    [InlineData("Unknown argument", "old.eds")]
    [InlineData("Unknown argument '--fd-compatibility'", "--baseline", "a.xdc", "--candidate", "b.xdc", "--fd-compatibility")]
    [InlineData("Both --baseline and --candidate", "--baseline", "old.eds")]
    [InlineData("Both --baseline and --candidate", "--candidate", "old.eds")]
    [InlineData("Only .eds", "--baseline", "old.txt", "--candidate", "old.eds")]
    [InlineData("Only .eds", "--baseline", "old.eds", "--candidate", "old.cpj")]
    [InlineData("cannot be compared for compatibility", "--baseline", "old.eds", "--candidate", "old.dcf")]
    [InlineData("Cannot read 'gone.eds'", "--baseline", "gone.eds", "--candidate", "old.eds")]
    [InlineData("Cannot read 'gone.eds'", "--baseline", "old.eds", "--candidate", "gone.eds")]
    [InlineData("Cannot read 'gone.dcf'", "--baseline", "gone.dcf", "--candidate", "old.dcf")]
    [InlineData("Cannot write", "--baseline", "old.eds", "--candidate", "same.eds", "--output", "no/such/folder")]
    public void Run_Mistakes_EndWithCode2(string message, params string[] args)
    {
        var result = Run(args);

        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain(message);
    }

    [Theory]
    [InlineData("0x80000100", "0x80000200", 1)] // consumer
    [InlineData("0x40000100", "0x40000200", 1)] // producer
    [InlineData("0x100", "0x200", 0)] // neither
    public void Run_CobIdOfTime_IsBreakingWhenTheDeviceUsesIt(string before, string after, int exitCode)
    {
        File.WriteAllText("time1.eds", WithTime(before));
        File.WriteAllText("time2.eds", WithTime(after));

        var result = Run("--baseline", "time1.eds", "--candidate", "time2.eds");

        result.ExitCode.Should().Be(exitCode);
        result.Stdout.Should().Contain(exitCode == 1 ? "CMP015 0x1012" : "CMP016 0x1012");

        static string WithTime(string cobId) => (Samples.CleanEds + Added)
            .Replace("[OptionalObjects]", "[1012]", StringComparison.Ordinal)
            .Replace("SupportedObjects=0", "ParameterName=TIME\nObjectType=7\nDataType=7\nAccessType=rw\nPDOMapping=0\nDefaultValue=" + cobId, StringComparison.Ordinal)
            .Replace("[ManufacturerObjects]", "[OptionalObjects]\nSupportedObjects=1\n1=0x1012\n\n[ManufacturerObjects]", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("old.eds", "hex.eds")]
    [InlineData("hex.eds", "old.eds")]
    public void Run_MalformedHexNumber_DoesNotAbort(string baseline, string candidate)
    {
        File.WriteAllLines("hex.eds", File.ReadAllLines("old.eds")
            .Select(l => l.StartsWith("VendorNumber=", StringComparison.Ordinal) ? "VendorNumber=0x-1" : l));

        var result = Run("--baseline", baseline, "--candidate", candidate);

        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("CMP011 [DeviceInfo]: VendorNumber");
        result.Stderr.Should().Contain("Warning: 'hex.eds' line " + LineOf("hex.eds", "VendorNumber=") + ": ").And.Contain("0x-1");
        Run("--baseline", baseline, "--candidate", candidate, "-q").Stderr.Should().BeEmpty();
    }

    [Fact]
    public void Run_XmlValueTheReaderReplaces_IsAWarningToo()
    {
        CanOpenFile.Xdc.WriteFile(CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadFile("old.eds"), 5, 250), "old.xdc");
        File.WriteAllText("auto.xdc", File.ReadAllText("old.xdc").Replace("actualBaudRate=\"250 Kbps\"", "actualBaudRate=\"auto-baudRate\"", StringComparison.Ordinal));

        var result = Run("--baseline", "old.xdc", "--candidate", "auto.xdc");

        result.ExitCode.Should().Be(0);
        result.Stderr.Should().StartWith("Warning: 'auto.xdc': ").And.Contain("auto-baudRate");
    }

    [Fact]
    public void Run_SarifOfListedValues_PointsAtTheListThatCounts()
    {
        File.WriteAllText("list1.dcf", Dcf("2=25", "2=Old", "2=Left"));
        File.WriteAllText("list2.dcf", Dcf("2=30", "2=New", "2=Right"));

        using var json = JsonDocument.Parse(Run("--baseline", "list1.dcf", "--candidate", "list2.dcf", "--format", "sarif").Stdout);

        json.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray()
            .Select(r => r.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32())
            .Should().BeEquivalentTo([LineOf("list2.dcf", "2=30"), LineOf("list2.dcf", "2=New"), LineOf("list2.dcf", "2=Right")]);

        // Without an entry in the list, the section of the sub-object counts; an empty one is no entry.
        File.WriteAllText("list3.dcf", Dcf("2=", "2=Old", "2=Left"));
        using var other = JsonDocument.Parse(Run("--baseline", "list1.dcf", "--candidate", "list3.dcf", "--format", "sarif").Stdout);
        other.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32()
            .Should().Be(LineOf("list3.dcf", "ParameterValue=10"));

        // Of a repeated key the last one counts, also when it is empty.
        File.WriteAllText("list4.dcf", Dcf("2=30\n2=", "2=Old", "2=Left"));
        Run("--baseline", "list3.dcf", "--candidate", "list4.dcf").Stdout.Should().NotContain("CMP017");
    }

    [Theory]
    [InlineData("2=25", "2=30", "2=30")]
    [InlineData("02=25", "02=30", "02=30")]
    [InlineData("2=25", "2=25\n02=30", "02=30")] // the last entry of a sub-index counts
    [InlineData("2=25", "02=25\n2=30", "2=30")]
    [InlineData("2=25", "2=30\n02=", "2=30")] // an entry without a value is none
    [InlineData("2=25", "2=1\n02=30\n2=7", "02=30")] // a repeated key keeps its first place
    public void Run_SarifOfListedValue_FindsTheSubIndexInAnySpelling(string before, string after, string expected)
    {
        File.WriteAllText("list1.dcf", Dcf(before, "2=N", "2=D"));
        File.WriteAllText("list2.dcf", Dcf(after, "2=N", "2=D"));

        using var json = JsonDocument.Parse(Run("--baseline", "list1.dcf", "--candidate", "list2.dcf", "--format", "sarif").Stdout);

        var result = json.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray().Should().ContainSingle().Subject;
        result.GetProperty("message").GetProperty("text").GetString().Should().Contain("25 -> 30");
        result.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32()
            .Should().Be(LineOf("list2.dcf", expected));
    }

    [Fact]
    public void Run_SarifOfValueWithoutList_PointsAtTheSubObject()
    {
        File.WriteAllText("sub1.dcf", WithoutList("10"));
        File.WriteAllText("sub2.dcf", WithoutList("11"));

        using var json = JsonDocument.Parse(Run("--baseline", "sub1.dcf", "--candidate", "sub2.dcf", "--format", "sarif").Stdout);

        json.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray()
            .Select(r => r.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32())
            .Should().Equal(LineOf("sub2.dcf", "ParameterValue=5"), LineOf("sub2.dcf", "ParameterValue=11"));

        static string WithoutList(string value)
        {
            var text = Dcf("2=", "2=N", "2=D");
            text = text[..text.IndexOf("[2000Value]", StringComparison.Ordinal)].Replace("ParameterValue=10", "ParameterValue=" + value, StringComparison.Ordinal);
            return text + "[2000sub0]\nParameterName=Count\nObjectType=0x7\nDataType=0x0005\nAccessType=rw\nParameterValue=" + (value == "10" ? "4" : "5") + "\n";
        }
    }

    // A node with the device of old.eds.
    private static void WriteNode(string file, string? value)
    {
        var dcf = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadFile("old.eds"), 5, 500);
        dcf.ObjectDictionary.Objects[0x2000].ParameterValue = value;
        if (Path.GetExtension(file) == ".xdc")
        {
            CanOpenFile.Xdc.WriteFile(dcf, file);
        }
        else
        {
            CanOpenFile.Dcf.WriteFile(dcf, file);
        }
    }

    [Theory]
    [InlineData("review.eds", "60", "breaking", 1, "NOT COMPATIBLE")]
    [InlineData("review.eds", "40", "review", 0, "COMPATIBLE")]
    [InlineData("broken.eds", null, "breaking", 0, "REVIEW NEEDED")]
    [InlineData("broken.eds", null, "review", 1, "REVIEW NEEDED")]
    [InlineData("broken.eds", "60", "never", 0, "NOT COMPATIBLE")]
    public void Run_Configuration_DecidesTheExitCode(string candidate, string? value, string failOn, int exitCode, string verdict)
    {
        WriteNode("node.dcf", value);

        var result = Run("--baseline", "old.eds", "--candidate", candidate, "--configuration", "node.dcf", "--fail-on", failOn);

        result.ExitCode.Should().Be(exitCode);
        result.Stdout.Should().StartWith("old.eds -> " + candidate).And.Contain("\nnode.dcf: " + verdict);
        result.Stderr.Should().BeEmpty();
    }

    [Fact]
    public void Run_SeveralConfigurations_FailsWhenOneBreaks()
    {
        WriteNode("good.dcf", "40");
        WriteNode("bad.xdc", "60");

        var result = Run("--baseline", "old.eds", "--candidate", "review.eds", "--configuration", "good.dcf", "--configuration", "bad.xdc", "--json");

        result.ExitCode.Should().Be(1);
        var configurations = JsonDocument.Parse(result.Stdout).RootElement.GetProperty("configurations").EnumerateArray().ToArray();
        configurations.Select(c => c.GetProperty("file").GetString()).Should().Equal("good.dcf", "bad.xdc");
        configurations.Select(c => c.GetProperty("compatible").GetBoolean()).Should().Equal(true, false);
        configurations.Select(c => c.GetProperty("findings")[0].GetProperty("code").GetString()).Should().Equal("CMP034", "CMP031");
    }

    [Fact]
    public void Run_SarifOfConfigurations_HasWhatMattersForThem()
    {
        WriteNode("good.dcf", "40");
        WriteNode("bad.dcf", "60");

        var result = Run("--baseline", "old.eds", "--candidate", "review.eds", "--configuration", "good.dcf", "--configuration", "bad.dcf", "--format", "sarif");

        var only = JsonDocument.Parse(result.Stdout).RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray().Should().ContainSingle().Subject;
        only.GetProperty("ruleId").GetString().Should().Be("CMP031");
        only.GetProperty("message").GetProperty("text").GetString().Should().StartWith("bad.dcf: 0x2000 Setting: HighLimit 100 -> 50.");
    }

    [Theory]
    [InlineData(1u, 0u)]
    [InlineData(0u, 1u)]
    public void Run_ConfigurationOfAnotherDevice_IsAWarning(uint vendor, uint product)
    {
        var dcf = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadFile("old.eds"), 5, 500);
        dcf.DeviceInfo.VendorNumber += vendor;
        dcf.DeviceInfo.ProductNumber += product;
        CanOpenFile.Dcf.WriteFile(dcf, "other.dcf");

        Run("--baseline", "old.eds", "--candidate", "same.eds", "--configuration", "other.dcf").Stderr
            .Should().Contain("'other.dcf' is the configuration of another device than 'old.eds'");
        Run("--baseline", "old.eds", "--candidate", "same.eds", "--configuration", "other.dcf", "-q").Stderr.Should().BeEmpty();
    }

    [Fact]
    public void Run_ConfigurationThatDoesNotFit_IsAUsageError()
    {
        WriteNode("node.dcf", null);

        Run("--baseline", "old.eds", "--candidate", "same.eds", "--configuration", "same.eds").ExitCode.Should().Be(2);
        Run("--baseline", "node.dcf", "--candidate", "node.dcf", "--configuration", "node.dcf").ExitCode.Should().Be(2);

        var missing = Run("--baseline", "old.eds", "--candidate", "same.eds", "--configuration", "none.dcf");
        missing.ExitCode.Should().Be(2);
        missing.Stderr.Should().Contain("Cannot read 'none.dcf'");
    }

    private static string Dcf(string value, string name, string denotation) => $"""
        [DeviceInfo]
        VendorName=V

        [DeviceComissioning]
        NodeID=5

        [ManufacturerObjects]
        SupportedObjects=1
        1=0x2000

        [2000]
        ParameterName=List
        ObjectType=0x8
        DataType=0x0007
        AccessType=rw
        CompactSubObj=2

        [2000sub2]
        ParameterName=Second
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        ParameterValue=10
        Denotation=None

        [2000Value]
        NrOfEntries=1
        {value}

        [2000Name]
        NrOfEntries=1
        {name}

        [2000Denotation]
        NrOfEntries=1
        {denotation}

        """;

    [Fact]
    public void Run_BrokenXml_IsReported()
    {
        File.WriteAllText("broken.xdd", "<no");

        Run("--baseline", "old.eds", "--candidate", "broken.xdd").Stderr.Should().StartWith("Cannot read 'broken.xdd'");
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("/?")]
    public void Run_Help_IsShown(string option)
    {
        Run(option).Stdout.Should().Contain("--fail-on");
        Cli.Run("--help").Stdout.Should().Contain("compatibility");
    }

    [Fact]
    public void Run_ListRules_ListsEveryRule()
    {
        Run("--list-rules").Stdout.TrimEnd().Split('\n').Should().HaveCount(CompatibilityRules.All.Count)
            .And.Contain(l => l.StartsWith("CMP001  breaking   Object or sub-object removed.", StringComparison.Ordinal));
        using var json = JsonDocument.Parse(Run("--list-rules", "--format", "json").Stdout);
        json.RootElement.GetArrayLength().Should().Be(CompatibilityRules.All.Count);
    }
}
