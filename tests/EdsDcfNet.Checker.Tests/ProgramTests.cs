namespace EdsDcfNet.Checker.Tests;

using AwesomeAssertions;
using EdsDcfNet.Tests;
using EdsDcfNet.Checker;
using Xunit;

/// <summary>Arguments, output formats and exit codes of <c>edsdcf-check</c>.</summary>
[Collection("CheckerConsole")]
public sealed class ProgramTests : IDisposable
{
    // A clean EDS plus one duplicate key (INI003, warning); a DCF without [DeviceInfo]
    // (reader abort, LIB002) and with a NodeID out of range (DCF002).
    private const string WarningOnly = CleanEds + "\n[Comments]\nLines=0\nLines=0\n";
    private const string WithError = "[DeviceComissioning]\nNodeID=200\n";

    private const string CleanEds = Samples.CleanEds;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "edsdcf-cli-" + Guid.NewGuid().ToString("N"));

    public ProgramTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("/?")]
    public void Main_Help_PrintsUsageAndReturnsZero(string arg)
    {
        var (exitCode, stdout, _) = Run(arg);

        exitCode.Should().Be(0);
        stdout.Should().Contain("Usage:").And.Contain("edsdcf-check [options]");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CanOpenFd_DeclaredRoles(bool compatible)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var result = compatible ? Run("--fd-compatibility", "--fd-roles", "time", path) : Run("--fd-roles", "time", path);
        result.Stdout.Should().Contain("FD_MANDATORY").And.Contain("0x1012");
        Run("--fd-roles", "1", path).ExitCode.Should().Be(2);
    }

    [Fact]
    public void CanOpenFd_StrictReadingAndOfflineSchemaAreOptIn()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var bad = Write("header.xdc", File.ReadAllText(path).Replace("<ProfileName>Counter</ProfileName>", ""));
        Run(bad).ExitCode.Should().Be(0);
        Run("--fd-strict", path).ExitCode.Should().Be(0);
        var wide = Write("wide.xdc", "");
        File.WriteAllText(wide, File.ReadAllText(path), System.Text.Encoding.Unicode);
        Run(wide).ExitCode.Should().Be(0);
        Run("--fd-strict", wide).Stdout.Should().Contain("LIB002").And.Contain("UTF-8");
        Run("--fd-strict", bad).Stdout.Should().Contain("LIB002").And.Contain("ProfileName");
        Run("--fd-strict", "--severity", "LIB002=none", bad).ExitCode.Should().Be(0);
        Run("--fd-strict", "--fd-compatibility", path).ExitCode.Should().Be(2);
        Run("--fd-schema", _dir, path).ExitCode.Should().Be(2);
        Run("--fd-schema", " ", path).ExitCode.Should().Be(2);
        Run("--fd-schema").ExitCode.Should().Be(2);
        foreach (var name in new[] { "CommonElements", "ISO15745ProfileContainer", "ProfileBody_Device_CANopenFD",
            "ProfileBody_Network_CANopenFD", "CANopenFD_Base" })
        {
            var rule = name == "CANopenFD_Base" ? "<xs:element name='ISO15745ProfileContainer' type='xs:string'/>" : "";
            Write(name + ".xsd", $"<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema' targetNamespace='http://www.canopenfd.org/xml/1.0'>{rule}</xs:schema>");
        }
        Run("--fd-schema", _dir, path).Stdout.Should().Contain("LIB002").And.Contain("schema validation failed");
        Run("--fd-schema", _dir, Write("classic.eds", CleanEds)).ExitCode.Should().Be(0);
        if (Environment.GetEnvironmentVariable("CIA1311_DIR") is { Length: > 0 } directory)
            Run("--fd-schema", directory, path).ExitCode.Should().Be(0);
    }

    [Theory]
    [InlineData("Encoder.xdc", "0x60040020", "0x65010020", "0x1A00:01")]
    [InlineData("Slope.xdc", "0x60200010", "0x60100010", "0x1A00:02")]
    [InlineData("Valve.xdc", "0x63000110", "0x63010110", "0x1600:02")]
    [InlineData("HydraulicDrive.xdc", "0x65000120", "0x65010120", "0x1600:02")]
    [InlineData("Axes.xdc", "0x68400010", "0x60400010", "0x1600:02")]
    [InlineData("Inverter.xdc", "0x60440010", "0x60430010", "0x1A00:03")]
    [InlineData("Gateway.xdc", "0x00000180", "0x00000181", "0x0060")]
    [InlineData("GatewayDual.xdc", "actualValue=\"3\"", "actualValue=\"4\"", "0x6410:01")]
    public void CanOpenFd_ProfileMapping(string file, string original, string wrong, string location)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", file);
        Run("--profiles", path).ExitCode.Should().Be(0);
        var broken = Write("broken.xdc", File.ReadAllText(path).Replace(original, wrong));
        Run("--profiles", broken).Stdout.Should().Contain("error FD_PROFILE").And.Contain(location);
    }

    [Fact]
    public void CanOpenFd_ReservedDictionaryType()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var xml = File.ReadAllText(path).Replace("dataType=\"1B\"", "dataType='17'");
        Run("--fd-strict", Write("reserved.xdc", xml)).Stdout.Should().Contain("error FD_RESERVED").And.Contain("0x2000");
    }

    [Fact]
    public void CanOpenFd_IoProfile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Inputs.xdc");
        Run("--profiles", path).ExitCode.Should().Be(0);
        var xml = File.ReadAllText(path);
        var start = xml.IndexOf("Inputs 1 to 8", StringComparison.Ordinal);
        var invalid = Write("broken.xdc", xml[..start] + xml[start..].Replace("accessUSDO=\"ro\"", "accessUSDO=\"rw\""));
        Run("--profiles", invalid).Stdout.Should().Contain("error FD_PROFILE").And.Contain("0x6000:01");
    }

    [Fact]
    public void Main_NoInputs_ReturnsTwo()
    {
        var (exitCode, _, stderr) = Run();

        exitCode.Should().Be(2);
        stderr.Should().Contain("Usage:");
    }

    [Fact]
    public void Main_UnknownOption_ReturnsTwo()
    {
        var (exitCode, _, stderr) = Run("--bogus", "x.eds");

        exitCode.Should().Be(2);
        stderr.Should().Contain("Unknown option '--bogus'.");
    }

    [Fact]
    public void Main_MissingPath_ReturnsTwo()
    {
        var missing = Path.Combine(_dir, "missing.eds");

        var (exitCode, _, stderr) = Run(missing);

        exitCode.Should().Be(2);
        stderr.Should().Contain("File or directory not found: " + missing);
    }

    [Fact]
    public void Main_OnlyUnsupportedFiles_ReturnsTwo()
    {
        var unsupported = Write("device.txt", "<xml/>");

        var (exitCode, _, stderr) = Run(unsupported);

        exitCode.Should().Be(2);
        stderr.Should().Contain("Skipping '" + unsupported + "'").And.Contain("No supported device files were checked.");
    }

    [Fact]
    public void Main_WarningsOnly_ReturnsZeroAndPrintsThem()
    {
        var eds = Write("a.eds", WarningOnly);

        var (exitCode, stdout, _) = Run("--no-library", eds);

        exitCode.Should().Be(0);
        stdout.Should().Contain("warning INI003").And.Contain(eds + ": OK (0 error(s), ");
    }

    [Fact]
    public void Main_CleanFile_ReturnsZero()
    {
        var eds = Write("clean.eds", CleanEds);

        var (exitCode, stdout, _) = Run(eds);

        exitCode.Should().Be(0);
        stdout.Should().Contain(eds + ": OK (0 error(s), 0 warning(s))");
    }

    [Fact]
    public void Main_WarningsAsErrors_ReturnsOne()
    {
        var eds = Write("a.eds", WarningOnly);

        Run("--no-library", "--warnings-as-errors", eds).ExitCode.Should().Be(1);
    }

    [Fact]
    public void Main_Quiet_HidesWarnings()
    {
        var eds = Write("a.eds", WarningOnly);

        var (_, stdout, _) = Run("--no-library", "-q", eds);

        stdout.Should().NotContain("INI003");
    }

    [Fact]
    public void Main_Errors_ReturnsOne()
    {
        var dcf = Write("a.dcf", WithError);

        var (exitCode, stdout, _) = Run(dcf);

        exitCode.Should().Be(1);
        stdout.Should().Contain(dcf + ": INVALID").And.Contain("error DCF002").And.Contain("error LIB002");
    }

    [Fact]
    public void Main_NoLibrary_SkipsReaderCodes()
    {
        var dcf = Write("a.dcf", WithError);

        var (_, stdout, _) = Run("--no-library", dcf);

        stdout.Should().Contain("DCF002").And.NotContain("INVALID_NODE_ID").And.NotContain("LIB00");
    }

    [Fact]
    public void Main_Json_PrintsMachineReadableReport()
    {
        var dcf = Write("a.dcf", WithError);

        var (exitCode, stdout, _) = Run("--json", "--quiet", "--no-library", dcf);

        exitCode.Should().Be(1);
        using var json = System.Text.Json.JsonDocument.Parse(stdout);
        var file = json.RootElement[0];
        file.GetProperty("valid").GetBoolean().Should().BeFalse();
        file.GetProperty("errors").GetInt32().Should().BeGreaterThan(0);
        file.GetProperty("findings").EnumerateArray()
            .Should().OnlyContain(f => f.GetProperty("severity").GetString() == "error");
    }

    [Fact]
    public void Main_DirectoryWithoutCheckableFiles_ReturnsZero()
    {
        Write("readme.txt", "x");

        var (exitCode, stdout, _) = Run(_dir);

        exitCode.Should().Be(0);
        stdout.Should().Contain("Checked 0 file(s)");
    }

    [Fact]
    public void CheckFile_NoLibrary_ReturnsRawFindingsOnly()
    {
        var dcf = Write("a.dcf", WithError);

        var findings = Program.CheckFile(dcf, runLibrary: false);

        findings.Should().Contain(f => f.Code == "DCF002");
        findings.Should().NotContain(f => f.Code.Contains('_'));
    }

    [Fact]
    public void XmlReaderFinding_OnlyUncodedDiagnosticsUseLib001()
    {
        var diagnostic = new Diagnostics.ParseDiagnostic(Diagnostics.ParseSeverity.Error, "", "/example", "Invalid value");
        var overrides = new Dictionary<string, Validation.IniValidationSeverity?>();
        var finding = Program.XmlReaderFinding("example.xdd", diagnostic, overrides);
        finding!.Code.Should().Be("LIB001");
        finding.Severity.Should().Be(Validation.IniValidationSeverity.Error);
        overrides["LIB001"] = null;
        Program.XmlReaderFinding("example.xdd", diagnostic, overrides).Should().BeNull();
    }

    [Fact]
    public void CanOpenFd_CompatibilityIsOptInAndPreservesOverrides()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var xml = File.ReadAllText(path).Replace("nodeID=\"7\"", "nodeID=\"0\"")
            .Replace("actualValue=\"0x187\"", "defaultValue=\"$NODEID+0x180\"");
        var input = Write("legacy.xdc", xml);
        Run(input).ExitCode.Should().Be(1);
        var result = Run("--fd-compatibility", input);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("warning FD_VALUE").And.Contain("XDD_LEGACY_ATTRIBUTE");
        Run("--fd-compatibility", "--warnings-as-errors", input).ExitCode.Should().Be(1);
        Run("--fd-compatibility", "--severity", "FD_VALUE=error", input).ExitCode.Should().Be(1);
        var broken = Write("bad.xdc", xml.Replace("$NODEID+0x180", "$NODEID+0x40000180"));
        Run("--fd-compatibility", broken).Stdout.Should().Contain("error FD_PDO_PARAMETER");
    }

    [Fact]
    public void CanOpenFd_MissingPermissionReportsTheXmlRule()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var input = Write("missing.xdc", File.ReadAllText(path).Replace("accessUSDO=\"no\"", ""));
        var result = Run(input);
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("FD_ATTRIBUTE").And.Contain("accessUSDO");
        Run("--severity", "FD_ATTRIBUTE=none", input).ExitCode.Should().Be(0);
    }

    [Fact]
    public void CanOpenFd_ValidationComparisonAndFrames()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc");
        var xml = File.ReadAllText(path);
        var document = System.Xml.Linq.XDocument.Parse(xml);
        foreach (var e in document.Descendants().ToList())
        {
            if (e.Name.LocalName == "deviceCommissioning")
                e.Remove();
            e.Attribute("actualValue")?.Remove();
        }
        var xdd = Write("1234ABCD_Probe.xdd", document.ToString().Replace("Probe.xdc", "1234ABCD_Probe.xdd"));
        Run(xdd, path).ExitCode.Should().Be(0);
        Run("--format", "sarif", xdd).Stdout.Should().Contain("FD_PDO_PARAMETER");
        var version = Write("version.xdc", xml.Replace("fileVersion=\"1\"", "fileVersion=\"vendor\""));
        Run(version).Stdout.Should().Contain("XDD_FILE_VERSION_NOT_NUMERIC");
        Run("--warnings-as-errors", version).ExitCode.Should().Be(1);
        Run("--severity", "LIB001=none", "--warnings-as-errors", version).ExitCode.Should().Be(1);
        Run("--severity", "LIB001=error", version).ExitCode.Should().Be(0);
        Run("--severity", "XDD_FILE_VERSION_NOT_NUMERIC=error", version).ExitCode.Should().Be(1);
        Run("--severity", "xdd_file_version_not_numeric=none", "--warnings-as-errors", version).ExitCode.Should().Be(0);
        Program.CheckFile(version, new Validation.CanOpenIniValidationOptions
        {
            SeverityOverrides = new Dictionary<string, Validation.IniValidationSeverity?> { ["xdd_file_version_not_numeric"] = null }
        }).Should().BeEmpty();
        Run("pdo-test", xdd, "--tests", Path.ChangeExtension(path, ".pdotests.json")).ExitCode.Should().Be(0);
        Run("compatibility", "--baseline", xdd, "--candidate", xdd, "--configuration", path).ExitCode.Should().Be(0);
        var pdo = Run("pdo-test", path);
        pdo.ExitCode.Should().Be(0);
        pdo.Stdout.Should().Contain("0x2000:00 at bit 0").And.Contain("0x2001:00 at bit 64");
        var cases = File.ReadAllText(Path.ChangeExtension(path, ".pdotests.json"));
        var disabled = Write("disabled.xdc", xml.Replace("name=\"Entries\" dataType=\"05\"", "name=\"Entries\" dataType=\"05\" actualValue=\"0\""));
        Run("pdo-test", disabled, "--tests", Path.ChangeExtension(path, ".pdotests.json")).Stdout.Should().Contain("Mapping disabled.");
        var shortCase = Write("short.json", cases.Replace(" 34 12 AA 55", ""));
        var failure = Run("pdo-test", path, "--tests", shortCase);
        failure.ExitCode.Should().Be(1);
        failure.Stdout.Should().Contain("Frame too short");
        Run("pdo-test", path, "--tests", shortCase, "--format", "sarif").Stdout.Should().Contain("PDT003");
        var prefixOnly = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(shortCase))!;
        prefixOnly["tests"]![0]!["expected"]!.AsArray().RemoveAt(1);
        Run("pdo-test", path, "--tests", Write("prefix.json", prefixOnly.ToJsonString()), "--format", "sarif")
            .Stdout.Should().Contain("Frame too short for the complete mapping");
        var limited = Write("limited.xdc", xml.Replace("</CANopenFDObjectList>", """
            <CANopenFDDataObject index="1042" name="Limit" objectType="7" dataType="06">
              <CANopenFDDataElement subIndex="00" name="Limit" dataType="06" defaultValue="32"/>
            </CANopenFDDataObject></CANopenFDObjectList>
            """));
        var padded = Write("padded.json", cases.Replace("AA 55", string.Join(" ", Enumerable.Repeat("00", 38))));
        Run("pdo-test", limited, "--tests", padded).Stdout.Should().Contain("1042h");
        using var report = System.Text.Json.JsonDocument.Parse(Run("pdo-test", limited, "--tests", padded, "--format", "sarif").Stdout);
        report.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray()
            .Select(r => r.GetProperty("ruleId").GetString()).Should().Contain("PDT005").And.NotContain("PDT004");
        var badMapping = Write("mapping.xdc", File.ReadAllText(limited).Replace("0x20010010", "0x20010007"));
        Run("pdo-test", badMapping, "--tests", padded).Stdout.Should().Contain("1042h").And.Contain("Expected 8");
        var invalid = Write("invalid.xdc", xml.Replace("0x187", "0x101"));
        var result = Run("--json", invalid);
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("FD_PDO_PARAMETER");
        Run("--format", "sarif", invalid).Stdout.Should().Contain("FD_PDO_PARAMETER");
        Run("--severity", "FD_PDO_PARAMETER=none", invalid).ExitCode.Should().Be(0);
        Run("--profile", "406", path).Stdout.Should().Contain("FD_PROFILE_UNSUPPORTED");
        Run("--profile", "402", path).Stdout.Should().Contain("FD_PROFILE_UNSUPPORTED");
        var broken = Write("broken.xdd", "<xml");
        Run(broken).ExitCode.Should().Be(1);
        Run("--severity", "LIB002=none", broken).ExitCode.Should().Be(0);
        Run("--severity", "LIB002=warning", broken).ExitCode.Should().Be(0);
        Run("pdo-test", path, "--tests", Write("bad.json", "{}")).ExitCode.Should().Be(2);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static (int ExitCode, string Stdout, string Stderr) Run(params string[] args) => Cli.Run(args);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CanOpenFd_DictionaryMatrix(bool xdc)
    {
        var name = FdDictionaryMatrix.Name(xdc);
        var good = FdDictionaryMatrix.Positive(xdc);
        Run("--fd-strict", "--profiles", Write(name, good)).ExitCode.Should().Be(0);
        foreach (var (id, xml, code, path) in FdDictionaryMatrix.Mutations(good))
        {
            var result = Run("--fd-strict", "--profiles", Write(name, xml));
            result.ExitCode.Should().Be(1, "FD-{0}", id);
            result.Stdout.Should().Contain("error " + code).And.Contain(id == 55 ? "ProfileName" : "[" + path + "]");
        }
    }
}
