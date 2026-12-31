namespace EdsDcfNet.Checker.Tests;

using AwesomeAssertions;
using Xunit;

[Collection("CheckerConsole")]
public sealed class ProfileOptionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "edsdcf-profile-" + Guid.NewGuid().ToString("N"));

    public ProfileOptionTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Main_ProfilesOptIn_ReportsMissingObjectAsWarning()
    {
        var path = WriteDeclaredInputs();
        Cli.Run(path).Stdout.Should().NotContain("PRF");
        var result = Cli.Run("--profiles", path);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("PRF001").And.Contain("6000");
        Cli.Run("--profiles", "--warnings-as-errors", path).ExitCode.Should().Be(1);
    }

    [Theory]
    [InlineData("json")]
    [InlineData("sarif")]
    public void Main_ProfileFinding_IsIncludedInStructuredReports(string format)
    {
        var result = Cli.Run("--profiles", "--format", format, WriteDeclaredInputs());
        result.ExitCode.Should().Be(0);
        using var json = System.Text.Json.JsonDocument.Parse(result.Stdout);
        result.Stdout.Should().Contain("PRF001").And.Contain("6000");
    }

    [Fact]
    public void Main_ProfileOverride_EnablesCheckingAndSupportsSeverityOverride()
    {
        var result = Cli.Run("--profile", "401", "--severity", "PRF001=error", WriteDeclaredInputs());
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("error PRF001");
        Cli.Run("--profiles", "--severity", "PRF001=none", WriteDeclaredInputs()).Stdout.Should().NotContain("PRF001");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("-1")]
    [InlineData("bad")]
    public void Main_InvalidProfileNumber_ReturnsUsageError(string number)
    {
        Cli.Run("--profile", number, WriteDeclaredInputs()).ExitCode.Should().Be(2);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("65535")]
    public void Main_ProfileNumberAtBoundary_IsAccepted(string number)
    {
        var result = Cli.Run("--profile", number, WriteDeclaredInputs());
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("PRF004");
    }

    [Fact]
    public void Main_MissingProfileNumber_ReturnsUsageError()
        => Cli.Run("--profile").ExitCode.Should().Be(2);

    [Fact]
    public void Main_UnsupportedProfile_ReportsCoverageGap()
    {
        var result = Cli.Run("--profile", "499", WriteDeclaredInputs());
        result.Stdout.Should().Contain("PRF004").And.Contain("499");
    }

    [Theory]
    [InlineData("json")]
    [InlineData("sarif")]
    public void Main_Cia402DetectsUnsupportedDriveMode_OnlyWhenEnabled(string format)
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "cia402-drive.eds");
        Cli.Run("--profiles", "--warnings-as-errors", fixture).ExitCode.Should().Be(0);
        var path = Path.Combine(_directory, "drive.eds");
        var eds = CanOpenFile.Eds.ReadFile(fixture);
        eds.ObjectDictionary.Objects[0x6060].DefaultValue = "3";
        File.WriteAllText(path, CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated));
        Cli.Run("--warnings-as-errors", path).ExitCode.Should().Be(0);

        var result = Cli.Run("--profile", "402", "--format", format, "--severity", "PRF003=error", path);
        result.ExitCode.Should().Be(1);
        using var report = System.Text.Json.JsonDocument.Parse(result.Stdout);
        result.Stdout.Should().Contain("PRF003").And.Contain("6060").And.Contain("6502");
    }

    [Theory]
    [InlineData("json", "404", "cia404-measurement.eds", 0x6600)]
    [InlineData("sarif", "404", "cia404-measurement.eds", 0x6600)]
    [InlineData("json", "406", "cia406-encoder.eds", 0x6501)]
    [InlineData("sarif", "406", "cia406-encoder.eds", 0x6501)]
    [InlineData("json", "408", "cia408-valve.eds", 0x6040)]
    [InlineData("sarif", "408", "cia408-valve.eds", 0x6040)]
    [InlineData("json", "410", "cia410-inclinometer.eds", 0x6011)]
    [InlineData("sarif", "410", "cia410-inclinometer.eds", 0x6011)]
    [InlineData("json", "450", "cia450-pump.eds", 0x6007)]
    [InlineData("sarif", "450", "cia450-pump.eds", 0x6007)]
    public void Main_MissingRequiredObject_ReportsProfileInStructuredOutput(
        string format, string profile, string file, ushort index)
    {
        var path = Path.Combine(_directory, file);
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", file);
        File.Copy(fixture, path);
        Cli.Run("--profiles", "--warnings-as-errors", path).ExitCode.Should().Be(0);
        var eds = CanOpenFile.Eds.ReadFile(path);
        eds.ObjectDictionary.Objects.Remove(index);
        eds.ObjectDictionary.OptionalObjects.Remove(index);
        File.WriteAllText(path, CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated));
        Cli.Run(path).ExitCode.Should().Be(0);
        var result = Cli.Run("--profile", profile, "--severity", "PRF001=error", "--format", format, path);
        result.ExitCode.Should().Be(1);
        using var json = System.Text.Json.JsonDocument.Parse(result.Stdout);
        result.Stdout.Should().Contain("PRF001").And.Contain(index.ToString("X4", System.Globalization.CultureInfo.InvariantCulture))
            .And.NotContain("Profile " + profile + " has no implemented");
    }

    [Fact]
    public void Main_WrongDigitalMapping_OnlyReportsProfileFindingWhenRequested()
    {
        var path = Path.Combine(_directory, "a.eds");
        var fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "cia401-digital.eds");
        var eds = CanOpenFile.Eds.ReadFile(fixture);
        eds.ObjectDictionary.Objects[0x1A00].SubObjects[1].DefaultValue = "0x60020108";
        File.WriteAllText(path, CanOpenFile.Eds.WriteToString(eds, CanOpenWriteOptions.Validated));

        Cli.Run("--warnings-as-errors", path).ExitCode.Should().Be(0);
        var report = Cli.Run("--profiles", "--warnings-as-errors", "--format", "json", path);
        report.ExitCode.Should().Be(1);
        report.Stdout.Should().Contain("PRF002").And.Contain("1A00sub1").And.Contain("0x60000108");
        Cli.Run("--profile", "401", "--severity", "PRF002=none", "--warnings-as-errors", path)
            .ExitCode.Should().Be(0);
    }

    [Fact]
    public void Main_ListRules_IncludesProfileRules()
    {
        var text = Cli.Run("--list-rules").Stdout;
        foreach (var id in new[] { "PRF001", "PRF002", "PRF003", "PRF004" })
            text.Should().Contain(id);
    }

    private string WriteDeclaredInputs()
    {
        var path = Path.Combine(_directory, "inputs.eds");
        var text = Samples.CleanEds.Replace(
            "ParameterName=Device type\nObjectType=0x7\nDataType=0x0007\nAccessType=ro\nDefaultValue=0",
            "ParameterName=Device type\nObjectType=0x7\nDataType=0x0007\nAccessType=ro\nDefaultValue=0x00010191",
            StringComparison.Ordinal);
        File.WriteAllText(path, text);
        return path;
    }
}
