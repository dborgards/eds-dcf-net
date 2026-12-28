namespace EdsDcfNet.Checker.Tests;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using AwesomeAssertions;
using Xunit;

[Collection("CheckerConsole")]
public sealed class NetworkCommandEdgeCaseTests : IDisposable
{
    private readonly string _folder = CreateTestDirectory();
    private readonly List<string> _denied = [];

    // The temp root itself can contain links (e.g. /var -> /private/var on macOS).
    private string PhysicalFolder => Path.Combine(
        NetworkInputPath.Resolve(Path.GetDirectoryName(_folder)!).Target, Path.GetFileName(_folder));

    private static string CreateTestDirectory()
    {
        // Windows CI puts TEMP and the checkout on different drives. Relative
        // inputs need a fixture on the working drive without changing the process CWD.
        var current = Directory.GetCurrentDirectory();
        if (!StringComparer.OrdinalIgnoreCase.Equals(Path.GetPathRoot(current), Path.GetPathRoot(Path.GetTempPath())))
        {
            return Directory.CreateDirectory(Path.Combine(current, Path.GetRandomFileName())).FullName;
        }

        return Directory.CreateTempSubdirectory().FullName;
    }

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
    public void EnsureSearchable_Windows_SkipsUnixAccessCheck()
        => NetworkInputPath.EnsureSearchable(_folder, windows: true, (_, _) => throw new PlatformNotSupportedException());

    [Fact]
    public void EnsureSearchable_Unix_RequestsSearchPermissionAndReportsDenial()
    {
        var previous = Marshal.GetLastPInvokeError();
        try
        {
            var result = 0;
            int Access(string path, int mode)
            {
                path.Should().Be(_folder);
                mode.Should().Be(1); // X_OK
                Marshal.SetLastPInvokeError(result == 0 ? 0 : 13); // EACCES
                return result;
            }

            NetworkInputPath.EnsureSearchable(_folder, windows: false, Access);
            result = -1;
            var denied = () => NetworkInputPath.EnsureSearchable(_folder, windows: false, Access);
            denied.Should().Throw<IOException>().Which.Message.Should()
                .Contain(_folder).And.Contain(Marshal.GetPInvokeErrorMessage(13));
        }
        finally
        {
            Marshal.SetLastPInvokeError(previous);
        }
    }

    [Fact]
    public void Network_DotDotThroughUnsearchableDirectory_RejectsSibling()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix directory search permissions are required.");
        }

        var gate = Directory.CreateDirectory(Path.Combine(_folder, "gate")).FullName;
        WriteTo(Path.Combine(_folder, "node.dcf"), "7");
        DenyAccessOrSkip(gate);

        var path = Path.Combine(gate, "..", "node.dcf");
        var result = Cli.Run("network", path);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain(path);
        result.Stdout.Should().Contain("0 configurations");
    }

    [Fact]
    public void Network_SearchableDirectoryWithoutListing_AllowsKnownPaths()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix directory search permissions are required.");
            return;
        }

        var gate = Directory.CreateDirectory(Path.Combine(_folder, "gate")).FullName;
        var file = Path.Combine(gate, "node.dcf");
        WriteTo(file, "7");
        _denied.Add(gate);
        File.SetUnixFileMode(gate, UnixFileMode.UserExecute);

        AssertSingleNode(file, Path.Combine(gate, "..", "gate", "node.dcf"), file);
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
    public void Collect_EnumerationFailsAfterFirstEntry_ReportsInputAndKeepsDiscoveredFiles()
    {
        WriteTo(Path.Combine(_folder, "node.dcf"), "7");
        var inputs = new NetworkCommand.NetworkInputs();
        var errors = new List<string>();
        var root = Path.Combine(_folder, ".");

        inputs.Collect(root, errors, InterruptedListing);

        errors.Should().ContainSingle().Which.Should().Contain(root).And.Contain("listing interrupted");
        inputs.Files.Values.Should().ContainSingle().Which.Should().EndWith("node.dcf");

        static IEnumerable<string> InterruptedListing(string directory)
        {
            yield return Path.Combine(directory, "node.dcf");
            throw new IOException("listing interrupted");
        }
    }

    [Fact]
    public void Collect_UnreadableRoot_ReportsAccessFailure()
    {
        var gate = Path.Combine(_folder, "gate");
        var hidden = Path.Combine(gate, "configs");
        Directory.CreateDirectory(hidden);
        WriteTo(Path.Combine(hidden, "node-b.dcf"), "7");
        DenyAccessOrSkip(gate);

        var errors = new List<string>();
        new NetworkCommand.NetworkInputs().Collect(hidden, errors);
        errors.Should().ContainSingle().Which.Should().Contain(hidden);
    }

    [Fact]
    public void Resolve_MissingPath_IsNotADirectory()
        => NetworkInputPath.Resolve(Path.Combine(_folder, "missing")).IsDirectory.Should().BeFalse();

    [Fact]
    public void Resolve_UnreadablePath_ThrowsAccessFailure()
    {
        var gate = Path.Combine(_folder, "gate");
        var hidden = Path.Combine(gate, "configs");
        Directory.CreateDirectory(hidden);
        DenyAccessOrSkip(gate);

        var act = () => NetworkInputPath.Resolve(hidden);
        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Fact]
    public void Resolve_FollowsRelativeAndAbsoluteHops()
    {
        var payload = Path.Combine(_folder, "payload.dcf");
        WriteTo(payload, "5");
        var middle = Path.Combine(_folder, "middle.dcf");
        var link = Path.Combine(_folder, "alias.dcf");
        CreateFileLinkOrSkip(middle, "payload.dcf");
        CreateFileLinkOrSkip(link, middle);

        NetworkInputPath.Resolve(link).Target.Should().Be(Path.Combine(PhysicalFolder, "payload.dcf"));
        NetworkInputPath.Resolve(payload).IsLink.Should().BeFalse();
        Cli.Run("network", link).Stdout.Should().Contain("1 configurations, 0 conflicts");
    }

    [Fact]
    public void Resolve_ExceedingHopLimit_Throws()
    {
        var current = Path.Combine(_folder, "end.dcf");
        WriteTo(current, "5");
        for (var i = 0; i <= NetworkInputPath.MaxLinkDepth; i++)
        {
            var next = Path.Combine(_folder, "hop-" + i + ".dcf");
            CreateFileLinkOrSkip(next, current);
            current = next;
        }

        var act = () => NetworkInputPath.Resolve(current);
        act.Should().Throw<IOException>().WithMessage("*Too many levels of symbolic links*");
        Cli.Run("network", current).ExitCode.Should().Be(2);
    }

    [Fact]
    public void Resolve_RepeatedDirectoryLinks_ShareOneHopLimit()
    {
        CreateDirectoryLinkOrSkip(Path.Combine(_folder, "again"), ".");
        WriteTo(Path.Combine(_folder, "node.dcf"), "7");
        var steps = string.Join(Path.DirectorySeparatorChar, Enumerable.Repeat("again", NetworkInputPath.MaxLinkDepth));
        var path = Path.Combine(PhysicalFolder, steps, "node.dcf");

        NetworkInputPath.Resolve(path).Target.Should().Be(Path.Combine(PhysicalFolder, "node.dcf"));
        var overLimit = () => NetworkInputPath.Resolve(Path.Combine(PhysicalFolder, steps, "again", "node.dcf"));
        overLimit.Should().Throw<IOException>().WithMessage("*Too many levels of symbolic links*");
    }

    [Fact]
    public void Resolve_LinkLoop_Throws()
    {
        var first = Path.Combine(_folder, "loop-a");
        var second = Path.Combine(_folder, "loop-b");
        CreateDirectoryLinkOrSkip(first, second);
        CreateDirectoryLinkOrSkip(second, first);

        var act = () => NetworkInputPath.Resolve(first);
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
    public void Collect_DirectoryLinkToFile_RejectsDirectoryInput()
    {
        var payload = Path.Combine(_folder, "payload.dcf");
        WriteTo(payload, "5");
        var link = Path.Combine(_folder, "as-dir");
        CreateDirectoryLinkOrSkip(link, payload);

        var errors = new List<string>();
        new NetworkCommand.NetworkInputs().Collect(link + Path.DirectorySeparatorChar, errors);
        errors.Should().ContainSingle().Which.Should().Contain("as-dir").And.Contain("Invalid path");
    }

    [Fact]
    public void Resolve_WindowsPartiallyQualifiedInputs_PreserveParentSegments()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Root-relative and drive-relative paths are Windows path syntax.");
        }

        var (scan, real) = CreateLinkedDirectories();
        var root = Path.GetPathRoot(scan)!;
        if (root.Length != 3)
        {
            Assert.Skip("A temporary directory on the current drive is required.");
        }

        var target = Path.Combine(real, "node.dcf");
        WriteTo(target, "7");
        WriteTo(Path.Combine(scan, "node.dcf"), "5");
        var rootRelative = Path.Combine(scan[2..], "dirlink", "..", "node.dcf");
        var driveRelative = root[..2] + Path.Combine(RelativeToWorkingDirectory(scan), "dirlink", "..", "node.dcf");
        AssertSingleNode(target, rootRelative);
        AssertSingleNode(target, driveRelative);
    }

    [Fact]
    public void NextLinkPath_UncTarget_KeepsTheSharePath()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("UNC targets are Windows path syntax.");
        }

        var link = Path.Combine(_folder, "unc.dcf");
        NetworkInputPath.NextLinkPath(link, @"\\server\share\node.dcf").Should().Be(@"\\server\share\node.dcf");
        NetworkInputPath.NextLinkPath(link, @"\\?\UNC\server\share\node.dcf").Should().Be(@"\\?\UNC\server\share\node.dcf");
    }

    [Fact]
    public void Resolve_MissingFile_ReturnsAnUnresolvedEntry()
    {
        var input = NetworkInputPath.Resolve(Path.Combine(_folder, "missing.dcf"));
        input.Exists.Should().BeFalse();
        input.IsLink.Should().BeFalse();
    }

    [Fact]
    public void Resolve_DirectorySymlinkThenDotDot_UsesResolvedParent()
    {
        var (scan, real) = CreateLinkedDirectories();
        WriteTo(Path.Combine(real, "target.dcf"), "7");
        WriteTo(Path.Combine(scan, "target.dcf"), "5");

        var combined = Path.Combine(scan, "dirlink", "..", "target.dcf");
        var expected = Path.Combine(PhysicalFolder, "real", "target.dcf");
        NetworkInputPath.Resolve(combined).Target.Should().Be(expected);
        NetworkInputPath.Resolve(Path.Combine(scan, ".", "dirlink", "..", "target.dcf")).Target
            .Should().Be(expected);
    }

    [Fact]
    public void Network_FileLinkThroughDirectorySymlinkParent_ReadsFilesystemTarget()
    {
        var (scan, real) = CreateLinkedDirectories();
        WriteTo(Path.Combine(real, "target.dcf"), "5");
        WriteTo(Path.Combine(scan, "decoy.dcf"), "5");
        WriteTo(Path.Combine(scan, "target.dcf"), "7");
        var alias = Path.Combine(scan, "alias.dcf");
        CreateFileLinkOrSkip(alias, Path.Combine("dirlink", "..", "target.dcf"));

        NetworkInputPath.Resolve(alias).Target.Should().Be(Path.Combine(PhysicalFolder, "real", "target.dcf"));
        var result = Cli.Run("network", alias, Path.Combine(scan, "decoy.dcf"));
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("2 configurations, 1 conflicts").And.Contain("nodeId");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Network_ExplicitLinkThenParent_UsesSameTargetForLookupAndDeduplication(bool relative, bool folder)
    {
        var (scan, real) = CreateLinkedDirectories();
        var target = Path.Combine(real, "node.dcf");
        WriteTo(target, "7");
        WriteTo(Path.Combine(scan, "node.dcf"), "5");
        var root = Path.Combine(relative ? RelativeToWorkingDirectory(scan) : scan, "dirlink", "..");
        var input = folder ? root : Path.Combine(root, "node.dcf");

        AssertSingleNode(target, input);
        AssertSingleNode(target, input, target, real);
    }

    [Fact]
    public void Network_LinkThenParentThenFileAlias_UsesAliasFormatAndResolvedPayload()
    {
        var (scan, real) = CreateLinkedDirectories();
        WriteTo(Path.Combine(real, "payload"), "7");
        CreateFileLinkOrSkip(Path.Combine(real, "device.dcf"), "payload");
        WriteTo(Path.Combine(scan, "device.dcf"), "5");

        AssertSingleNode(Path.Combine(real, "device.dcf"), Path.Combine(scan, "dirlink", "..", "device.dcf"));
    }

    [Fact]
    public void Network_LinkThenParentThenXdcLink_UsesTargetFormatAndName()
    {
        var (scan, real) = CreateLinkedDirectories();
        var node = CanOpenFile.Eds.ConvertToDcf(CanOpenFile.Eds.ReadString(Samples.CleanEds), 7, 250);
        var target = Path.Combine(real, "node.xdc");
        CanOpenFile.Xdc.WriteFile(node, target);
        CreateFileLinkOrSkip(Path.Combine(real, "alias.dcf"), "node.xdc");

        AssertSingleNode(target, Path.Combine(scan, "dirlink", "..", "alias.dcf"), target);
    }

    [Theory]
    [InlineData("missing.dcf")]
    [InlineData("broken.txt")]
    [InlineData("broken.dcf")]
    public void Network_LinkThenParentWithMissingTarget_ReportsOriginalInputAndIgnoresDecoy(string name)
    {
        var (scan, real) = CreateLinkedDirectories();
        if (name.StartsWith("broken", StringComparison.Ordinal))
        {
            CreateFileLinkOrSkip(Path.Combine(real, name), "gone");
        }

        WriteTo(Path.Combine(scan, name), "5");
        var input = Path.Combine(scan, "dirlink", "..", name);
        var good = Path.Combine(real, "good.dcf");
        WriteTo(good, "7");
        var result = Cli.Run("network", input, good);
        result.ExitCode.Should().Be(2);
        result.Stdout.Should().Contain("1 configurations, 0 conflicts");
        result.Stderr.Should().Contain(input);
        result.Stderr.Should().Contain(name == "missing.dcf" ? "file not found" : "broken symbolic link");
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("afile")]
    public void Network_RelativeInputWithInvalidParent_DoesNotReadSibling(string parent)
    {
        WriteTo(Path.Combine(_folder, "node.dcf"), "5");
        File.WriteAllText(Path.Combine(_folder, "afile"), "x");
        var input = Path.Combine(RelativeToWorkingDirectory(_folder), parent, "..", "node.dcf");
        var result = Cli.Run("network", input);
        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain(input).And.Contain("Invalid path");
        result.Stdout.Should().Contain("0 configurations");
    }

    [Fact]
    public void Network_UnixBackslashInNames_PreservesLiteralCharacters()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Backslashes are directory separators on Windows.");
        }

        var directory = Directory.CreateDirectory(Path.Combine(_folder, @"scan\folder")).FullName;
        var file = Path.Combine(directory, @"drive\node.dcf");
        WriteTo(file, "7");
        AssertSingleNode(file, file, directory);
    }

    private (string Scan, string Real) CreateLinkedDirectories()
    {
        var scan = Directory.CreateDirectory(Path.Combine(_folder, "scan")).FullName;
        var real = Path.Combine(_folder, "real");
        Directory.CreateDirectory(Path.Combine(real, "inner"));
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "dirlink"), Path.Combine("..", "real", "inner"));
        return (scan, real);
    }

    private static string RelativeToWorkingDirectory(string path)
    {
        var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), path);
        if (Path.IsPathRooted(relative))
        {
            Assert.Skip("Working directory and temporary files are on different drives.");
        }

        return relative;
    }

    private void AssertSingleNode(string expected, params string[] inputs)
    {
        var result = Cli.Run(["network", "--json", .. inputs]);
        result.ExitCode.Should().Be(0, result.Stdout);
        using var output = JsonDocument.Parse(result.Stdout);
        var node = output.RootElement.GetProperty("nodes").EnumerateArray().Single();
        node.GetProperty("node").GetProperty("nodeId").GetByte().Should().Be(7);
        node.GetProperty("path").GetString().Should().EndWith(Path.GetRelativePath(_folder, expected));
    }

    [Fact]
    public void Network_DirectoryLinkThroughParent_ScansResolvedDirectory()
    {
        var (scan, real) = CreateLinkedDirectories();
        WriteTo(Path.Combine(real, "node-b.dcf"), "5");
        WriteTo(Path.Combine(scan, "node-a.dcf"), "5");
        var alias = Path.Combine(scan, "linked-real");
        CreateDirectoryLinkOrSkip(alias, Path.Combine("dirlink", ".."));

        NetworkInputPath.Resolve(alias).IsDirectory.Should().BeTrue();
        var result = Cli.Run("network", scan);
        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("2 configurations, 1 conflicts").And.Contain("nodeId");
    }

    [Fact]
    public void Resolve_FileSymlink_ReturnsTheTargetPath()
    {
        var payload = Path.Combine(_folder, "payload.dcf");
        WriteTo(payload, "5");
        var link = Path.Combine(_folder, "alias.dcf");
        CreateFileLinkOrSkip(link, payload);
        NetworkInputPath.Resolve(link).Target.Should().Be(Path.Combine(PhysicalFolder, "payload.dcf"));
    }

    [Fact]
    public void Resolve_DanglingDirectoryLink_ReturnsTheMissingTarget()
    {
        var missing = Path.Combine(_folder, "gone-dir");
        var link = Path.Combine(_folder, "missing-dir");
        CreateDirectoryLinkOrSkip(link, missing);
        NetworkInputPath.Resolve(link).Target.Should().Be(Path.Combine(PhysicalFolder, "gone-dir"));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("afile")]
    [InlineData("dangling")]
    [InlineData("filelink")]
    public void Resolve_DotDotAfterInvalidParent_DoesNotResolveToSibling(string parent)
    {
        var scan = Path.Combine(_folder, "scan");
        Directory.CreateDirectory(scan);
        WriteTo(Path.Combine(scan, "node.dcf"), "5");
        File.WriteAllText(Path.Combine(scan, "afile"), "x");
        CreateDirectoryLinkOrSkip(Path.Combine(scan, "dangling"), Path.Combine(scan, "gone"));
        CreateFileLinkOrSkip(Path.Combine(scan, "filelink"), Path.Combine(scan, "afile"));

        var act = () => NetworkInputPath.Resolve(Path.Combine(scan, parent, "..", "node.dcf"));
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
    public void Resolve_DotDotAtRoot_StaysAtRoot()
    {
        var root = Path.GetPathRoot(Path.GetFullPath(_folder))!;
        NetworkInputPath.Resolve(Path.Combine(root, "..")).Target.Should().Be(root);
    }

    [Fact]
    public void Resolve_MissingTrailingSegment_KeepsTheUnresolvedName()
    {
        var missing = Path.Combine(_folder, "gone.dcf");
        NetworkInputPath.Resolve(missing).Target.Should().Be(Path.Combine(PhysicalFolder, "gone.dcf"));
        var nested = () => NetworkInputPath.Resolve(Path.Combine(_folder, "gone", "node.dcf"));
        nested.Should().Throw<IOException>().WithMessage("*Invalid path*");
    }

    [Fact]
    public void Resolve_RelativeInput_IsMadeAbsolute()
    {
        NetworkInputPath.Resolve(RelativeToWorkingDirectory(_folder)).Target.Should().Be(PhysicalFolder);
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

        NetworkInputPath.NextLinkPath(@"D:\links\link.dcf", rawTarget).Should().Be(rawTarget);
    }

    [Theory]
    [InlineData(@"D:\links\link.dcf", @"\x.dcf", @"D:\x.dcf")]
    [InlineData(@"C:\links\link.dcf", @"C:x.dcf", @"C:\links\x.dcf")]
    [InlineData(@"D:\links\link.dcf", @"\dirlink\..\x.dcf", @"D:\dirlink\..\x.dcf")]
    [InlineData(@"C:\links\link.dcf", @"C:dirlink\..\x.dcf", @"C:\links\dirlink\..\x.dcf")]
    public void NextLinkPath_WindowsRootedButNotFullyQualifiedTarget_IsQualifiedAgainstLinkLocation(
        string link,
        string rawTarget,
        string expected)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Root-relative and drive-relative paths are Windows path syntax.");
        }

        var next = NetworkInputPath.NextLinkPath(link, rawTarget);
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

        NetworkInputPath.NextLinkPath("/links/link.dcf", "/data/x.dcf").Should().Be("/data/x.dcf");
    }

    [Fact]
    public void NextLinkPath_RelativeTarget_IsCombinedWithLinkDirectoryWithoutNormalizing()
    {
        var linkDirectory = Path.Combine(_folder, "links");
        var link = Path.Combine(linkDirectory, "link.dcf");
        var raw = Path.Combine("..", "data", "x.dcf");
        NetworkInputPath.NextLinkPath(link, raw).Should().Be(Path.Combine(linkDirectory, raw));
        NetworkInputPath.NextLinkPath("link.dcf", "target.dcf").Should().Be("target.dcf");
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
