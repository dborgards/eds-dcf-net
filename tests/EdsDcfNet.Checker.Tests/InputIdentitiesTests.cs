namespace EdsDcfNet.Checker.Tests;

using AwesomeAssertions;
using Xunit;

/// <summary>
/// Identity of inputs whose stored spelling cannot be read on Windows (issue 840). The file IDs are
/// stubs, so no ReFS volume or network share is needed.
/// </summary>
[Collection("CheckerConsole")]
public sealed class InputIdentitiesTests : IDisposable
{
    private readonly string _folder = NetworkInputPath.Resolve(Directory.CreateTempSubdirectory().FullName).Target;

    public void Dispose() => Directory.Delete(_folder, true);

    [Theory]
    [InlineData("A.dcf", "B.dcf", "1", "2", "x", "x", InputIdentity.New)] // full IDs differ, index collides
    [InlineData("A.dcf", "a.dcf", "1", "2", "x", "x", InputIdentity.New)] // case-sensitive siblings
    [InlineData("A.dcf", "B.dcf", "1", "1", "x", "x", InputIdentity.Known)]
    [InlineData("A.dcf", "a.dcf", "1", "1", null, null, InputIdentity.Known)]
    [InlineData("A.dcf", "A.dcf", null, null, null, null, InputIdentity.Known)]
    [InlineData("A.dcf", "B.dcf", null, null, null, null, InputIdentity.New)]
    [InlineData("A.dcf", "B.dcf", null, null, "x", "y", InputIdentity.New)]
    [InlineData("A.dcf", "B.dcf", null, null, "x", "x", InputIdentity.PossiblyKnown)]
    [InlineData("A.dcf", "B.dcf", "1", null, "x", "x", InputIdentity.PossiblyKnown)]
    [InlineData("A.dcf", "a.dcf", null, null, "x", "x", InputIdentity.Known)]
    [InlineData("A.dcf", "a.dcf", null, null, "x", "y", InputIdentity.New)]
    [InlineData("S.dcf", "\u017F.dcf", null, null, "x", "x", InputIdentity.PossiblyKnown)] // long s is another name
    [InlineData("A.dcf", "a.dcf", null, null, null, null, InputIdentity.PossiblyNew)]
    [InlineData("A.dcf", "a.dcf", "1", null, null, "x", InputIdentity.PossiblyNew)]
    public void Add_SecondUnverifiedPath(
        string first, string second, string? firstId, string? secondId, string? firstIndex, string? secondIndex, object expected)
    {
        var identities = new InputIdentities(
            windows: true,
            path => path == first ? new WindowsFileKey(firstId, firstIndex) : new WindowsFileKey(secondId, secondIndex));

        identities.Add(first, verified: false).Should().Be(InputIdentity.New);
        identities.Add(second, verified: false).Should().Be((InputIdentity)expected);
    }

    [Fact]
    public void Add_LaterPathToASkippedInput_IsNew()
    {
        var identities = new InputIdentities(
            windows: true, path => path == "A.dcf" ? default : new WindowsFileKey("volume:2", "volume:2"));

        identities.Add("A.dcf", verified: false).Should().Be(InputIdentity.New);
        identities.Add("a.dcf", verified: false).Should().Be(InputIdentity.PossiblyNew);
        identities.Add("B.dcf", verified: false).Should().Be(InputIdentity.New, "a.dcf was skipped");
        identities.Add("C.dcf", verified: false).Should().Be(InputIdentity.Known);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Add_VerifiedOrNotOnWindows_ThePathIsTheIdentity(bool windows, bool verified)
    {
        var identities = new InputIdentities(windows, _ => throw new InvalidOperationException("no ID is needed"));

        identities.Add("Node.dcf", verified).Should().Be(InputIdentity.New);
        identities.Add("node.dcf", verified).Should().Be(InputIdentity.New);
        identities.Add("Node.dcf", verified).Should().Be(InputIdentity.Known);
    }

    [Fact]
    public void FileKey_InvalidIds_AreNotIdentities()
    {
        WindowsFileKey.FormatLegacyId(true, 1, 0).Should().BeNull();
        WindowsFileKey.FormatLegacyId(true, 1, ulong.MaxValue).Should().BeNull();
        WindowsFileKey.FormatLegacyId(true, 1, 2).Should().Be("00000001:0000000000000002");
        WindowsFileKey.FormatLegacyId(false, 1, 2).Should().BeNull("the call failed");
        WindowsFileKey.FormatId(false, 1, 2, 3).Should().BeNull("the call failed");
        WindowsFileKey.FormatId(true, 1, 0, 0).Should().BeNull();
        WindowsFileKey.FormatId(true, 1, ulong.MaxValue, ulong.MaxValue).Should().BeNull();
        WindowsFileKey.FormatId(true, 1, 2, 3).Should().Be("0000000000000001:00000000000000020000000000000003");
        WindowsFileKey.FormatId(true, 1, 0, ulong.MaxValue).Should().NotBeNull();
    }

    [Fact]
    public void FileKey_Read_IdentifiesTheSameWindowsFileAndMissesUnknownPaths()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("File keys are read with the Windows handle API.");
        }

        var path = Write("Node.dcf", "5");
        var key = WindowsFileKey.Read(path);
        (key.Id ?? key.LegacyId).Should().NotBeNull();
        WindowsFileKey.Read(path).Should().Be(key);
        WindowsFileKey.Read(Write("Other.dcf", "5")).Should().NotBe(key);
        WindowsFileKey.Read(Path.Combine(_folder, "missing.dcf")).Should().Be(default(WindowsFileKey));
        WindowsFileKey.Read(_folder).Should().NotBe(default(WindowsFileKey));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData("volume:1", 2)]
    public void Network_FilesWithTheSameIndex_ReportTheConflictOfTheSecond(string? index, int exitCode)
    {
        var result = Run(_ => new WindowsFileKey(null, index), Write("A.dcf", "5"), Write("B.dcf", "5"));

        result.Output.Should().Contain("2 configurations, 1 conflicts");
        result.ExitCode.Should().Be(exitCode);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData("volume:1", 2)]
    public void Network_DirectoriesWithTheSameIndex_ReportTheConflictOfTheSecond(string? index, int exitCode)
    {
        Write(Path.Combine("one", "A.dcf"), "5");
        Write(Path.Combine("two", "B.dcf"), "5");

        // Only the directories collide; the parent shares the index as well.
        var result = Run(path => new WindowsFileKey(null, Directory.Exists(path) ? index : path), _folder);

        result.Output.Should().Contain("2 configurations, 1 conflicts");
        result.ExitCode.Should().Be(exitCode);
    }

    [Fact]
    public void Network_AliasWithTheSameFullId_CountsOnce()
    {
        var result = Run(_ => new WindowsFileKey("volume:1", null), Write("A.dcf", "5"), Write("B.dcf", "5"));

        result.Output.Should().Contain("1 configurations, 0 conflicts");
        result.ExitCode.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Add_DirectoryCycleWithoutUniqueIds_Ends(bool atRoot)
    {
        var identities = new InputIdentities(windows: true, _ => new WindowsFileKey(null, "volume:1"));
        var path = atRoot ? Path.GetPathRoot(_folder)! : Path.Combine(_folder, "loop");
        var visited = 0;
        while (visited < 10 && identities.Add(path, verified: false) is InputIdentity.New or InputIdentity.PossiblyKnown)
        {
            visited++;
            path = Path.Combine(path, "loop");
        }

        visited.Should().Be(2);
    }

    [Fact]
    public void Add_DirectoryBelowTwoSpellingsOfItsParent_IsNoCycle()
    {
        var identities = new InputIdentities(windows: true, _ => new WindowsFileKey(null, "volume:1"));
        var parent = Path.Combine(_folder, "Nodes");
        var alias = Path.Combine(_folder, "NODES");

        identities.Add(parent, verified: false).Should().Be(InputIdentity.New);
        identities.Add(alias, verified: false).Should().Be(InputIdentity.Known);
        identities.Add(Path.Combine(parent, "axis"), verified: false).Should().Be(InputIdentity.PossiblyKnown);
    }

    [Fact]
    public void Network_SpellingThatCannotBeToldApart_IsIncompleteInput()
    {
        var path = Write("node.dcf", "5");
        var alias = Path.Combine(_folder, "NODE.dcf");
        if (!File.Exists(alias))
        {
            File.Copy(path, alias);
        }

        var result = Run(_ => default, path, alias);

        result.Output.Should().Contain("1 configurations, 0 conflicts").And.Contain("NODE.dcf: skipped");
        result.ExitCode.Should().Be(2);
    }

    // No name can be listed, so no spelling is verified.
    private static (int ExitCode, string Output) Run(Func<string, WindowsFileKey> readKey, params string[] args)
    {
        var (originalOut, originalError) = (Console.Out, Console.Error);
        using var output = new StringWriter();
        try
        {
            Console.SetOut(output);
            Console.SetError(output);
            var inputs = new NetworkCommand.NetworkInputs(windows: true, readKey, (_, _) => []);
            return (NetworkCommand.Run(args, inputs), output.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    private string Write(string name, string node)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Samples.CleanEds + $"""

            [DeviceComissioning]
            NodeID={node}
            NetNumber=1
            Baudrate=250
            """);
        return path;
    }
}
