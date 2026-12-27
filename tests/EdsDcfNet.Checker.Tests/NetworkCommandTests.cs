namespace EdsDcfNet.Checker.Tests;

using System.Text.Json;
using AwesomeAssertions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;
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

    [Fact]
    public void ConfiguredNode_Srdo_OnlyTransmittedValidIdentifiers()
    {
        var node = new DeviceConfigurationFile();
        node.DeviceCommissioning.NodeId = 1;
        var srdo = new CanOpenObject { Index = 0x1301 };
        node.ObjectDictionary.Objects.Add(srdo.Index, srdo);
        srdo.SubObjects[1] = new CanOpenSubObject { ParameterValue = "1" };
        srdo.SubObjects[5] = new CanOpenSubObject { DefaultValue = "0x101" };
        srdo.SubObjects[6] = new CanOpenSubObject { DefaultValue = "0x102" };
        ConfiguredNetworkNode.From(node)!.Producers.Select(p => p.Identifier).Should().Equal(0x101u, 0x102u);
        srdo.SubObjects[6].ParameterValue = "bad";
        ConfiguredNetworkNode.From(node)!.Producers.Should().ContainSingle();
        srdo.SubObjects[1].ParameterValue = "2";
        ConfiguredNetworkNode.From(node)!.Producers.Should().BeEmpty();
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
