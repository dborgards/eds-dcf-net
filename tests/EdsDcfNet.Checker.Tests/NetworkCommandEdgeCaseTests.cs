namespace EdsDcfNet.Checker.Tests;

using System.Diagnostics;
using AwesomeAssertions;
using Xunit;

[Collection("CheckerConsole")]
public sealed class NetworkCommandEdgeCaseTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly List<string> _denied = [];

    public void Dispose()
    {
        foreach (var path in _denied)
        {
            RestoreAccess(path);
        }

        Directory.Delete(_folder, true);
    }

    [Fact]
    public void Network_UnreadableRoot_ReportsAccessFailure()
    {
        WriteTo(Path.Combine(_folder, "node-a.dcf"), "5");
        var gate = Path.Combine(_folder, "gate");
        var hidden = Path.Combine(gate, "configs");
        Directory.CreateDirectory(hidden);
        WriteTo(Path.Combine(hidden, "node-b.dcf"), "7");
        DenyAccessOrSkip(gate);

        var result = Cli.Run("network", hidden, Path.Combine(_folder, "node-a.dcf"));
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain(hidden).And.NotContain("Expected a DCF, XDC or directory");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_UnreadableSubdirectory_ReportsAccessFailureAndKeepsOtherFiles()
    {
        WriteTo(Path.Combine(_folder, "node-a.dcf"), "5");
        var locked = Path.Combine(_folder, "locked");
        Directory.CreateDirectory(locked);
        WriteTo(Path.Combine(locked, "node-b.dcf"), "7");
        DenyAccessOrSkip(locked);

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("locked");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Network_LinkToUnreadableDirectory_ReportsAccessFailure()
    {
        WriteTo(Path.Combine(_folder, "node-a.dcf"), "5");
        var gate = Path.Combine(_folder, "gate");
        var hidden = Path.Combine(gate, "configs");
        Directory.CreateDirectory(hidden);
        WriteTo(Path.Combine(hidden, "node-b.dcf"), "7");
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        File.Copy(Path.Combine(_folder, "node-a.dcf"), Path.Combine(scan, "node-a.dcf"));
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "linked"), hidden);
        DenyAccessOrSkip(gate);

        var result = Cli.Run("network", scan);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("linked");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void CollectDirectory_UnreadableRoot_ReportsAccessFailure()
    {
        var gate = Path.Combine(_folder, "gate");
        var hidden = Path.Combine(gate, "configs");
        Directory.CreateDirectory(hidden);
        WriteTo(Path.Combine(hidden, "node-b.dcf"), "7");
        DenyAccessOrSkip(gate);

        var errors = new List<string>();
        new NetworkCommand.NetworkInputs().CollectDirectory(hidden, errors);
        errors.Should().ContainSingle().Which.Should().Contain(hidden);
    }

    [Fact]
    public void IsDirectoryPath_MissingPath_IsNotADirectory()
        => NetworkCommand.IsDirectoryPath(Path.Combine(_folder, "missing")).Should().BeFalse();

    [Fact]
    public void IsDirectoryPath_UnreadablePath_ThrowsAccessFailure()
    {
        var gate = Path.Combine(_folder, "gate");
        var hidden = Path.Combine(gate, "configs");
        Directory.CreateDirectory(hidden);
        DenyAccessOrSkip(gate);

        var act = () => NetworkCommand.IsDirectoryPath(hidden);
        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Fact]
    public void ResolveLinkChain_FollowsRelativeAndAbsoluteHops()
    {
        var payload = Path.Combine(_folder, "payload.dcf");
        WriteTo(payload, "5");
        var middle = Path.Combine(_folder, "middle.dcf");
        var link = Path.Combine(_folder, "alias.dcf");
        CreateFileLinkOrSkip(middle, "payload.dcf");
        CreateFileLinkOrSkip(link, middle);

        NetworkCommand.ResolveLinkChain(Path.GetFullPath(link)).Should().Be(Path.GetFullPath(payload));
        NetworkCommand.TryReadLinkTarget(payload).Should().BeNull();
        Cli.Run("network", link).Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void ResolveLinkChain_ExceedingHopLimit_Throws()
    {
        var current = Path.Combine(_folder, "end.dcf");
        WriteTo(current, "5");
        for (var i = 0; i <= NetworkCommand.MaxLinkDepth; i++)
        {
            var next = Path.Combine(_folder, "hop-" + i + ".dcf");
            CreateFileLinkOrSkip(next, current);
            current = next;
        }

        var act = () => NetworkCommand.ResolveLinkChain(Path.GetFullPath(current));
        act.Should().Throw<IOException>().WithMessage("*Too many levels of symbolic links*");
        Cli.Run("network", current).ExitCode.Should().Be(2);
    }

    [Fact]
    public void IsDirectoryPath_LinkLoop_Throws()
    {
        var first = Path.Combine(_folder, "loop-a");
        var second = Path.Combine(_folder, "loop-b");
        CreateDirectoryLinkOrSkip(first, second);
        CreateDirectoryLinkOrSkip(second, first);

        var realize = () => NetworkCommand.RealizePath(first);
        realize.Should().Throw<IOException>().WithMessage("*Too many levels of symbolic links*");
        var act = () => NetworkCommand.IsDirectoryPath(first);
        act.Should().Throw<IOException>().WithMessage("*Too many levels of symbolic links*");
        Cli.Run("network", first).ExitCode.Should().Be(2);
    }

    [Fact]
    public void Network_NonConfigLinkLoop_ReportsBrokenLink()
    {
        WriteTo(Path.Combine(_folder, "node-a.dcf"), "5");
        var first = Path.Combine(_folder, "loop-a.txt");
        var second = Path.Combine(_folder, "loop-b.txt");
        CreateFileLinkOrSkip(first, second);
        CreateFileLinkOrSkip(second, first);

        var result = Cli.Run("network", _folder);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("loop-a.txt").And.Contain("Too many levels of symbolic links");
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void CollectDirectory_DirectoryLinkToFile_ReportsBrokenLink()
    {
        var payload = Path.Combine(_folder, "payload.dcf");
        WriteTo(payload, "5");
        var link = Path.Combine(_folder, "as-dir");
        CreateDirectoryLinkOrSkip(link, payload);

        var errors = new List<string>();
        new NetworkCommand.NetworkInputs().CollectDirectory(link, errors);
        errors.Should().ContainSingle().Which.Should().Contain("broken symbolic link");
    }

    [Fact]
    public void NextLinkPath_UncTarget_KeepsTheSharePath()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("UNC targets are Windows path syntax.");
        }

        var link = Path.Combine(_folder, "unc.dcf");
        NetworkCommand.NextLinkPath(link, @"\\server\share\node.dcf").Should().Be(@"\\server\share\node.dcf");
        NetworkCommand.NextLinkPath(link, @"\\?\UNC\server\share\node.dcf").Should().Be(@"\\?\UNC\server\share\node.dcf");
    }

    [Fact]
    public void TryReadLinkTarget_UnreachablePath_ReturnsNull()
    {
        NetworkCommand.TryReadLinkTarget(
            Path.Combine(_folder, "missing.dcf"),
            _ => throw new IOException("The network path was not found.")).Should().BeNull();
        NetworkCommand.TryReadLinkTarget(Path.Combine(_folder, "missing.dcf")).Should().BeNull();
    }

    [Fact]
    public void RealizePath_DirectorySymlinkThenDotDot_UsesResolvedParent()
    {
        var real = Path.Combine(_folder, "real");
        var inner = Path.Combine(real, "inner");
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(inner);
        Directory.CreateDirectory(scan);
        WriteTo(Path.Combine(real, "target.dcf"), "7");
        WriteTo(Path.Combine(scan, "target.dcf"), "5");
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "dirlink"), Path.Combine("..", "real", "inner"));

        var combined = Path.Combine(scan, "dirlink", "..", "target.dcf");
        NetworkCommand.RealizePath(combined).Should().Be(Path.GetFullPath(Path.Combine(real, "target.dcf")));
        NetworkCommand.RealizePath(Path.Combine(scan, ".", "dirlink", "..", "target.dcf"))
            .Should().Be(Path.GetFullPath(Path.Combine(real, "target.dcf")));
    }

    [Fact]
    public void Network_FileLinkThroughDirectorySymlinkParent_ReadsFilesystemTarget()
    {
        var real = Path.Combine(_folder, "real");
        var inner = Path.Combine(real, "inner");
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(inner);
        Directory.CreateDirectory(scan);
        WriteTo(Path.Combine(real, "target.dcf"), "5");
        WriteTo(Path.Combine(scan, "decoy.dcf"), "5");
        WriteTo(Path.Combine(scan, "target.dcf"), "7");
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "dirlink"), Path.Combine("..", "real", "inner"));
        var alias = Path.Combine(scan, "alias.dcf");
        CreateFileLinkOrSkip(alias, Path.Combine("dirlink", "..", "target.dcf"));

        NetworkCommand.ResolveLinkChain(Path.GetFullPath(alias))
            .Should().Be(Path.GetFullPath(Path.Combine(real, "target.dcf")));
        var result = Cli.Run("network", alias, Path.Combine(scan, "decoy.dcf"));
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("2 configurations, 1 conflicts").And.Contain("nodeId");
    }

    [Fact]
    public void Network_DirectoryLinkThroughParent_ScansResolvedDirectory()
    {
        var real = Path.Combine(_folder, "real");
        var inner = Path.Combine(real, "inner");
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(inner);
        Directory.CreateDirectory(scan);
        WriteTo(Path.Combine(real, "node-b.dcf"), "5");
        WriteTo(Path.Combine(scan, "node-a.dcf"), "5");
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "dirlink"), Path.Combine("..", "real", "inner"));
        var alias = Path.Combine(scan, "linked-real");
        CreateDirectoryLinkOrSkip(alias, Path.Combine("dirlink", ".."));

        NetworkCommand.IsDirectoryPath(alias).Should().BeTrue();
        var result = Cli.Run("network", scan);
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("2 configurations, 1 conflicts").And.Contain("nodeId");
    }

    [Fact]
    public void RealizePath_FileSymlink_KeepsTheLinkPath()
    {
        var payload = Path.Combine(_folder, "payload.dcf");
        WriteTo(payload, "5");
        var link = Path.Combine(_folder, "alias.dcf");
        CreateFileLinkOrSkip(link, payload);
        NetworkCommand.RealizePath(link).Should().Be(Path.GetFullPath(payload));
    }

    [Fact]
    public void RealizePath_DanglingDirectoryLink_ReturnsTheMissingTarget()
    {
        var missing = Path.Combine(_folder, "gone-dir");
        var link = Path.Combine(_folder, "missing-dir");
        CreateDirectoryLinkOrSkip(link, missing);
        NetworkCommand.RealizePath(link).Should().Be(Path.GetFullPath(missing));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("afile")]
    [InlineData("dangling")]
    [InlineData("filelink")]
    public void RealizePath_DotDotAfterInvalidParent_DoesNotResolveToSibling(string parent)
    {
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        WriteTo(Path.Combine(scan, "node.dcf"), "5");
        File.WriteAllText(Path.Combine(scan, "afile"), "x");
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "dangling"), Path.Combine(scan, "gone"));
        CreateFileLinkOrSkip(Path.Combine(scan, "filelink"), Path.Combine(scan, "afile"));

        var act = () => NetworkCommand.RealizePath(Path.Combine(scan, parent, "..", "node.dcf"));
        act.Should().Throw<IOException>().WithMessage("*Invalid path*");
    }

    [Fact]
    public void Network_LinkThroughMissingParent_ReportsErrorInsteadOfSibling()
    {
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        WriteTo(Path.Combine(scan, "node.dcf"), "5");
        var alias = Path.Combine(scan, "alias.dcf");
        CreateFileLinkOrSkip(alias, Path.Combine("missing", "..", "node.dcf"));

        var result = Cli.Run("network", alias);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("alias.dcf");
        result.Stdout.Should().NotContain("1 configurations");
    }

    [Fact]
    public void RealizePath_DotDotAtRoot_StaysAtRoot()
    {
        var root = Path.GetPathRoot(Path.GetFullPath(_folder))!;
        NetworkCommand.RealizePath(Path.Combine(root, "..")).Should().Be(root);
    }

    [Fact]
    public void RealizePath_MissingTrailingSegment_KeepsTheUnresolvedName()
    {
        var missing = Path.Combine(_folder, "gone.dcf");
        NetworkCommand.RealizePath(missing).Should().Be(Path.GetFullPath(missing));
        var nested = () => NetworkCommand.RealizePath(Path.Combine(_folder, "gone", "node.dcf"));
        nested.Should().Throw<IOException>().WithMessage("*Invalid path*");
    }

    [Fact]
    public void RealizePath_RelativeInput_IsMadeAbsolute()
    {
        var name = Path.GetFileName(_folder);
        var parent = Path.GetDirectoryName(_folder)!;
        var previous = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(parent);
            NetworkCommand.RealizePath(name).Should().Be(Path.GetFullPath(_folder));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }
    }

    [Theory]
    [InlineData(@"\\server\share\x.dcf")]
    [InlineData(@"\\?\UNC\server\share\x.dcf")]
    [InlineData(@"C:\data\x.dcf")]
    [InlineData(@"\\?\C:\data\x.dcf")]
    public void NextLinkPath_WindowsRootedTarget_IsReturnedVerbatim(string rawTarget)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Backslash and drive roots are Windows path syntax.");
        }

        NetworkCommand.NextLinkPath(@"D:\links\link.dcf", rawTarget).Should().Be(rawTarget);
    }

    [Theory]
    [InlineData(@"D:\links\link.dcf", @"\x.dcf", @"D:\x.dcf")]
    [InlineData(@"C:\links\link.dcf", @"C:x.dcf", @"C:\links\x.dcf")]
    public void NextLinkPath_WindowsRootedButNotFullyQualifiedTarget_IsQualifiedAgainstLinkLocation(
        string link,
        string rawTarget,
        string expected)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Root-relative and drive-relative paths are Windows path syntax.");
        }

        var next = NetworkCommand.NextLinkPath(link, rawTarget);
        next.Should().Be(expected);
        Path.IsPathFullyQualified(next).Should().BeTrue();
    }

    [Fact]
    public void NextLinkPath_UnixAbsoluteTarget_IsReturnedVerbatim()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("A leading slash is not fully qualified on Windows.");
        }

        NetworkCommand.NextLinkPath("/links/link.dcf", "/data/x.dcf").Should().Be("/data/x.dcf");
    }

    [Fact]
    public void NextLinkPath_RelativeTarget_IsCombinedWithLinkDirectoryWithoutNormalizing()
    {
        var linkDirectory = Path.Combine(_folder, "links");
        var link = Path.Combine(linkDirectory, "link.dcf");
        var raw = Path.Combine("..", "data", "x.dcf");
        NetworkCommand.NextLinkPath(link, raw).Should().Be(Path.Combine(linkDirectory, raw));
        NetworkCommand.NextLinkPath("link.dcf", "target.dcf").Should().Be("target.dcf");
    }

    private void DenyAccessOrSkip(string directory)
    {
        _denied.Add(directory);
        if (!TryDenyAccess(directory) || CanRead(directory))
        {
            RestoreAccess(directory);
            _denied.Remove(directory);
            Assert.Skip("The current process can still read a directory after access was denied.");
        }
    }

    private static bool TryDenyAccess(string directory)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return RunIcacls(directory, "/deny", "*S-1-1-0:(OI)(CI)F");
            }

            File.SetUnixFileMode(directory, UnixFileMode.None);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static void RestoreAccess(string directory)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                RunIcacls(directory, "/remove:d", "*S-1-1-0");
                return;
            }

            File.SetUnixFileMode(
                directory,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
        }
    }

    private static bool CanRead(string directory)
    {
        try
        {
            _ = File.GetAttributes(Path.Combine(directory, "probe"));
            _ = Directory.GetFileSystemEntries(directory);
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static bool RunIcacls(string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo
        {
            FileName = "icacls.exe",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(directory);
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start);
        if (process is null)
        {
            return false;
        }

        process.WaitForExit();
        return process.ExitCode == 0;
    }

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
