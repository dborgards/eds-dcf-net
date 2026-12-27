namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
using Xunit;

[Collection("CheckerConsole")]
public sealed class NetworkCommandTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private void Write(string name, string node, string rate = "250", string id = "0x185", string network = "1", string index = "1800")
        => File.WriteAllText(Path.Combine(_folder, name + ".dcf"), Samples.CleanEds + $"""

            [DeviceComissioning]
            NodeID={node}
            NetNumber={network}
            {(!string.IsNullOrEmpty(rate) ? "Baudrate=" + rate : "")}

            [OptionalObjects]
            SupportedObjects=1
            1=0x{index}

            [{index}]
            ParameterName=PDO
            ObjectType=9
            SubNumber=2

            [{index}sub1]
            ParameterName=COB-ID
            DataType=7
            AccessType=rw
            DefaultValue=0x80000185
            ParameterValue={id}
            """);

    [Fact]
    public void Network_LinkedInputs_MarkFolderScanIncompleteWithoutFollowingCycles()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Windows may require explicit privileges to create symbolic links.
        }

        string nested = Directory.CreateDirectory(Path.Combine(_folder, "nested")).FullName;
        Write("drive", "1");
        File.Move(Path.Combine(_folder, "drive.dcf"), Path.Combine(nested, "drive.dcf"));
        File.WriteAllText(Path.Combine(nested, "notes.txt"), "not a configuration");
        File.CreateSymbolicLink(Path.Combine(_folder, "notes-link.txt"), Path.Combine(nested, "notes.txt"));
        Cli.Run("network", _folder).ExitCode.Should().Be(0);

        File.CreateSymbolicLink(Path.Combine(_folder, "linked.dcf"), Path.Combine(nested, "drive.dcf"));
        Directory.CreateSymbolicLink(Path.Combine(nested, "loop"), _folder);
        var result = Cli.Run("network", "--json", _folder);
        result.ExitCode.Should().Be(2);
        using var output = JsonDocument.Parse(result.Stdout);
        output.RootElement.GetProperty("nodes").GetArrayLength().Should().Be(1);
        output.RootElement.GetProperty("errors").GetArrayLength().Should().Be(2);
        Cli.Run("network", _folder).Stderr.Should().Contain("linked.dcf").And.Contain("loop");
    }

    [Fact]
    public void Network_OverlappingSendersAndRates_ReportsBoth()
    {
        Write("a", "5", id: "$NODEID+0x180");
        Write("b", "7", "500");
        var result = Cli.Run("network", "--json", _folder);
        result.ExitCode.Should().Be(1);
        using var output = JsonDocument.Parse(result.Stdout);
        output.RootElement.GetProperty("conflicts").GetArrayLength().Should().Be(2);
        result.Stdout.Should().Contain("0x1800:01").And.Contain("bitRate").And.Contain("canId");
        Cli.Run("network", _folder).Stdout.Should().Contain("500").And.Contain("0x185");
    }

    [Fact]
    public void Network_IndependentOrInactiveAssignments_NoConflict()
    {
        Write("a", "5", "500");
        Write("b", "7", "", "0x20000185");
        Write("c", "8", "0", "0x80000185");
        Write("d", "5", network: "2");
        Write("e", "9", "500", index: "1400");
        Write("f", "10", "500", index: "1400");
        Cli.Run("network", _folder, _folder).ExitCode.Should().Be(0);
    }

    [Fact]
    public void Network_DuplicateNodeAndBadInput_SeparatesFailures()
    {
        Write("a", "5");
        Write("b", "5");
        Cli.Run("network", _folder).Stdout.Should().Contain("nodeId").And.NotContain("canId");
        Write("c", "128");
        Cli.Run("network", _folder).ExitCode.Should().Be(2);
        Cli.Run("network", "missing.dcf").ExitCode.Should().Be(2);
        Cli.Run("network", "--help").ExitCode.Should().Be(0);
        Cli.Run("network").ExitCode.Should().Be(2);
    }

    [Fact]
    public void Network_ConvertedCopy_CountsOnce()
    {
        var node = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadString(Samples.CleanEds), 127, 250);
        CanOpenFile.Dcf.WriteFile(node, Path.Combine(_folder, "sample.dcf"));
        CanOpenFile.Xdc.WriteFile(node, Path.Combine(_folder, "sample.xdc"));
        Cli.Run("network", _folder).ExitCode.Should().Be(0);
        CanOpenFile.Xdc.WriteFile(node, Path.Combine(_folder, "other.xdc"));
        Cli.Run("network", _folder).ExitCode.Should().Be(1);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void Network_InputSet_DeduplicatesAccordingToPathCaseRules(bool ignoreCase, int count)
    {
        var files = NetworkCommand.CreateInputSet(ignoreCase);
        files.Add("drive.dcf");
        files.Add("Drive.dcf");
        files.Add("drive.dcf");
        files.Should().HaveCount(count);
    }

    [Fact]
    public void Network_ShortHelp_PrintsUsage()
    {
        var result = Cli.Run("network", "-h");
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("Usage: edsdcf-check network");
        result.Stderr.Should().BeEmpty();
    }

    [Fact]
    public void Network_InvalidPaths_ReportsBothAndContinuesWithValidFile()
    {
        Write("drive", "1");
        var result = Cli.Run("network", "device.eds", "bad\0path.dcf", Path.Combine(_folder, "drive.dcf"));
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("Expected a DCF, XDC or directory: device.eds").And.Contain("bad\0path.dcf:");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_ExtendedCollisionWithUnknownRate_PrintsFullIdWithoutInventingRate()
    {
        Write("a", "1", "", "0x20000185");
        Write("b", "2", "500", "0x20000185");
        Write("c", "3", "500", "0x185");
        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("3 configurations, 1 conflicts").And.Contain("canId 0x00000185");
        result.Stdout.Should().Contain("(node 2) 0x1800:01 500").And.NotContain("(node 3)");
        var first = result.Stdout.Split('\n').Single(line => line.Contains("(node 1)", StringComparison.Ordinal));
        first.TrimEnd().Should().EndWith("0x1800:01");
    }

    [Fact]
    public void Network_XdcUnsignedLong_KeepsDifferentNetworksApart()
    {
        var node = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadString(Samples.CleanEds), 1, 250);
        node.DeviceCommissioning.NetNumber = 12;
        string xml = CanOpenFile.Xdc.WriteToString(node);
        foreach (string number in new[] { "4294967296", "18446744073709551615" })
        {
            File.WriteAllText(Path.Combine(_folder, number + ".xdc"),
                xml.Replace("networkNumber=\"12\"", "networkNumber=\"" + number + "\"", StringComparison.Ordinal));
        }

        Cli.Run("network", _folder).ExitCode.Should().Be(0);
    }
}
