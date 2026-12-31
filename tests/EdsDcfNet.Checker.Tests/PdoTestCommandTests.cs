namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
using EdsDcfNet.Checker;
using Xunit;

[Collection("CheckerConsole")]
public sealed class PdoTestCommandTests : IDisposable
{
    [Fact]
    public void CanOpenFd_ProgrammaticFrameWithNoDlcHasASeparateFailure()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var tests = Path.ChangeExtension(path, ".pdotests.json");
        var device = CanOpenFile.Xdc.ReadFile(path);
        var original = PdoTesting.CanOpenPdoTests.LoadFile(tests, device.DeviceInfo.Protocol).Single();
        var invalid = original with { Frame = original.Frame.Take(10).ToArray() };
        var run = new PdoTestRun(path, tests, PdoTesting.CanOpenPdoTests.Run(device, [invalid]));
        using var output = new StringWriter();
        PdoTestReports.WriteText(output, run, true);
        output.ToString().Should().Contain("CAN FD DLC");
        output.GetStringBuilder().Clear();
        PdoTestReports.WriteJson(output, run, true);
        output.ToString().Should().Contain("frameLengthInvalid");
        output.GetStringBuilder().Clear();
        PdoTestReports.WriteSarif(output, run, AppContext.BaseDirectory);
        using var json = JsonDocument.Parse(output.ToString());
        json.RootElement.GetProperty("runs")[0].GetProperty("results")[0].GetProperty("ruleId").GetString().Should().Be("PDT006");
    }

    private const string Pdo = """

        [2000]
        ParameterName=Position
        ObjectType=0x7
        DataType=0x0003
        AccessType=ro
        PDOMapping=1

        [1A00]
        ParameterName=TPDO1 mapping
        ObjectType=0x9
        SubNumber=2

        [1A00sub0]
        ParameterName=Number of entries
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=1
        PDOMapping=0

        [1A00sub1]
        ParameterName=Entry 1
        ObjectType=0x7
        DataType=0x0007
        AccessType=rw
        DefaultValue=0x20000010
        PDOMapping=0

        [OptionalObjects]
        SupportedObjects=1
        1=0x1A00

        [ManufacturerObjects]
        SupportedObjects=1
        1=0x2000

        """;

    private const string Tests = """
        {
          "pdoTests": 1,
          "tests": [
            { "name": "Backwards", "pdo": "TPDO1", "frame": "FF FF", "expected": [ { "object": "0x2000:00", "value": "-1" } ] },
            { "name": "Forwards", "pdo": "TPDO1", "frame": "01 00", "expected": [ { "object": "0x2000:00", "value": "1" } ] }
          ]
        }
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "edsdcf-pdo-" + Guid.NewGuid().ToString("N"));
    private readonly string _previousDirectory = Directory.GetCurrentDirectory();

    public PdoTestCommandTests()
    {
        Directory.CreateDirectory(_dir);
        Directory.SetCurrentDirectory(_dir);
        File.WriteAllText("device.eds", Samples.CleanEds + Pdo);
        File.WriteAllText("device.pdotests.json", Tests);
        File.WriteAllText("unsigned.eds", (Samples.CleanEds + Pdo).Replace("DataType=0x0003", "DataType=0x0006", StringComparison.Ordinal));
    }

    public void Dispose()
    {
        Directory.SetCurrentDirectory(_previousDirectory);
        Directory.Delete(_dir, recursive: true);
    }

    private static (int ExitCode, string Stdout, string Stderr) Run(params string[] args) => Cli.Run(["pdo-test", .. args]);

    private static string[] LinesOf(string text) => [.. text.Split('\n').Select(l => l.TrimEnd())];

    private static int LineOf(string file, string text) => Array.IndexOf(File.ReadAllLines(file), text) + 1;

    [Fact]
    public void Run_FileBesideTheDevice_IsTakenByItself()
    {
        var result = Run("device.eds");

        result.Should().Be((0, result.Stdout, string.Empty));
        LinesOf(result.Stdout).Should().Equal(
            "device.eds: PASSED (device.pdotests.json)",
            "  passed TPDO1 Backwards",
            "  passed TPDO1 Forwards",
            string.Empty,
            "2 test case(s): 2 passed, 0 failed.",
            string.Empty);
    }

    [Fact]
    public void Run_OtherDataType_FailsAndNamesTheValues()
    {
        var result = Run("unsigned.eds", "--tests", "device.pdotests.json", "--quiet", "--format", "text");

        result.ExitCode.Should().Be(1);
        LinesOf(result.Stdout).Should().Equal(
            "unsigned.eds: FAILED (device.pdotests.json)",
            "  failed TPDO1 Backwards",
            "    0x2000:00 expected -1, got 65535",
            string.Empty,
            "2 test case(s): 1 passed, 1 failed.",
            string.Empty);
    }

    [Fact]
    public void Run_Json_HasCountsAndDeviations()
    {
        var result = Run("unsigned.eds", "--tests", "device.pdotests.json", "--json");

        using var json = JsonDocument.Parse(result.Stdout);
        var root = json.RootElement;
        (root.GetProperty("passed").GetInt32(), root.GetProperty("failed").GetInt32()).Should().Be((1, 1));
        var results = root.GetProperty("results");
        results.GetArrayLength().Should().Be(2);
        results[0].GetProperty("frame").GetString().Should().Be("FF FF");
        var deviation = results[0].GetProperty("deviations")[0];
        deviation.GetProperty("code").GetString().Should().Be("PDT001");
        deviation.GetProperty("object").GetString().Should().Be("0x2000:00");
        deviation.GetProperty("actual").GetString().Should().Be("65535");

        using var quiet = JsonDocument.Parse(Run("unsigned.eds", "--tests", "device.pdotests.json", "--json", "-q").Stdout);
        quiet.RootElement.GetProperty("results").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public void Run_Sarif_PointsAtTheMappingEntryAndTheObject()
    {
        File.WriteAllText("all.json", """
            {"pdoTests":1,"tests":[
              {"name":"differs","pdo":"TPDO1","frame":"FF FF","expected":[{"object":"0x2000:00","value":"-1"}]},
              {"name":"gone","pdo":"TPDO1","frame":"FF FF","expected":[{"object":"0x2001:00","value":"-1"}]},
              {"name":"short","pdo":"TPDO1","frame":"FF","expected":[{"object":"0x2000:00","value":"-1"}]},
              {"name":"missing","pdo":"TPDO2","frame":"FF","expected":[{"object":"0x2000:00","value":"-1"}]}]}
            """);

        var result = Run("unsigned.eds", "--tests", "all.json", "--format", "sarif", "-o", "out.sarif");

        result.Should().Be((1, string.Empty, string.Empty));
        using var json = JsonDocument.Parse(File.ReadAllText("out.sarif"));
        ReportSnapshotTests.SarifSchema.Value.Evaluate(json.RootElement).IsValid.Should().BeTrue();
        var run = json.RootElement.GetProperty("runs")[0];
        run.GetProperty("tool").GetProperty("driver").GetProperty("rules").GetArrayLength().Should().Be(6);
        JsonElement[] results = [.. run.GetProperty("results").EnumerateArray()];
        results.Select(r => r.GetProperty("ruleId").GetString()).Should().Equal("PDT001", "PDT002", "PDT003", "PDT004");
        results.Select(r => r.GetProperty("ruleIndex").GetInt32()).Should().Equal(0, 1, 2, 3);
        results[0].GetProperty("message").GetProperty("text").GetString().Should().Be("Test case 'differs', TPDO1 with FF FF: 0x2000:00 expected -1, got 65535.");
        results[3].GetProperty("message").GetProperty("text").GetString().Should().Contain("no such PDO");

        Line(results[0].GetProperty("locations")[0]).Should().Be(LineOf("unsigned.eds", "[1A00sub1]"));
        Line(results[1].GetProperty("locations")[0]).Should().Be(LineOf("unsigned.eds", "[1A00]"));
        Line(results[3].GetProperty("locations")[0]).Should().BeNull();
        Line(results[0].GetProperty("relatedLocations")[0]).Should().Be(LineOf("unsigned.eds", "[2000]"));
        results[1].TryGetProperty("relatedLocations", out _).Should().BeFalse();

        static int? Line(JsonElement location)
            => location.GetProperty("physicalLocation").TryGetProperty("region", out var region) ? region.GetProperty("startLine").GetInt32() : null;
    }

    [Fact]
    public void Run_PdoThatIsGone_Fails()
    {
        File.WriteAllText("off.eds", (Samples.CleanEds + Pdo).Replace("DefaultValue=1\n", "DefaultValue=0\n", StringComparison.Ordinal).Replace("DefaultValue=1\r\n", "DefaultValue=0\r\n", StringComparison.Ordinal));

        var result = Run("off.eds", "--tests", "device.pdotests.json");

        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("    The file has no such PDO, or none whose mapping describes a CAN frame.");
    }

    [Theory]
    [InlineData("device.dcf")]
    [InlineData("device.xdd")]
    [InlineData("device.xdc")]
    public void Run_OtherFormats_AreRead(string file)
    {
        var eds = CanOpenFile.Eds.ReadFile("device.eds");
        var dcf = CanOpenFile.EdsToDcf(eds, 5, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), 250);
        switch (Path.GetExtension(file))
        {
            case ".dcf": CanOpenFile.Dcf.WriteFile(dcf, file); break;
            case ".xdc": CanOpenFile.Xdc.WriteFile(dcf, file); break;
            default: CanOpenFile.Xdd.WriteFile(eds, file); break;
        }

        Run(file).ExitCode.Should().Be(0);
        Run(file, "--format", "json", "--output", "out.json").Should().Be((0, string.Empty, string.Empty));

        // The lines of an XML file are not known.
        File.WriteAllText("other.json", Tests.Replace("\"-1\"", "\"-2\"", StringComparison.Ordinal));
        var sarif = Run(file, "--tests", "other.json", "--format", "sarif");
        sarif.ExitCode.Should().Be(1);
        sarif.Stdout.Contains("startLine", StringComparison.Ordinal).Should().Be(file.EndsWith(".dcf", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("A device description is needed.")]
    [InlineData("Only .eds, .xdd, .dcf and .xdc files can be tested.", "device.cpj")]
    [InlineData("Only one device description can be tested at a time.", "device.eds", "unsigned.eds")]
    [InlineData("Unknown option '--test'.", "device.eds", "--test")]
    [InlineData("Unknown format 'xml'. Use text, json or sarif.", "device.eds", "--format", "xml")]
    [InlineData("Option '--tests' needs a value.", "device.eds", "--tests")]
    [InlineData("Cannot read 'unsigned.pdotests.json': ", "unsigned.eds")]
    [InlineData("Cannot read 'device.eds': ", "device.eds", "--tests", "device.eds")]
    [InlineData("Cannot read 'gone.eds': ", "gone.eds", "--tests", "device.pdotests.json")]
    [InlineData("'empty.json' has no test cases.", "device.eds", "--tests", "empty.json")]
    [InlineData("Cannot write '.': ", "device.eds", "-o", ".")]
    public void Run_WhatCannotRun_ExitsWith2(string message, params string[] args)
    {
        File.WriteAllText("empty.json", """{"pdoTests":1,"tests":[]}""");

        var result = Run(args);

        result.ExitCode.Should().Be(2);
        result.Stdout.Should().BeEmpty();
        result.Stderr.Should().StartWith(message);
    }

    [Fact]
    public void Run_ReplacedValue_IsAWarning()
    {
        File.WriteAllText("odd.eds", (Samples.CleanEds + Pdo).Replace("DataType=0x0003", "DataType=oops", StringComparison.Ordinal));

        Run("odd.eds", "--tests", "device.pdotests.json").Stderr.Should().StartWith("Warning: 'odd.eds'");
        Run("odd.eds", "--tests", "device.pdotests.json", "-q").Stderr.Should().BeEmpty();
    }

    [Fact]
    public void Run_Help_ShowsTheOptions()
    {
        Run("--help").Stdout.Should().Contain("--tests <file>");
        Run("-h").Stdout.Should().Be(Run("--help").Stdout);
        Run("/?").Stdout.Should().Be(Run("--help").Stdout);
        Cli.Run("--help").Stdout.Should().Contain("edsdcf-check pdo-test");
        FluentActions.Invoking(() => PdoTestCommand.Run(null!)).Should().Throw<ArgumentNullException>();
    }
}
