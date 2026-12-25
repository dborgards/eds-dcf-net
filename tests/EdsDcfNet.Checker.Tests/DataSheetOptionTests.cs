namespace EdsDcfNet.Checker.Tests;

using AwesomeAssertions;
using Xunit;

/// <summary><c>--eds</c> and <c>--last-eds</c>: DCF files checked against the EDS they are based on.</summary>
[Collection("CheckerConsole")]
public sealed class DataSheetOptionTests : IDisposable
{
    private const string Setting = """

        [ManufacturerObjects]
        SupportedObjects=1
        1=0x2000

        [2000]
        ParameterName=Setting
        ObjectType=0x7
        DataType=0x0005
        AccessType=rw
        DefaultValue=1
        PDOMapping=0

        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "edsdcf-ref-" + Guid.NewGuid().ToString("N"));

    public DataSheetOptionTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Write(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    private string WriteEds(string name = "device.eds") => Write(name, Samples.CleanEds + Setting + "HighLimit=100\n");

    private string WriteDcf(string lastEds, string value = "200") => Write(
        "node.dcf",
        Samples.CleanEds.Replace("[DeviceInfo]", "LastEDS=" + lastEds + "\n\n[DeviceInfo]", StringComparison.Ordinal) +
        Setting + "ParameterValue=" + value + "\n\n[DeviceComissioning]\nNodeID=5\nNodeName=N\nBaudrate=250\nNetNumber=1\nNetworkName=Net\n");

    [Fact]
    public void Eds_ReportsWhatTheDcfAloneDoesNotShow()
    {
        var dcf = WriteDcf(string.Empty);
        var eds = WriteEds();

        Cli.Run(dcf).ExitCode.Should().Be(0);
        var result = Cli.Run("--eds", eds, dcf);

        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("error REF006 [2000] ParameterValue=200: ParameterValue 200 is above HighLimit 100 in device.eds.");
        Cli.Run("--eds", eds, "--severity", "REF006=none", dcf).ExitCode.Should().Be(0);
        Cli.Run("--eds", eds, "--no-library", dcf).ExitCode.Should().Be(1);
        Cli.Run("--eds", eds, WriteDcf(string.Empty, "100")).ExitCode.Should().Be(0);
    }

    [Theory]
    [InlineData("device.eds")]
    [InlineData("DEVICE.EDS")]
    [InlineData("C:\\project\\device.eds")]
    [InlineData("/elsewhere/device.eds")]
    public void LastEds_IsFoundByFileNameInTheFolderOfTheDcf(string lastEds)
    {
        WriteEds();
        WriteDcf(lastEds);

        var result = Cli.Run("--last-eds", _dir);

        result.ExitCode.Should().Be(1);
        result.Stdout.Should().Contain("REF006");
        result.Stderr.Should().BeEmpty();
    }

    [Fact]
    public void LastEds_Empty_IsNamedAndTheOtherChecksCount()
    {
        var result = Cli.Run("--last-eds", WriteDcf(string.Empty));

        result.ExitCode.Should().Be(0);
        result.Stderr.Should().Contain("was not checked against its EDS: LastEDS is empty.");

        var text = File.ReadAllText(Path.Combine(_dir, "node.dcf"));
        var withoutFileInfo = Write("bare.dcf", text[text.IndexOf("[DeviceInfo]", StringComparison.Ordinal)..]);
        Cli.Run("--last-eds", withoutFileInfo).Stderr.Should().Contain("LastEDS is empty.");
    }

    [Theory]
    [InlineData("gone.eds")]
    [InlineData("other.txt")]
    [InlineData("broken.eds")]
    public void LastEds_NotAvailable_ReturnsTwo(string lastEds)
    {
        Write("other.txt", "text");
        Write("broken.eds", string.Empty);

        var result = Cli.Run("--last-eds", WriteDcf(lastEds));

        result.ExitCode.Should().Be(2, "the requested check did not run");
        result.Stderr.Should().Contain("was not checked against its EDS")
            .And.Contain("1 DCF file(s) could not be checked against their EDS.")
            .And.NotContain("could not be read.");
        result.Stdout.Should().Contain("node.dcf", "the other checks still ran");
    }

    [Fact]
    public void LastEds_DcfThatCannotBeLoaded_ReturnsTwoAndStillReportsIt()
    {
        var result = Cli.Run("--last-eds", Write("broken.dcf", "[DeviceComissioning]\nNodeID=200\n"));

        result.ExitCode.Should().Be(2);
        result.Stderr.Should().Contain("was not checked against its EDS");
        result.Stdout.Should().Contain("LIB002");
    }

    [Fact]
    public void MalformedNumberInEitherFile_IsReadLenientlyAndTheOtherFilesAreChecked()
    {
        const string vendor = "VendorNumber=0x10";
        const string malformed = "VendorNumber=0x-1";
        var eds = WriteEds();
        var good = WriteDcf("device.eds");
        var badDcf = Write("bad.dcf", File.ReadAllText(good).Replace(vendor, malformed, StringComparison.Ordinal));
        var badEds = Write("bad.eds", File.ReadAllText(eds).Replace(vendor, malformed, StringComparison.Ordinal));

        var given = Cli.Run("--eds", badEds, good);
        given.ExitCode.Should().Be(1);
        given.Stdout.Should().Contain("REF006").And.Contain("in bad.eds.");

        var named = Cli.Run("--last-eds", badDcf, good);
        named.ExitCode.Should().Be(1);
        named.Stderr.Should().BeEmpty();
        named.Stdout.Should().Contain("error MND003 [DeviceInfo] " + malformed).And.Contain("Checked 2 file(s)");
        named.Stdout.Split("error REF006").Should().HaveCount(3, "both files are checked against the EDS");
    }

    [Fact]
    public void Val004SwitchedOff_LeavesTheValueToRef006()
    {
        var eds = WriteEds();
        var dcf = WriteDcf(string.Empty);
        File.WriteAllText(dcf, File.ReadAllText(dcf).Replace("ParameterValue=200", "HighLimit=100\nParameterValue=200", StringComparison.Ordinal));

        Cli.Run("--eds", eds, dcf).Stdout.Should().Contain("VAL004").And.NotContain("REF006");
        Cli.Run("--eds", eds, "--severity", "VAL004=none", dcf).Stdout.Should().Contain("REF006").And.NotContain("VAL004");
    }

    [Fact]
    public void WrongUse_ReturnsTwo()
    {
        var eds = WriteEds();
        var dcf = WriteDcf(string.Empty);

        Cli.Run("--eds").ExitCode.Should().Be(2);
        Cli.Run("--eds", eds, "--last-eds", dcf).Stderr.Should().Contain("Use either --eds or --last-eds.");
        Cli.Run("--eds", Path.Combine(_dir, "gone.eds"), dcf).ExitCode.Should().Be(2);
        Cli.Run("--eds", Write("broken.eds", string.Empty), dcf).ExitCode.Should().Be(2);
    }
}
