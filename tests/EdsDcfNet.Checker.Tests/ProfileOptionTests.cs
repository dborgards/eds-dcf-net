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
        var result = Cli.Run("--profile", "408", WriteDeclaredInputs());
        result.Stdout.Should().Contain("PRF004").And.Contain("408");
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
