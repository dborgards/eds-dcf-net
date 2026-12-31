namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;

public class CanOpenFdStructureTests
{
    private static readonly XNamespace Ns = "http://www.canopenfd.org/xml/1.0";

    [Theory]
    [InlineData("vendorID")]
    [InlineData("vendorInfo")]
    [InlineData("productCode")]
    [InlineData("revisionNumber")]
    [InlineData("deviceName")]
    [InlineData("deviceType")]
    [InlineData("versionInfo")]
    [InlineData("buildDate")]
    [InlineData("TransportLayers")]
    [InlineData("PhysicalLayer")]
    [InlineData("Bitrates")]
    [InlineData("NetworkManagement")]
    [InlineData("CANopenFDGeneralProperties")]
    [InlineData("CANopenFDMasterFeatures")]
    [InlineData("deviceCommissioning")]
    public void Read_RejectsAmbiguousSingletonsWithTheirLocation(string name)
    {
        var doc = XDocument.Parse(Probe);
        var original = doc.Descendants(Ns + name).SingleOrDefault();
        if (original == null)
        {
            var parent = name == "CANopenFDMasterFeatures" ? "NetworkManagement" : "DeviceIdentity";
            original = new XElement(Ns + name);
            doc.Descendants(Ns + parent).Single().Add(original);
        }
        original.AddAfterSelf(new XElement(original));
        var error = Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(doc.ToString()));
        error.Message.Should().Contain(original.Parent!.Name.LocalName).And.Contain("duplicate " + name);
    }

    [Fact]
    public void Read_DuplicateDummyAssignmentsCannotSilentlyOverwriteEachOther()
    {
        var xml = Description.Replace("</ApplicationLayers>",
            "<dummyUsage><dummy entry=\"Dummy0005=1\"/><dummy entry=\"Dummy0005=0\"/></dummyUsage></ApplicationLayers>");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml)).Message.Should().Contain("Dummy0005");
    }

    [Fact]
    public void Read_ForeignSiblingsAndRepeatedCapabilitiesSurviveEdits()
    {
        var input = Probe.Replace("</NetworkManagement>", "<deviceCommissioning xmlns=\"urn:test\"/></NetworkManagement>")
            .Replace("</DeviceFunction>", "<capabilities><label lang=\"de\">Test</label></capabilities></DeviceFunction>");
        var device = CanOpenFile.Xdc.ReadString(input);
        device.DeviceCommissioning.NodeId = 12;
        foreach (var output in new[] { CanOpenFile.Xdc.WriteToString(device), CanOpenFile.Xdc.UpdateString(input, device) })
        {
            XDocument.Parse(output).Descendants(XName.Get("deviceCommissioning", "urn:test")).Should().ContainSingle();
            var copy = CanOpenFile.Xdc.ReadString(output);
            copy.DeviceCommissioning.NodeId.Should().Be(12);
            copy.DeviceInfo.Fd!.Capabilities.Should().Equal("Counter and status", "Test");
        }
    }
}
