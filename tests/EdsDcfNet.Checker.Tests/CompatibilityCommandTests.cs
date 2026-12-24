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
