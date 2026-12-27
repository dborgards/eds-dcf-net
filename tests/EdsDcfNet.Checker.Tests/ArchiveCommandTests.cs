namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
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
        if (format == "eds")
        {
            root.GetProperty("validation").GetProperty("source").GetArrayLength().Should().BePositive();
        }
    }

    [Fact]
    public void Archive_InvalidInput_ReportsFailureWithoutJson()
    {
        Cli.Run("archive", "--help").ExitCode.Should().Be(0);
        Cli.Run("archive", "file.txt").ExitCode.Should().Be(2);
        Cli.Run("archive", "missing.eds").ExitCode.Should().Be(2);
        string file = Path.Combine(_folder, "broken.xdd");
        File.WriteAllText(file, "<bad");
        var result = Cli.Run("archive", file);
        result.ExitCode.Should().Be(2);
        result.Stdout.Should().BeEmpty();
    }
}
