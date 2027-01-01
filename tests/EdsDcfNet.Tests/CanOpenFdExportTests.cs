namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;

public class CanOpenFdExportTests
{
    private static string Legacy => Description.Replace("1234ABCD_Probe.xdd", "Old file.xdd")
        .Replace("baseClock=", "clockVal=")
        .Replace("<deviceName>Counter</deviceName>", """
            <productCode>0x00000001</productCode>
            <vendorInfo><label lang="de">Beispiel</label><label lang="en">Example</label></vendorInfo>
            <deviceName><label lang="en">Counter</label><label lang="de">Zähler</label></deviceName>
            """)
        .Replace("</ApplicationLayers>", "<dummyUsage><dummy entry='Dummy0001=1'/><dummy entry='Dummy0002=0'/></dummyUsage></ApplicationLayers>");

    [Theory]
    [InlineData("", "")]
    [InlineData("v:note='keep'", "")]
    [InlineData("", "<v:extension/>")]
    [InlineData("clockValActual='40' v:note='keep'", "<v:extension/>")]
    public void Export_ReportsEntireUnsetCommissioningElement(string attributes, string children)
    {
        var doc = XDocument.Parse(Probe);
        var ns = doc.Root!.Name.Namespace;
        doc.Descendants(ns + "deviceCommissioning").Single().ReplaceWith(XElement.Parse($"""
            <deviceCommissioning xmlns="{ns}" xmlns:v="urn:v" nodeID="0" nodeName=""
                networkID="0" networkName="" master="false" {attributes}>{children}</deviceCommissioning>
            """));
        var result = CanOpenFile.Xdc.ExportCanonicalString(doc.ToString(), "Device.xdc");
        result.Losses.Should().ContainSingle(d => d.Path == "deviceCommissioning" && d.Kind == WriteDiagnosticKind.Omitted);
        result.Losses.Any(d => d.Path == "deviceCommissioning/clockValActual").Should().Be(attributes.Contains("clockValActual"));
        XDocument.Parse(result.Xml).Descendants(ns + "deviceCommissioning").Should().BeEmpty();
        CanOpenFile.Xdc.ExportCanonicalString(result.Xml, "Device.xdc").Losses.Should().BeEmpty();
    }

    [Theory]
    [InlineData("<!--c1-->Counter")]
    [InlineData("<label lang='en'><!--c1-->Counter</label>")]
    public void Export_PreservesCommentsWhenReducingLegacyContent(string name)
    {
        var source = Description.Replace("baseClock=", "clockVal=")
            .Replace("<deviceName>Counter</deviceName>", $"<deviceName>{name}</deviceName>")
            .Replace("</ApplicationLayers>", "<dummyUsage><!--c2--><dummy entry='Dummy0001=1'/></dummyUsage></ApplicationLayers>");
        var export = CanOpenFile.Xdd.ExportCanonicalString(source, "1234ABCD_Device.xdd");
        export.Xml.Should().Contain("<!--c1-->").And.Contain("<!--c2-->").And.NotContain("<dummyUsage");
        var copy = CanOpenFile.Xdd.ExportCanonicalString(export.Xml, "1234ABCD_Device.xdd");
        copy.Xml.Should().Be(export.Xml);
        copy.Losses.Should().BeEmpty();
    }

    [Fact]
    public void Description_CanOmitOptionalNameAndManagement()
    {
        var doc = XDocument.Parse(Description);
        var ns = doc.Root!.Name.Namespace;
        doc.Descendants(ns + "deviceName").Remove();
        doc.Descendants(ns + "NetworkManagement").Remove();
        var result = CanOpenFile.Xdd.ExportCanonicalString(doc.ToString(), "1234ABCD_Device.xdd");
        result.Losses.Should().BeEmpty();
        CanOpenFile.Xdd.ReadString(result.Xml).DeviceInfo.ProductName.Should().BeEmpty();
    }

    [Fact]
    public void Export_ReportsDisabledReservedDummyEvenWithPreservedWhitespace()
    {
        var input = Legacy.Replace("<dummyUsage>", "<dummyUsage xml:space='preserve'>")
            .Replace("<dummy entry='Dummy0001=1'/>", "<dummy entry='Dummy0001=0'>  </dummy>");
        var export = CanOpenFile.Xdd.ExportCanonicalString(input, "1234ABCD_Device.xdd");
        export.Losses.Should().ContainSingle(d => d.Path == "dummyUsage/Dummy0001");
        export.Xml.Should().NotContain("Dummy0001");
    }

    [Theory]
    [InlineData("<dummy entry='Dummy0001=1'/>", "<dummy entry='Dummy0001=1'>text</dummy>")]
    [InlineData("<dummy entry='Dummy0001=1'/>", "<dummy entry='Dummy0001=1'><extra/></dummy>")]
    [InlineData("<deviceName>", "<deviceName><extra/>")]
    [InlineData(">Counter</label>", "><extra/>Counter</label>")]
    public void Export_RejectsUnrepresentableChildren(string before, string after)
    {
        Assert.Throws<XddWriteException>(() =>
            CanOpenFile.Xdd.ExportCanonicalString(Legacy.Replace(before, after), "1234ABCD_Device.xdd"));
    }

    [Fact]
    public void Description_SortsKnownFieldsInPlaceAndAcceptsEmptyDummyWhitespace()
    {
        var input = Legacy.Replace("<vendorInfo>", "<v:extra xmlns:v='urn:vendor'/><vendorInfo>")
            .Replace("</DeviceIdentity>", "<!--last--></DeviceIdentity>")
            .Replace("<dummy entry='Dummy0001=1'/>", "<dummy entry='Dummy0001=1'> \r\n </dummy>");
        var export = CanOpenFile.Xdd.ExportCanonicalString(input, "1234ABCD_Device.xdd");
        var doc = XDocument.Parse(export.Xml);
        var identity = doc.Descendants(doc.Root!.Name.Namespace + "DeviceIdentity").Single();
        identity.Elements().Select(e => e.Name.LocalName).Should().Equal("vendorID", "vendorInfo", "extra", "productCode", "deviceName");
        identity.LastNode.Should().BeOfType<XComment>();
        export.Xml.Should().NotContain("Dummy0001");
    }

    [Fact]
    public void Description_ReportsReductionsPreservesTranslationsAndSortsIdentity()
    {
        const string file = "1234ABCD_Device.xdd";
        var export = CanOpenFile.Xdd.ExportCanonicalString(Legacy, file);
        export.Losses.Select(d => d.Kind).Should().Equal(WriteDiagnosticKind.Reduced, WriteDiagnosticKind.Omitted);
        export.ImportDiagnostics.Should().NotBeEmpty();
        var doc = XDocument.Parse(export.Xml);
        var ns = doc.Root!.Name.Namespace;
        var identity = doc.Descendants(ns + "DeviceIdentity").Single();
        identity.Elements().Select(e => e.Name.LocalName).Should().Equal("vendorID", "vendorInfo", "productCode", "deviceName");
        identity.Descendants(ns + "label").Select(e => e.Value).Should().Equal("Beispiel", "Example");
        doc.Descendants(ns + "ProfileBody").Attributes("fileName").Select(a => a.Value).Should().Equal(file, file);
        var copy = CanOpenFile.Xdd.ReadString(export.Xml, new() { StrictParsing = true });
        copy.DeviceInfo.ProductName.Should().Be("Counter");
        copy.ObjectDictionary.DummyUsage.Should().ContainSingle().And.ContainKey(2);
        var again = CanOpenFile.Xdd.ExportCanonicalString(export.Xml, file);
        again.Losses.Should().BeEmpty();
        again.Xml.Should().Be(export.Xml);
    }

    [Fact]
    public void Configuration_OmitsOnlyKnownLegacyAttributes()
    {
        var input = Probe.Replace("actualBitrates=", "xmlns:v='urn:vendor' v:clockValActual='keep' clockValActual='80' bitratesIndexActualInfo='note' bitratesIndexActual=");
        var export = CanOpenFile.Xdc.ExportCanonicalString(input, "New.xdc");
        export.Losses.Select(d => d.Path).Should().Equal("deviceCommissioning/clockValActual", "deviceCommissioning/bitratesIndexActualInfo");
        export.Xml.Should().Contain("v:clockValActual").And.NotContain("bitratesIndexActual");
        CanOpenFile.Xdc.ReadString(export.Xml, new() { StrictParsing = true }).DeviceCommissioning.FdBitrateIndex.Should().Be(21);
    }

    [Fact]
    public void Export_RejectsAmbiguousReductionsAndInvalidTargets()
    {
        const string file = "1234ABCD_Device.xdd";
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.ExportCanonicalString(Legacy.Replace("<deviceName>", "<deviceName>mixed"), file));
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.ExportCanonicalString(Legacy.Replace("<dummy entry='Dummy0001", "<dummy extra='keep' entry='Dummy0001"), file));
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.ExportCanonicalString(Legacy, "wrong.xdd"));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.ExportCanonicalString(Probe, "invalid name.xdc"));
        Assert.Throws<ArgumentNullException>(() => CanOpenFile.Xdc.ExportCanonicalString(Probe, null!));
        var classic = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.xdd"));
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.ExportCanonicalString(classic, file));
    }
}
