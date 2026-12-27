namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
using Xunit;

[Collection("CheckerConsole")]
public sealed class NetworkCommandSymlinkTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Network_LinkCanNameAnExtensionlessPayload()
    {
        var payload = Path.Combine(_folder, "payload");
        WriteTo(payload, "5");
        CreateFileLinkOrSkip(Path.Combine(_folder, "drive.dcf"), payload);
        CreateFileLinkOrSkip(Path.Combine(_folder, "notes.txt"), payload);
        Cli.Run("network", _folder).ExitCode.Should().Be(0);
    }

    [Fact]
    public void Network_RemovedDirectory_IsReportedAsIncomplete()
    {
        var errors = new List<string>();
        var missing = Path.Combine(_folder, "missing");
        new NetworkCommand.NetworkInputs().CollectDirectory(missing, errors);
        errors.Should().ContainSingle().Which.Should().Contain(missing);
        var broken = Path.Combine(_folder, "broken");
        CreateDirectoryLinkOrSkip(broken, missing);
        errors.Clear();
        new NetworkCommand.NetworkInputs().CollectDirectory(broken, errors);
        errors.Should().ContainSingle().Which.Should().Contain("broken symbolic link");
        Cli.Run("network", Path.Combine(_folder, "broken")).Stderr.Should().Contain("broken symbolic link");
    }

    [Fact]
    public void StoredName_DeniedParentListing_DoesNotBlockKnownPaths()
    {
        NetworkCommand.StoredName("Node", () => throw new UnauthorizedAccessException()).Should().Be("Node");
        NetworkCommand.StoredName("Node", () => throw new IOException()).Should().Be("Node");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Network_AliasedConvertedCopy_PairsByTargetName(bool aliasFirst)
    {
        var node = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadString(Samples.CleanEds), 5, 250);
        var dcf = Path.Combine(_folder, "sample.dcf");
        var xdc = Path.Combine(_folder, "sample.xdc");
        CanOpenFile.Dcf.WriteFile(node, dcf);
        CanOpenFile.Xdc.WriteFile(node, xdc);
        var link = Path.Combine(_folder, "alias.dcf");
        CreateFileLinkOrSkip(link, dcf);
        var result = Cli.Run("network", aliasFirst ? link : dcf, xdc, aliasFirst ? dcf : link);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("2 configurations, 0 conflicts");
    }

    [Fact]
    public void StoredName_UsesActualSpellingAndPreservesDistinctEntries()
    {
        NetworkCommand.StoredName("DRIVE.dcf", () => ["drive.dcf", "other.dcf"]).Should().Be("drive.dcf");
        NetworkCommand.StoredName("Drive.dcf", () => ["drive.dcf", "Drive.dcf"]).Should().Be("Drive.dcf");
        NetworkCommand.StoredName("drive", () => []).Should().Be("drive");
    }

    [Fact]
    public void Network_RespectsTheInputVolumesCaseRules()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "Nodes")).FullName;
        var source = Path.Combine(folder, "Drive.dcf");
        WriteTo(source, "5");
        var alternate = Path.Combine(_folder, "nodes", "drive.dcf");
        if (File.Exists(alternate))
        {
            CreateFileLinkOrSkip(Path.Combine(_folder, "alias.dcf"), alternate);
            CreateDirectoryLinkOrSkip(Path.Combine(folder, "again"), Path.GetDirectoryName(alternate)!);
            Cli.Run("network", _folder, alternate).Stdout.Should().Contain("1 configurations, 0 conflicts");
        }
        else
        {
            WriteTo(Path.Combine(folder, "drive.dcf"), "5");
            Cli.Run("network", _folder).ExitCode.Should().Be(1);
        }
    }

    [Fact]
    public void Network_SymlinkedDcf_IsIncludedAndCanConflict()
    {
        Write("node-a", "5");
        var target = Path.Combine(_folder, "store", "node-b.dcf");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        WriteTo(target, "5");
        CreateFileLinkOrSkip(Path.Combine(_folder, "linked.dcf"), target);

        var result = Cli.Run("network", "--json", _folder);
        result.ExitCode.Should().Be(1);
        using var output = JsonDocument.Parse(result.Stdout);
        output.RootElement.GetProperty("nodes").GetArrayLength().Should().Be(2);
        output.RootElement.GetProperty("conflicts").GetArrayLength().Should().Be(1);
        result.Stdout.Should().Contain("nodeId");
    }

    [Fact]
    public void Network_SymlinkedXdc_IsIncluded()
    {
        var node = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadString(Samples.CleanEds), 7, 250);
        var target = Path.Combine(_folder, "store", "device.xdc");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        CanOpenFile.Xdc.WriteFile(node, target);
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        CreateFileLinkOrSkip(Path.Combine(scan, "device.xdc"), target);

        var result = Cli.Run("network", scan);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_SymlinkedSubdirectory_IsScanned()
    {
        Write("node-a", "5");
        var store = Path.Combine(_folder, "store");
        Directory.CreateDirectory(store);
        WriteTo(Path.Combine(store, "node-b.dcf"), "5");
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        File.Copy(Path.Combine(_folder, "node-a.dcf"), Path.Combine(scan, "node-a.dcf"));
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "linked-store"), store);

        var result = Cli.Run("network", scan);
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("2 configurations, 1 conflicts").And.Contain("nodeId");
    }

    [Fact]
    public void Network_SameFileThroughSymlinkAndRealPath_CountsOnce()
    {
        Write("node-a", "5");
        CreateFileLinkOrSkip(Path.Combine(_folder, "alias.dcf"), Path.Combine(_folder, "node-a.dcf"));

        var result = Cli.Run("network", _folder, Path.Combine(_folder, "alias.dcf"), Path.Combine(_folder, "node-a.dcf"));
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_SameTargetThroughFileAndDirectorySymlinks_CountsOnce()
    {
        var store = Path.Combine(_folder, "store");
        Directory.CreateDirectory(store);
        WriteTo(Path.Combine(store, "node-b.dcf"), "5");
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        CreateFileLinkOrSkip(Path.Combine(scan, "linked.dcf"), Path.Combine(store, "node-b.dcf"));
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "linked-store"), store);

        var result = Cli.Run("network", scan);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_DirectorySymlinkCycle_DoesNotLoopAndStillFindsConfigs()
    {
        Write("node-a", "5");
        var nested = Path.Combine(_folder, "nested");
        Directory.CreateDirectory(nested);
        WriteTo(Path.Combine(nested, "node-b.dcf"), "7");
        CreateDirectoryLinkOrSkip(Path.Combine(nested, "back"), _folder);

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("2 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_BrokenDcfSymlink_ReportsErrorAndKeepsOtherFiles()
    {
        Write("node-a", "5");
        CreateFileLinkOrSkip(Path.Combine(_folder, "missing.dcf"), Path.Combine(_folder, "gone.dcf"));

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("missing.dcf");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_BrokenDirectorySymlink_ReportsErrorAndKeepsOtherFiles()
    {
        Write("node-a", "5");
        CreateDirectoryLinkOrSkip(Path.Combine(_folder, "missing-dir"), Path.Combine(_folder, "gone-dir"));

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("missing-dir").And.Contain("broken symbolic link");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_FileSymlinkLoop_ReportsErrorWithoutHanging()
    {
        Write("node-a", "5");
        var first = Path.Combine(_folder, "loop-a.dcf");
        var second = Path.Combine(_folder, "loop-b.dcf");
        CreateFileLinkOrSkip(first, second);
        CreateFileLinkOrSkip(second, first);

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("loop-a.dcf").And.Contain("loop-b.dcf");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_DirectSymlinkArgument_ReadsTarget()
    {
        Write("node-a", "5");
        var link = Path.Combine(_folder, "alias.dcf");
        CreateFileLinkOrSkip(link, Path.Combine(_folder, "node-a.dcf"));

        var result = Cli.Run("network", link);
        result.ExitCode.Should().Be(0);
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_DirectBrokenSymlinkArgument_ReportsError()
    {
        var link = Path.Combine(_folder, "missing.dcf");
        CreateFileLinkOrSkip(link, Path.Combine(_folder, "gone.dcf"));

        var result = Cli.Run("network", link);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("missing.dcf");
    }

    [Fact]
    public void Network_DirectBrokenNonConfigSymlinkArgument_ReportsErrorAndKeepsValidFile()
    {
        Write("node-a", "5");
        var link = Path.Combine(_folder, "broken.txt");
        CreateFileLinkOrSkip(link, Path.Combine(_folder, "gone.txt"));

        var result = Cli.Run("network", link, Path.Combine(_folder, "node-a.dcf"));
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain(link).And.Contain("broken symbolic link");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_BrokenNonConfigSymlinkInDirectory_ReportsErrorAndKeepsOtherFiles()
    {
        Write("node-a", "5");
        var link = Path.Combine(_folder, "broken.txt");
        CreateFileLinkOrSkip(link, Path.Combine(_folder, "gone.txt"));

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain(link).And.Contain("broken symbolic link");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    private void Write(string name, string node) => WriteTo(Path.Combine(_folder, name + ".dcf"), node);

    private static void WriteTo(string path, string node)
        => File.WriteAllText(path, Samples.CleanEds + $"""

            [DeviceComissioning]
            NodeID={node}
            NetNumber=1
            Baudrate=250
            """);

    private static void CreateFileLinkOrSkip(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip($"Symbolic links are not available here: {ex.Message}");
        }
    }

    private static void CreateDirectoryLinkOrSkip(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip($"Symbolic links are not available here: {ex.Message}");
        }
    }
}
