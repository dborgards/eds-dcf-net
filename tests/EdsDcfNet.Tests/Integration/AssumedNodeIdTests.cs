namespace EdsDcfNet.Tests.Integration;

using EdsDcfNet;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;

/// <summary>
/// A DCF without a readable <c>NodeID</c> is read as node-ID 1 (0 for an empty value), which is not the configuration of
/// node 1 (CiA 306-1 v1.4.0 § 7.3.5): the mark is public, and the 1 is never written for it.
/// </summary>
public class AssumedNodeIdTests
{
    private const string None = "-";

    private static string Dcf(string nodeIdLine, string newLine = "\n")
        => string.Join(newLine, new[]
        {
            "[DeviceInfo]",
            "VendorName=Vendor",
            "",
            "[DeviceComissioning]",
            "; the node",
            nodeIdLine,
            "NodeName=Pump",
            "Baudrate=500",
            "",
            "[MandatoryObjects]",
            "SupportedObjects=1",
            "1=0x1000",
            "",
            "[1000]",
            "ParameterName=Device type",
            "ObjectType=0x7",
            "DataType=0x0007",
            "AccessType=ro",
            "PDOMapping=0",
        }.Where(line => line != None)) + newLine;

    [Theory]
    [InlineData(None, 1, true)]
    [InlineData("NodeID=", 0, true)]
    [InlineData("NodeID=none", 1, true)]
    [InlineData("NodeID=256", 1, true)]
    [InlineData("NodeID=0", 0, false)]
    [InlineData("NodeID=1", 1, false)]
    [InlineData("NodeID=0x7F", 127, false)]
    public void ReadString_NodeIdLine_TellsAssumedFromStated(string line, byte nodeId, bool assumed)
    {
        var node = CanOpenFile.Dcf.ReadString(Dcf(line)).DeviceCommissioning;

        node.NodeId.Should().Be(nodeId);
        node.IsNodeIdAssumed.Should().Be(assumed);
    }

    [Fact]
    public void NodeId_SetToTheAssumedNumber_StatesIt()
    {
        var node = CanOpenFile.Dcf.ReadString(Dcf(None)).DeviceCommissioning;

        node.NodeId = 1;

        node.IsNodeIdAssumed.Should().BeFalse();
    }

    [Theory]
    [InlineData(None, 1)]
    [InlineData("NodeID=", 1)]
    [InlineData("NodeID=none", 1)]
    [InlineData(None, 2)]
    [InlineData("NodeID=", 2)]
    [InlineData("NodeID=none", 2)]
    [InlineData("NodeID=5", 1)]
    [InlineData(None, 127)]
    public void UpdateString_NodeIdSet_WritesIt(string line, byte nodeId)
    {
        foreach (var newLine in new[] { "\n", "\r\n" })
        {
            var text = Dcf(line, newLine);
            var dcf = CanOpenFile.Dcf.ReadString(text);
            dcf.DeviceCommissioning.NodeId = nodeId;

            var updated = CanOpenFile.Dcf.UpdateString(text, dcf);

            var lines = updated.Split(new[] { newLine }, StringSplitOptions.None);
            lines.Where(l => l.StartsWith("NodeID", StringComparison.Ordinal)).Should().Equal("NodeID=" + nodeId);
            lines.Where(l => !l.StartsWith("NodeID", StringComparison.Ordinal)).Should().Equal(
                text.Split(new[] { newLine }, StringSplitOptions.None).Where(l => !l.StartsWith("NodeID", StringComparison.Ordinal)));
            CanOpenFile.Dcf.ReadString(updated).DeviceCommissioning.IsNodeIdAssumed.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(None)]
    [InlineData("NodeID=")]
    [InlineData("NodeID=none")]
    public void UpdateString_AssumedNodeId_LeavesItsLineAlone(string line)
    {
        var text = Dcf(line);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        CanOpenFile.Dcf.UpdateString(text, dcf).Should().BeSameAs(text);

        dcf.DeviceCommissioning.NodeName = "Valve";

        CanOpenFile.Dcf.UpdateString(text, dcf).Should().Be(text.Replace("NodeName=Pump", "NodeName=Valve"));
    }

    [Theory]
    [InlineData(None)]
    [InlineData("NodeID=")]
    [InlineData("NodeID=none")]
    public void UpdateString_NodeId0SetForAnAssumedOne_IsRejected(string line)
    {
        var text = Dcf(line);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeId = 0;

        var act = () => CanOpenFile.Dcf.UpdateString(text, dcf);

        act.Should().Throw<DcfWriteException>().WithMessage("*NodeId 0*");
    }

    [Theory]
    [InlineData("NodeID=1")]
    [InlineData("NodeID=7")]
    public void UpdateString_StatedNodeIdTakenBack_RemovesItsLine(string line)
    {
        var text = Dcf(line);
        var dcf = CanOpenFile.Dcf.ReadString(text);
        dcf.DeviceCommissioning.NodeId = 1;
        dcf.DeviceCommissioning.IsNodeIdAssumed = true;

        CanOpenFile.Dcf.UpdateString(text, dcf).Should().Be(Dcf(None));
    }

    [Theory]
    [InlineData(None)]
    [InlineData("NodeID=")]
    [InlineData("NodeID=none")]
    public void WriteToString_AssumedNodeId_KeepsItMissing_ValidatedRoundTrip(string line)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        var written = CanOpenFile.Dcf.WriteToString(dcf);

        written.Should().NotContain("NodeID");
        var again = CanOpenFile.Dcf.ReadString(written);
        again.DeviceCommissioning.IsNodeIdAssumed.Should().BeTrue();
        CanOpenFile.Dcf.WriteToString(again, CanOpenWriteOptions.Validated).Should().Be(written);
    }

    [Theory]
    [InlineData(None)]
    [InlineData("NodeID=")]
    [InlineData("NodeID=none")]
    public void UpdateString_ReadModelOntoATextWithANodeId_RemovesItsLine(string line)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        CanOpenFile.Dcf.UpdateString(Dcf("NodeID=7"), dcf).Should().Be(Dcf(None));
    }

    [Theory]
    [InlineData(None, true)]
    [InlineData("NodeID=1", false)]
    public void Validate_FormulaThatOnlyFitsNode1_IsReportedForAnAssumedNodeId(string line, bool reported)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));
        dcf.ObjectDictionary.Objects[0x1000].ParameterValue = "$NODEID+0xFFFFFFFE";

        var issues = CanOpenFile.Validate(dcf, new CanOpenValidationOptions { CheckValueRanges = true });

        issues.Any(i => i.Path.Contains("ParameterValue")).Should().Be(reported);
    }

    [Theory]
    [InlineData(None, true)]
    [InlineData("NodeID=1", false)]
    public void Validate_MandatoryEntries_ReportsAnAssumedNodeId(string line, bool reported)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        var issues = CanOpenFile.Validate(dcf, new CanOpenValidationOptions { RequireMandatoryEntries = true });

        issues.Any(i => i.Path == "DeviceCommissioning").Should().Be(reported);
    }

    [Theory]
    [InlineData(None, true)]
    [InlineData("NodeID=1", false)]
    public void XdcWriteDiagnostics_AssumedNodeId_IsReported(string line, bool reported)
    {
        var dcf = CanOpenFile.Dcf.ReadString(Dcf(line));

        CanOpenFile.Xdc.GetWriteDiagnostics(dcf)
            .Any(d => d.Path == "DeviceCommissioning.NodeId" && d.Kind == WriteDiagnosticKind.Reduced)
            .Should().Be(reported);
        CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(dcf)).DeviceCommissioning.NodeId.Should().Be(1);
    }

    [Fact]
    public void XdcWriteDiagnostics_OmittedCommissioning_IsNotReported()
    {
        var dcf = new DeviceConfigurationFile();
        dcf.DeviceCommissioning.IsNodeIdAssumed = true;

        CanOpenFile.Xdc.GetWriteDiagnostics(dcf).Should().NotContain(d => d.Path == "DeviceCommissioning.NodeId");
    }
}
