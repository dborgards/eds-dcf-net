namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
using EdsDcfNet.Diagnostics;
using Xunit;

[Collection("CheckerConsole")]
public sealed class ArchiveCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Theory]
    [InlineData("eds")]
    [InlineData("dcf")]
    [InlineData("xdd")]
    [InlineData("xdc")]
    public void Archive_SupportedFile_ExportsIdentityAndObjects(string format)
    {
        string file = Path.Combine(_folder, "sample." + format);
        var sheet = CanOpenFile.Eds.ReadString(Samples.CleanEds);
        var node = CanOpenFile.Eds.ConvertToDcf(sheet, 7, 250);
        switch (format)
        {
            case "eds": File.WriteAllText(file, Samples.Findings); break;
            case "dcf": CanOpenFile.Dcf.WriteFile(node, file); break;
            case "xdd": CanOpenFile.Xdd.WriteFile(sheet, file); break;
            case "xdc": CanOpenFile.Xdc.WriteFile(node, file); break;
        }

        var result = Cli.Run("archive", file);
        result.Stderr.Should().BeEmpty();
        result.ExitCode.Should().Be(0);
        using var document = JsonDocument.Parse(result.Stdout);
        var root = document.RootElement;
        root.GetProperty("schemaVersion").GetInt32().Should().Be(1);
        root.GetProperty("deviceInfo").GetProperty("vendorNumber").GetInt32().Should().Be(16);
        root.GetProperty("objects").EnumerateArray().Single(o => o.GetProperty("index").GetInt32() == 0x1018)
            .GetProperty("subObjects").GetProperty("1").GetProperty("subIndex").GetInt32().Should().Be(1);
        root.TryGetProperty("commissioning", out _).Should().Be(format is "dcf" or "xdc");
        var validation = root.GetProperty("validation");
        if (format == "eds")
        {
            validation.GetProperty("source").GetArrayLength().Should().BePositive();
        }
        else
        {
            validation.GetProperty("reader").GetArrayLength().Should().Be(0);
        }
    }

    [Theory]
    [InlineData("eds", ParseDiagnosticCodes.UnknownAccessTypeToken)]
    [InlineData("dcf", ParseDiagnosticCodes.UnknownAccessTypeToken)]
    [InlineData("xdd", ParseDiagnosticCodes.XddUnknownAccessType)]
    [InlineData("xdc", ParseDiagnosticCodes.XddUnknownAccessType)]
    public void Archive_RepairedAccessType_PreservesReaderWarning(string format, string code)
    {
        string file = Path.Combine(_folder, "access." + format);
        var sheet = CanOpenFile.Eds.ReadString(Samples.CleanEds);
        var node = CanOpenFile.Eds.ConvertToDcf(sheet, 7, 250);
        string text = format switch
        {
            "eds" => Samples.CleanEds,
            "dcf" => CanOpenFile.Dcf.WriteToString(node),
            "xdd" => CanOpenFile.Xdd.WriteToString(sheet),
            _ => CanOpenFile.Xdc.WriteToString(node),
        };
        bool ini = format is "eds" or "dcf";
        string token = ini ? "AccessType=ro" : "accessType=\"ro\"";
        int start = text.IndexOf(token, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        string broken = token.Replace("ro", "banana", StringComparison.Ordinal);
        File.WriteAllText(file, text.Remove(start, token.Length).Insert(start, broken));

        var result = Cli.Run("archive", file);
        result.ExitCode.Should().Be(0);
        result.Stderr.Should().BeEmpty();
        using var snapshot = JsonDocument.Parse(result.Stdout);
        var validation = snapshot.RootElement.GetProperty("validation");
        validation.TryGetProperty("source", out _).Should().Be(ini);
        var warning = validation.GetProperty("reader").EnumerateArray().Single(d => d.GetProperty("code").GetString() == code);
        warning.GetProperty("severity").GetString().Should().Be("warning");
        warning.GetProperty("rawValue").GetString().Should().Be("banana");
        warning.GetProperty("coercedTo").GetString().Should().Be("ro");
        warning.GetProperty("message").GetString().Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Archive_Help_PrintsUsageToStdout(string option)
    {
        var result = Cli.Run("archive", option);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("Usage: edsdcf-check archive");
        result.Stderr.Should().BeEmpty();
    }

    [Fact]
    public void Archive_WrongArityOrExtension_PrintsUsageWithoutJson()
    {
        foreach (var result in new[]
        {
            Cli.Run("archive"),
            Cli.Run("archive", "first.eds", "second.eds"),
            Cli.Run("archive", "file.txt"),
        })
        {
            result.ExitCode.Should().Be(2);
            result.Stdout.Should().BeEmpty();
            result.Stderr.Should().Contain("Usage: edsdcf-check archive");
        }
    }

    [Fact]
    public void Archive_InvalidInput_ReportsFailureWithoutJson()
    {
        Cli.Run("archive", "missing.eds").ExitCode.Should().Be(2);
        string file = Path.Combine(_folder, "broken.xdd");
        File.WriteAllText(file, "<bad");
        var result = Cli.Run("archive", file);
        result.ExitCode.Should().Be(2);
        result.Stdout.Should().BeEmpty();
    }
}
