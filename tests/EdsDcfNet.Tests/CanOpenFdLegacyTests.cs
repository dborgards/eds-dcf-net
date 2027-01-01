namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Extensions;
using EdsDcfNet.Models;
using static CanOpenFdReaderTests;

public class CanOpenFdLegacyTests
{
    private static readonly CanOpenFileOptions Strict = new() { StrictParsing = true };
    private static readonly XNamespace Ns = "http://www.canopenfd.org/xml/1.0";

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void BitrateWithInfo_PreservesClockSlotOnInsertionAndReplacement(bool compatible, bool add)
    {
        var input = Description.Replace("baseClock=\"40\"", "clockVal=\"40\" bitratesIndexInfo=\"x\"");
        var model = CanOpenFile.Xdd.ReadString(input);
        var rates = model.DeviceInfo.Fd!.Bitrates;
        if (add)
            rates.Add(new("33", 40, "5M"));
        else
            rates[0] = rates[0] with { BaseClock = 80 };

        var result = compatible ? CanOpenFile.Xdd.UpdateCompatibleString(input, model) : CanOpenFile.Xdd.UpdateString(input, model);
        result.Should().Contain(add ? "clockVal=\"40\" bitratesIndexInfo=\"5M\"" : "clockVal=\"80\" bitratesIndexInfo=\"x\"");
        CanOpenFile.Xdd.ReadString(result).DeviceInfo.Fd!.Bitrates.Should().Equal(rates);
    }

    [Theory]
    [InlineData("clockValActual", "40")]
    [InlineData("bitratesIndexActualInfo", "A &amp; B")]
    public void SingleLegacyAttribute_PreservedByEditAndReportedOnceOnExport(string name, string value)
    {
        var input = Probe.Replace("actualBitrates=", $"{name}='{value}' actualBitrates=");
        var read = CanOpenFile.Xdc.ReadStringWithDiagnostics(input);
        read.Diagnostics.Should().ContainSingle(d => d.Path.EndsWith("/" + name, StringComparison.Ordinal));
        CanOpenFile.Xdc.UpdateCompatibleString(input, read.Model).Should().Be(input);
        read.Model.ObjectDictionary.Objects[0x1017].ParameterValue = "501";
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(input, read.Model);
        edited.Should().Be(input.Replace("actualValue=\"250\"", "actualValue=\"501\""));

        var export = CanOpenFile.Xdc.ExportCanonicalString(edited, "Edited.xdc");
        var loss = export.Losses.Should().ContainSingle().Which;
        loss.Kind.Should().Be(WriteDiagnosticKind.Omitted);
        loss.Path.Should().Be("deviceCommissioning/" + name);
        export.Xml.Should().NotContain(name + "=");
        CanOpenFile.Xdc.ReadString(export.Xml, Strict).ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("501");
        CanOpenFile.Xdc.ExportCanonicalString(export.Xml, "Edited.xdc").Losses.Should().BeEmpty();
    }

    [Fact]
    public void CompatibleEdit_MayRetainButNotRemoveCreationDate()
    {
        var input = Probe.Replace(" fileCreationDate=\"2026-12-31\"", "");
        var node = CanOpenFile.Xdc.ReadString(input);
        CanOpenFile.Xdc.UpdateCompatibleString(input, node).Should().Be(input);
        node.ObjectDictionary.Objects[0x1017].ParameterValue = "501";
        CanOpenFile.Xdc.UpdateCompatibleString(input, node).Should().Be(input.Replace("actualValue=\"250\"", "actualValue=\"501\""));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(node));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateString(input, node));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateCompatibleString(Probe, node));
    }

    [Fact]
    public void CompatibleEdit_OnlyRetainsExistingFullSubindexRange()
    {
        var doc = XDocument.Parse(Description);
        var array = doc.Descendants(Ns + "CANopenFDDataObject").First();
        var template = array.Elements().Last();
        for (int i = 2; i <= byte.MaxValue; i++)
        {
            var entry = new XElement(template);
            entry.SetAttributeValue("subIndex", $"{i:X2}");
            array.Add(entry);
        }
        var input = doc.ToString();
        var eds = CanOpenFile.Xdd.ReadString(input);
        CanOpenFile.Xdd.UpdateCompatibleString(input, eds).Should().Be(input);
        eds.ObjectDictionary.Objects[0x1017].DefaultValue = "501";
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(input, eds);
        edited.Replace("defaultValue=\"501\"", "defaultValue=\"0\"").Should().Be(input);
        var copy = CanOpenFile.Xdd.ReadString(edited);
        copy.ObjectDictionary.Objects[0x1000].SubObjects.Should().HaveCount(256);
        copy.ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("501");
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(eds));
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateCompatibleString(Description, eds));
        array.Remove();
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateCompatibleString(doc.ToString(), eds));
    }

    [Fact]
    public void ClockAlias_IsScopedToNewQualifiedRatesInALegacyBitratesContainer()
    {
        var source = CanOpenFile.Xdd.ReadString(Description.Replace("baseClock=", "clockVal="));
        var rates = source.DeviceInfo.Fd!.Source!.Descendants(Ns + "Bitrates").Single();
        XNode[] untouched =
        [
            new XComment("vendor hint"),
            new XElement(XName.Get("supportedBitrates", "urn:vendor"), new XAttribute("baseClock", 80)),
            new XElement(Ns + "supportedBitrates", new XAttribute("clockVal", 80))
        ];
        foreach (var node in untouched)
            EdsDcfNet.Parsers.CanOpenFdLegacy.ForInsertion(rates, node).Should().BeSameAs(node);
    }

    [Fact]
    public void CompatibleEdit_ChangingVendorDoesNotInvalidateRetainedConfigurationName()
    {
        var input = Probe.Replace("Probe.xdc", "Old device.xdc");
        var node = CanOpenFile.Xdc.ReadString(input);
        node.DeviceInfo.VendorNumber = 0xDEADBEEF;
        CanOpenFile.Xdc.UpdateCompatibleString(input, node).Should().Be(input.Replace(">0x1234ABCD<", ">0xDEADBEEF<"));
        var description = CanOpenFile.Xdd.ReadString(Description);
        description.DeviceInfo.VendorNumber = 42;
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateCompatibleString(Description, description));
    }

    [Fact]
    public void CompatibleEdit_ChangingEveryBitrateKeepsLegacyDummyReadable()
    {
        var input = Description.Replace("baseClock=", "clockVal=")
            .Replace("</ApplicationLayers>", "<dummyUsage><dummy entry='Dummy0001=1'/></dummyUsage></ApplicationLayers>");
        var model = CanOpenFile.Xdd.ReadString(input);
        var rates = model.DeviceInfo.Fd!.Bitrates;
        for (var i = 0; i < rates.Count; ++i)
            rates[i] = rates[i] with { BaseClock = 80 };
        var xml = CanOpenFile.Xdd.UpdateCompatibleString(input, model);
        xml.Should().Contain("clockVal=\"80\"").And.NotContain("baseClock").And.Contain("entry='Dummy0001=1'");
        CanOpenFile.Xdd.ReadString(xml).DeviceInfo.Fd!.Bitrates.Should().Equal(rates);
    }

    [Fact]
    public void CompatibleEdit_RejectsClassicXml()
    {
        var input = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample_device.xdd"));
        var model = CanOpenFile.Xdd.ReadString(input);
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateCompatibleString(input, model));
    }

    [Fact]
    public void CompatibleEdit_RetainsExistingLegacyFieldsOnly()
    {
        var input = Description.Replace("1234ABCD_Probe.xdd", "Old device.xdd")
            .Replace("baseClock=", "clockVal=")
            .Replace("</ApplicationLayers>", "<!--keep--><dummyUsage><dummy entry='Dummy0001=1'/></dummyUsage></ApplicationLayers>");
        var eds = CanOpenFile.Xdd.ReadString(input);
        CanOpenFile.Xdd.UpdateCompatibleString(input, eds).Should().Be(input);
        eds.ObjectDictionary.Objects[0x1017].DefaultValue = "500";
        var edited = CanOpenFile.Xdd.UpdateCompatibleString(input, eds);
        edited.Replace("defaultValue=\"500\"", "defaultValue=\"0\"").Should().Be(input);
        CanOpenFile.Xdd.ReadString(edited).ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("500");
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateString(input, eds));
        eds.ObjectDictionary.DummyUsage[1] = false;
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateCompatibleString(input, eds));
        eds.FileInfo.FileName = "another bad name";
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateCompatibleString(input, eds));
    }

    [Fact]
    public void CompatibleEdit_UpdatesOnlyRequestedConfiguredValue()
    {
        var input = Probe.Replace("Probe.xdc", "Old device.xdc").Replace("networkID=", "netNumber=")
            .Replace("actualValue=\"250\"", "actualValue='250' ext:extra='keep' xmlns:ext='urn:test'");
        var model = CanOpenFile.Xdc.ReadString(input);
        model.ObjectDictionary.Objects[0x1017].ParameterValue = "501";
        CanOpenFile.Xdc.UpdateCompatibleString(input, model).Should().Be(input.Replace("actualValue='250'", "actualValue='501'"));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.UpdateString(input, model));
    }

    [Fact]
    public void Read_CurrentNamesRemainValidInStrictModeAndVendorExtensionsAreIgnored()
    {
        var input = Probe.Replace("networkName=", "xmlns:v=\"urn:test\" v:netName=\"ignore\" networkName=");
        var read = CanOpenFile.Xdc.ReadStringWithDiagnostics(input, Strict);
        read.Diagnostics.Should().BeEmpty();
        read.Model.DeviceCommissioning.NetworkName.Should().Be("Lab");
        var malformed = Description.Replace("objectType=\"8\"", "objectType=\"7\"");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(malformed));
    }

    [Fact]
    public void Read_RecoversCountedObjectsAndKeepsTheOriginalFields()
    {
        var input = Description.Replace("CANopenFDGeneralProperties", "CANopenFDGeneralFeatures")
            .Replace("objectType=\"8\"", "objectType=\"07\"").Replace("objectType=\"9\"", "objectType=\"07\"")
            .Replace("<deviceName>Counter</deviceName>", "<deviceName><label lang=\"en\">Counter</label><label lang=\"de\">Zähler</label></deviceName>")
            .Replace("</ApplicationLayers>", "<dummyUsage><dummy entry=\"Dummy0001=1\"/></dummyUsage></ApplicationLayers>");
        var read = CanOpenFile.Xdd.ReadStringWithDiagnostics(input);
        read.Model.DeviceInfo.ProductName.Should().Be("Counter");
        read.Model.DeviceInfo.NrOfTxPdo.Should().Be(1);
        var od = read.Model.ObjectDictionary;
        od.DummyUsage[1].Should().BeTrue();
        od.Objects[0x1000].ObjectType.Should().Be(CanOpenObjectType.Array);
        od.Objects[0x1000].SubObjects.Should().HaveCount(2);
        od.Objects[0x1018].ObjectType.Should().Be(CanOpenObjectType.Record);
        od.Objects[0x1800].ObjectType.Should().Be(CanOpenObjectType.Record);
        od.Objects[0x1A00].ObjectType.Should().Be(CanOpenObjectType.Record);
        od.Objects[0x1017].ObjectType.Should().Be(CanOpenObjectType.Var);
        read.Diagnostics.Should().Contain(d => d.Code == ParseDiagnosticCodes.XddLegacyAttribute &&
            d.Path.EndsWith("CANopenFDDataObject[1000]/objectType") && d.RawValue == "07" && d.CoercedTo == "8");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(input, Strict));
    }

    [Theory]
    [InlineData("actualBitrates", "bitratesIndexActual")]
    [InlineData("networkID", "netNumber")]
    [InlineData("networkName", "netName")]
    [InlineData("networkRefd", "netRefd")]
    public void Commissioning_AliasesAreScopedAndNeverOverrideCurrentAttributes(string current, string old)
    {
        var source = Probe.Replace("networkName=", "networkRefd=\"link\" networkName=");
        var xml = source.Replace(current + "=", old + "=");
        var read = CanOpenFile.Xdc.ReadStringWithDiagnostics(xml);
        var c = read.Model.DeviceCommissioning;
        c.FdBitrateIndex.Should().Be(21);
        c.NetNumber.Should().Be(1);
        c.NetworkName.Should().Be("Lab");
        c.NetRefd.Should().Be("link");
        read.Diagnostics.Should().ContainSingle(d => d.Path.EndsWith("/" + old));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xml, Strict)).Code
            .Should().Be(ParseDiagnosticCodes.XddLegacyAttribute);
        var conflict = source.Replace(current + "=", old + "=\"1\" " + current + "=");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(conflict)).Message.Should().Contain("ambiguous");
    }

    [Theory]
    [InlineData("clockValActual")]
    [InlineData("bitratesIndexActualInfo")]
    public void Commissioning_ExtraLegacyFieldsAreDiagnosedEvenInIsolation(string field)
    {
        var xml = Probe.Replace("actualBitrates=", $"{field}=\"40\" actualBitrates=");
        CanOpenFile.Xdc.ReadStringWithDiagnostics(xml).Diagnostics.Should().ContainSingle(d => d.Path.EndsWith("/" + field));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xml, Strict)).Code
            .Should().Be(ParseDiagnosticCodes.XddLegacyAttribute);
    }

    [Theory]
    [InlineData("Counter")]
    [InlineData("<label lang='en'>Counter</label><label lang='de'>Zähler</label>")]
    public void UpdateString_ChangesOnlyTheDisplayedDeviceName(string content)
    {
        var input = Description.Replace("<deviceName>Counter</deviceName>", $"<deviceName>{content}</deviceName>");
        var model = CanOpenFile.Xdd.ReadString(input);
        model.DeviceInfo.ProductName = "Probe";
        var expected = Description.Replace("<deviceName>Counter</deviceName>", $"<deviceName>{content.Replace("Counter", "Probe")}</deviceName>");
        CanOpenFile.Xdd.UpdateString(input, model).Should().Be(expected);
    }

    [Fact]
    public void UpdateString_UsesNormalizedKeysAndPreservesLegacySpellingAndAttributeOrder()
    {
        var input = Probe.Replace("baseClock=", "clockVal=")
            .Replace("bitratesIndex=\"31\" clockVal=\"40\"", "clockVal='040' bitratesIndex='3' bitratesIndexInfo='old'")
            .Replace("CANopenFDGeneralProperties", "CANopenFDGeneralFeatures")
            .Replace("networkName=", "netName=").Replace("actualBitrates=", "bitratesIndexActual=");
        var model = CanOpenFile.Xdc.ReadString(input);
        CanOpenFile.Xdc.UpdateString(input, model).Should().Be(input);
        var rates = model.DeviceInfo.Fd!.Bitrates;
        rates[3] = rates[3] with { Info = "new" };
        model.DeviceInfo.Granularity = 8;
        model.DeviceCommissioning.FdBitrateIndex = 22;
        model.DeviceCommissioning.NetworkName = "Test";
        CanOpenFile.Xdc.UpdateString(input, model).Should().Be(input
            .Replace("bitratesIndexInfo='old'", "bitratesIndexInfo='new'")
            .Replace("granularity=\"0\"", "granularity=\"8\"")
            .Replace("bitratesIndexActual=\"21\"", "bitratesIndexActual=\"22\"")
            .Replace("netName=\"Lab\"", "netName=\"Test\""));
    }

    [Fact]
    public void Read_OldBitrateFieldsSurviveAWriteUnderCurrentNames()
    {
        var input = Probe.Replace("baseClock=", "clockVal=").Replace("bitratesIndex=\"31\"", "bitratesIndex=\"3\"")
            .Replace("actualBitrates=", "clockValActual=\"40\" bitratesIndexActualInfo=\"Example\" bitratesIndexActual=")
            .Replace("CANopenFDGeneralProperties", "CANopenFDGeneralFeatures");
        var read = CanOpenFile.Xdc.ReadStringWithDiagnostics(input);
        var fd = read.Model.DeviceInfo.Fd!;
        fd.Bitrates.Last().Should().Be(new CanOpenFdBitrate("03", 40));
        read.Diagnostics.Should().Contain(d => d.Path.EndsWith("/clockValActual"));
        var xml = CanOpenFile.Xdc.WriteToString(read.Model);
        xml.Should().Contain("baseClock=\"40\"").And.Contain("actualBitrates=\"21\"")
            .And.Contain("CANopenFDGeneralProperties").And.Contain("clockValActual=\"40\"")
            .And.NotContain(" clockVal=").And.NotContain(" bitratesIndexActual=");
        CanOpenFile.Xdc.ReadString(xml).DeviceInfo.Fd!.Bitrates.Should().Equal(fd.Bitrates);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input, Strict));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input.Replace("clockVal=", "baseClock=\"80\" clockVal=")));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input.Replace("clockVal=\"40\"", "clockVal=\"256\"")));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input.Replace("bitratesIndex=\"3\"", "bitratesIndex=\"Z\"")));
    }

    [Theory]
    [InlineData("0", 0u)]
    [InlineData("F", 15u)]
    [InlineData("0000001", 1u)]
    public void Read_OddFlagsReportTheSourceAndStrictCode(string flags, uint expected)
    {
        var xml = Description.Replace("name=\"Interval\"", $"name=\"Interval\" objFlags=\"{flags}\"");
        var read = CanOpenFile.Xdd.ReadStringWithDiagnostics(xml);
        read.Model.ObjectDictionary.Objects[0x1017].ObjFlags.Should().Be(expected);
        var issue = read.Diagnostics.Should().ContainSingle().Which;
        issue.Code.Should().Be(ParseDiagnosticCodes.XddObjFlagsOddHexLength);
        issue.RawValue.Should().Be(flags);
        issue.CoercedTo.Should().Be("0" + flags);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml, Strict)).Code.Should().Be(issue.Code);
    }

    [Theory]
    [InlineData("objFlags=\"Z\"")]
    [InlineData("objFlags=\"000000000\"")]
    [InlineData("objFlags=\"\"")]
    public void Read_InvalidFlagsAreStillErrors(string text)
        => Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(
            Description.Replace("name=\"Interval\"", "name=\"Interval\" " + text)));

    [Fact]
    public void Read_NodeRelativeDefaultsArePreservedUntilANodeIsSupplied()
    {
        var input = Probe.Replace("actualValue=\"0x187\"", "defaultValue=\"$NODEID+0x180\"")
            .Replace("index=\"2000\" name=\"Counter\" objectType=\"7\" dataType=\"1B\"", "index=\"2000\" name=\"Counter\" objectType=\"7\" dataType=\"07\"")
            .Replace("name=\"Ticks\" dataType=\"1B\"", "name=\"Ticks\" dataType=\"07\" defaultValue=\"$NODEID+0xFFFFFF80\"");
        var read = CanOpenFile.Xdc.ReadStringWithDiagnostics(input);
        var od = read.Model.ObjectDictionary;
        od.GetParameterValue(0x1800, 1).Should().Be("$NODEID+0x180");
        od.GetParameterValue<uint>(0x1800, 1, nodeId: 7).Should().Be(0x187);
        od.GetParameterValue<uint>(0x2000, nodeId: 127).Should().Be(uint.MaxValue);
        od.GetParameterValue<ushort>(0x1017, nodeId: 7).Should().Be(250);
        od.GetParameterValue<uint>(0x1018, 1, nodeId: 7).Should().Be(0x1234ABCD);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input, Strict));
        foreach (var invalid in new[] { "$NODEID+0x", "$NODEID+0x000000001", "$NODEID+0xFFFFFF81", "$NODEID+0xGG", "$NODEID+1" })
            Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input.Replace("$NODEID+0x180", invalid)));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(input.Replace("defaultValue=\"$NODEID+0x180\"", "actualValue=\"$NODEID+0x180\"")));
    }

    [Fact]
    public void Read_AmbiguousOrUncountedGroupsAreRejected()
    {
        var input = Description.Replace("CANopenFDGeneralProperties", "CANopenFDGeneralFeatures");
        var both = input.Replace("</NetworkManagement>", "<CANopenFDGeneralProperties granularity=\"1\"/></NetworkManagement>");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(both));
        var doc = XDocument.Parse(input);
        var group = doc.Descendants(Ns + "CANopenFDDataObject").Single(e => (string?)e.Attribute("index") == "1000");
        group.SetAttributeValue("objectType", "7");
        var count = group.Elements().First();
        count.SetAttributeValue("dataType", "06");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString()));
        count.Remove();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString()));
    }

    [Fact]
    public void Read_HeterogeneousRecordsAndHomogeneousArraysStayDistinct()
    {
        var doc = XDocument.Parse(Description.Replace("baseClock=", "clockVal="));
        var group = doc.Descendants(Ns + "CANopenFDDataObject").Single(e => (string?)e.Attribute("index") == "1018");
        group.SetAttributeValue("objectType", "07");
        group.SetAttributeValue("dataType", "07");
        group.SetAttributeValue("index", "1020");
        var recovered = CanOpenFile.Xdd.ReadString(doc.ToString());
        recovered.ObjectDictionary.Objects[0x1020].ObjectType.Should().Be(CanOpenObjectType.Array);
        CanOpenFile.Xdd.ReadString(CanOpenFile.Xdd.WriteToString(recovered))
            .ObjectDictionary.Objects[0x1020].ObjectType.Should().Be(CanOpenObjectType.Array);
        group.SetAttributeValue("index", "2020");
        var member = group.Elements().Last();
        var structure = new XElement(member);
        group.SetAttributeValue("dataType", "05");
        member.SetAttributeValue("dataType", "05");
        member.SetAttributeValue("defaultValue", "1");
        structure.SetAttributeValue("subIndex", "FF");
        group.Add(structure);
        CanOpenFile.Xdd.ReadString(doc.ToString()).ObjectDictionary.Objects[0x2020].ObjectType.Should().Be(CanOpenObjectType.Array);
        member.SetAttributeValue("dataType", "07");
        CanOpenFile.Xdd.ReadString(doc.ToString()).ObjectDictionary.Objects[0x2020].ObjectType.Should().Be(CanOpenObjectType.Record);
    }
}
