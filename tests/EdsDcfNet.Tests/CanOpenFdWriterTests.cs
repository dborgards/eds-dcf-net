namespace EdsDcfNet.Tests;

using System.Text;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using static CanOpenFdReaderTests;

public class CanOpenFdWriterTests
{
    [Theory]
    [InlineData("<!--note-->Counter", "<!--note-->")]
    [InlineData("Coun<!--note-->ter", "<!--note-->")]
    [InlineData("Counter<?note x?>", "<?note x?>")]
    [InlineData("<label lang='en'>Counter<!--note--></label>", "<!--note-->")]
    public void DeviceName_KeepsAnnotationsOutsideTheText(string content, string note)
    {
        // Indentation around a comment inside deviceName must not leak into the product name (#890).
        var xdd = Description.Replace("<deviceName>Counter</deviceName>", $"<deviceName>{content}</deviceName>");
        var eds = CanOpenFile.Xdd.ReadString(xdd);
        CanOpenFile.Xdd.UpdateString(xdd, eds).Should().Be(xdd);
        foreach (var name in new[] { "Counter", "Encoder" })
        {
            eds.DeviceInfo.ProductName = name;
            var edited = CanOpenFile.Xdd.UpdateString(xdd, eds);
            foreach (var xml in new[] { edited, CanOpenFile.Xdd.UpdateCompatibleString(xdd, eds),
                CanOpenFile.Xdd.WriteToString(eds), CanOpenFile.Xdd.WriteToString(eds, CanOpenWriteOptions.Validated),
                CanOpenFile.Xdd.ExportCanonicalString(edited, "1234ABCD_Device.xdd").Xml })
            {
                xml.Should().Contain(note);
                CanOpenFile.Xdd.ReadString(xml).DeviceInfo.ProductName.Should().Be(name);
            }
        }

        var xdc = Probe.Replace("<deviceName>Counter</deviceName>", $"<deviceName>{content}</deviceName>");
        var device = CanOpenFile.Xdc.ReadString(xdc);
        device.DeviceInfo.ProductName = "Encoder";
        foreach (var xml in new[] { CanOpenFile.Xdc.UpdateString(xdc, device), CanOpenFile.Xdc.WriteToString(device) })
        {
            xml.Should().Contain(note);
            CanOpenFile.Xdc.ReadString(xml).DeviceInfo.ProductName.Should().Be("Encoder");
        }
    }

    [Fact]
    public void TargetedRemoval_KeepsExtensionsWithTheSameLocalNameAndId()
    {
        const string vendorObject = "<v:CANopenFDDataObject xmlns:v=\"urn:lab\" uniqueID=\"2001\"/>";
        const string vendorElement = "<v:CANopenFDDataElement xmlns:v=\"urn:lab\" uniqueID=\"1\"/>";
        var input = Probe.Replace("</CANopenFDObjectList>", vendorObject + "</CANopenFDObjectList>")
            .Replace("defaultValue=\"0x1234ABCD\"/>", "defaultValue=\"0x1234ABCD\"/>" + vendorElement);
        var device = CanOpenFile.Xdc.ReadString(input);
        device.ObjectDictionary.Objects.Remove(0x2001);
        device.ObjectDictionary.Objects[0x1018].SubObjects.Remove(1);
        var output = CanOpenFile.Xdc.UpdateString(input, device);
        output.Should().Contain(vendorObject).And.Contain(vendorElement);
        var saved = CanOpenFile.Xdc.ReadString(output).ObjectDictionary;
        saved.Objects.Should().NotContainKey(0x2001);
        saved.Objects[0x1018].SubObjects.Should().NotContainKey(1);
    }

    [Fact]
    public void TargetedUpdate_DoesNotParseForeignObjectAndElementIndices()
    {
        const string vendorObject = "<v:CANopenFDDataObject xmlns:v=\"urn:lab\" index=\"vendor-id\"/>";
        const string vendorElement = "<v:CANopenFDDataElement xmlns:v=\"urn:lab\" subIndex=\"vendor-slot\"/>";
        var input = Probe.Replace("<CANopenFDObjectList>", "<CANopenFDObjectList>" + vendorObject)
            .Replace("actualValue=\"250\"/>", "actualValue=\"250\"/>" + vendorElement);
        var device = CanOpenFile.Xdc.ReadString(input);
        device.ObjectDictionary.Objects[0x1017].ParameterValue = "500";
        var output = CanOpenFile.Xdc.UpdateString(input, device);
        output.Should().Contain(vendorObject).And.Contain(vendorElement);
        CanOpenFile.Xdc.ReadString(output).ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("500");
    }

    [Fact]
    public void TargetedUpdate_InsertsIdentityAfterForeignChildren()
    {
        var input = Probe.Replace("<DeviceIdentity>", "<DeviceIdentity><v:key xmlns:v=\"urn:lab\"/>")
            .Replace("</ISO15745ProfileContainer>", "<v:ISO15745Profile xmlns:v=\"urn:lab\"/></ISO15745ProfileContainer>");
        var device = CanOpenFile.Xdc.ReadString(input);
        device.DeviceInfo.ProductNumber = 22;
        var output = CanOpenFile.Xdc.UpdateString(input, device);
        output.Should().Contain("v:ISO15745Profile").And.Contain("v:key");
        CanOpenFile.Xdc.ReadString(output).DeviceInfo.ProductNumber.Should().Be(22);
    }

    [Fact]
    public void FullWrite_KeepsMixedContentAndVendorContainers()
    {
        var input = Probe.Replace("<ApplicationLayers>", """
            <ApplicationLayers xmlns:v="urn:lab">
              <v:extension/>
              <dummyUsage v:key="dummy"/>
              <networkVariableChannels v:key="channels"/>
              <extra>before<v:note/>after</extra>
              <extra><![CDATA[ data ]]><v:note/></extra>
              <extra xml:space="preserve">  <v:note/>  </extra>
            """).Replace("<deviceName>Counter</deviceName>", "<vendorInfo><label lang=\"en\">Lab</label></vendorInfo>");
        var device = CanOpenFile.Xdc.ReadString(input);
        device.DeviceInfo.VendorName = "";
        device.DeviceInfo.Fd!.Bitrates[0] = new("21", 80);
        device.ObjectDictionary.Objects[0x2001].FdAccess = new(UsdoAccess.WriteOnly, ProcessDataAccess.Transmit, ProcessDataAccess.Transmit);
        device.ObjectDictionary.Objects[0x2000].FdAccess = null;
        var output = CanOpenFile.Xdc.WriteToString(device);
        output.Should().Contain("v:key=\"dummy\"").And.Contain("v:key=\"channels\"")
            .And.Contain("before<v:note").And.Contain("<![CDATA[ data ]]>").And.Contain("xml:space=\"preserve\">  ");
        var copy = CanOpenFile.Xdc.ReadString(output);
        copy.DeviceInfo.Fd!.Bitrates[0].BaseClock.Should().Be(80);
        copy.DeviceInfo.VendorName.Should().BeEmpty();
        copy.ObjectDictionary.Objects[0x2001].FdAccess!.Srdo.Should().Be(ProcessDataAccess.Transmit);
    }

    [Fact]
    public void ExtensionChildren_SurviveClearingListsAndADeviceName()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe.Replace("<ApplicationLayers>", """
            <ApplicationLayers xmlns:v="urn:lab">
              <v:initial/><dummyUsage><v:dummy/></dummyUsage>
              <networkVariableChannels><v:channel/></networkVariableChannels>
            """));
        device.DeviceInfo.ProductName = "";
        device.DeviceInfo.VendorName = "Vendor";
        device.ObjectDictionary.Objects[0x2001].DataType = 0x123;
        device.ObjectDictionary.Objects[0x2001].ObjectType = CanOpenObjectType.DefType;
        var output = CanOpenFile.Xdc.WriteToString(device);
        output.Should().Contain("v:dummy").And.Contain("v:channel").And.Contain("dataType=\"0123\"");
        CanOpenFile.Xdc.ReadString(output).DeviceInfo.ProductName.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void IndependentMasterFlags_AreWritten(bool startup, bool manager, bool lss)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceInfo.SimpleBootUpMaster = startup;
        device.DeviceInfo.ConfigurationManager = manager;
        device.DeviceInfo.LayerSettingServiceMaster = lss;
        var xml = CanOpenFile.Xdc.WriteToString(device);
        var copy = CanOpenFile.Xdc.ReadString(xml);
        copy.DeviceInfo.SimpleBootUpMaster.Should().Be(startup);
        copy.DeviceInfo.ConfigurationManager.Should().Be(manager);
        copy.DeviceInfo.LayerSettingServiceMaster.Should().Be(lss);
        CanOpenFile.Xdc.WriteToString(copy).Should().Contain("CANopenFDMasterFeatures");
    }

    [Fact]
    public void InvalidProperties_FailIndependently()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var scalar = model.ObjectDictionary.Objects[0x2001];
        void Reject() => Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(model));
        scalar.Denotation = "Runtime";
        Reject();
        scalar.Denotation = null;
        scalar.ParamRefd = "P";
        Reject();
        scalar.ParamRefd = null;
        scalar.FdAccess = new((UsdoAccess)99, null);
        Reject();
        scalar.FdAccess = new(null, (ProcessDataAccess)99);
        Reject();
        scalar.FdAccess = null;
        scalar.DataType = null;
        Reject();
        scalar.DataType = 6;
        model.FileInfo.FileName = null!;
        Reject();
    }

    [Fact]
    public void EditedDictionaryAndFeatures_AreProjectedOntoTemplate()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var od = device.ObjectDictionary;
        od.Objects.Remove(0x2001);
        od.Objects[0x1032].SubObjects.Remove(1);
        od.Objects[0x2000].FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Both, ProcessDataAccess.Receive);
        od.Objects[0x2000].ObjFlags = 3;
        od.Objects[0x1001].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Receive, ProcessDataAccess.Both);
        od.DummyUsage[5] = true;
        device.DeviceInfo.VendorName = "Test";
        device.DeviceInfo.FlyingMaster = true;
        device.DeviceCommissioning = new();
        var xml = CanOpenFile.Xdc.WriteToString(device);
        xml.Should().NotContain("deviceCommissioning");
        var copy = CanOpenFile.Xdc.ReadString(xml);
        copy.DeviceInfo.FlyingMaster.Should().BeTrue();
        copy.DeviceInfo.VendorName.Should().Be("Test");
        copy.ObjectDictionary.Objects.Should().NotContainKey(0x2001);
        copy.ObjectDictionary.Objects[0x1032].SubObjects.Should().ContainSingle();
        copy.ObjectDictionary.Objects[0x2000].ObjFlags.Should().Be(3);
        copy.ObjectDictionary.DummyUsage[5] = false;
        CanOpenFile.Xdc.UpdateString(xml, copy).Should().Contain("Dummy0005=0");
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(xml.Replace("lang=\"en\"", "")));
    }

    [Fact]
    public void Writer_RejectsLossyAndMalformedOutput()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.UpdateString(Description, new ElectronicDataSheet()));
        eds.ObjectDictionary.Objects[0x1017].ParameterValue = "7";
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(eds));
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.FdBitrateIndex = null;
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(device));
        device.DeviceInfo.Fd!.Bitrates[0] = new("A", 40);
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(device));
        device.ObjectDictionary.Objects[0x1017].SubObjects[1] = new();
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(device));
        device.ObjectDictionary.Objects[0x1000].SubObjects.Clear();
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(device));
        device.FileInfo.CreationDate = "";
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(device));
    }

    [Fact]
    public void Inserts_AreVerifiedAfterFragmentNamespaceAndIndentationChanges()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceInfo.ProductNumber = 37;
        device.DeviceInfo.Fd!.Bitrates.Add(new("FE", 40));
        var od = device.ObjectDictionary;
        od.DummyUsage[2] = true;
        od.Objects[0x2002] = new() { Index = 0x2002, ParameterName = "Added", DataType = 5, FdAccess = new(UsdoAccess.ReadOnly, null) };
        od.Objects[0x1018].SubObjects[2] = new() { SubIndex = 2, ParameterName = "Product", DataType = 7 };
        var xml = CanOpenFile.Xdc.UpdateString(Probe, device);
        xml.Should().Contain("<!-- Synthetic parser fixture.");
        var copy = CanOpenFile.Xdc.ReadString(xml);
        copy.DeviceInfo.ProductNumber.Should().Be(37);
        copy.DeviceInfo.Fd!.Bitrates.Should().HaveCount(5);
        copy.ObjectDictionary.DummyUsage[2].Should().BeTrue();
        copy.ObjectDictionary.Objects[0x1018].SubObjects.Should().ContainKey(2);
        copy.ObjectDictionary.Objects.Should().ContainKey(0x2002);
    }

    [Fact]
    public void StructureAndCommissioning_RoundTripWithoutConvertingToIni()
    {
        var device = CanOpenFile.Xdc.ReadString(WithStructure);
        var saved = CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(device));
        saved.ObjectDictionary.Objects[0x1017].SubObjects[255].DefaultValue.Should().Be("17");
        device.ObjectDictionary.DummyUsage[16] = true;
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(device));

        var configured = CanOpenFile.Xdc.ReadString(Description);
        configured.FileInfo.FileName = "Probe.xdc";
        configured.DeviceCommissioning = new() { NodeId = 7, FdBitrateIndex = 21, NetNumber = 1 };
        CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(configured)).DeviceCommissioning.NodeId.Should().Be(7);
    }

    [Fact]
    public void FullAndTargetedWrites_PreserveVendorContentAndUnrelatedValues()
    {
        var input = Probe.Replace("name=\"Status\"", "name=\"Status\" xmlns:v=\"urn:test\" v:tag=\"ä\"");
        var model = CanOpenFile.Xdc.ReadString(input);
        CanOpenFile.Xdc.UpdateString(input, model).Should().Be(input);
        model.ObjectDictionary.Objects[0x1017].ParameterValue = "500";
        var update = CanOpenFile.Xdc.UpdateString(input, model);
        update.Should().Be(input.Replace("actualValue=\"250\"", "actualValue=\"500\""));
        foreach (var xml in new[] { update, CanOpenFile.Xdc.WriteToString(model) })
        {
            xml.Should().Contain("v:tag=\"ä\"").And.NotContain("CANopenObjectList").And.NotContain("baudRate");
            var copy = CanOpenFile.Xdc.ReadString(xml);
            copy.ObjectDictionary.Objects.Should().BeEquivalentTo(model.ObjectDictionary.Objects);
            copy.DeviceInfo.Fd!.Bitrates.Should().Equal(model.DeviceInfo.Fd!.Bitrates);
            copy.DeviceCommissioning.NetNumber.Should().Be(1);
            copy.DeviceCommissioning.FdBitrateIndex.Should().Be(21);
        }
    }

    [Fact]
    public void WriteWithoutTemplate_GeneratesQualifiedDeviceAndNetwork()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var rates = eds.DeviceInfo.Fd!.Bitrates;
        eds.DeviceInfo.Fd = new();
        eds.DeviceInfo.Fd.Bitrates.AddRange(rates);
        var xml = CanOpenFile.Xdd.WriteToString(eds);
        XDocument.Parse(xml).Descendants().Should().OnlyContain(x => x.Name.NamespaceName == "http://www.canopenfd.org/xml/1.0");
        CanOpenFile.Xdd.ReadString(xml).ObjectDictionary.Objects.Should().HaveCount(10);
        using var output = new MemoryStream();
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteStream(eds, output, new() { Encoding = Encoding.Unicode }));
        eds.FileInfo.FileName = "1234_Probe.xdd";
        Assert.Throws<XddWriteException>(() => CanOpenFile.Xdd.WriteToString(eds));
    }

    [Fact]
    public void IndependentNetworkMetadata_ChangesOnlyWithTheSharedField()
    {
        var doc = XDocument.Parse(Probe);
        var network = doc.Descendants().Last(e => e.Name.LocalName == "ProfileBody");
        network.SetAttributeValue("fileCreator", "Network");
        network.SetAttributeValue("fileModifiedBy", "Tool");
        var source = doc.ToString();
        var model = CanOpenFile.Xdc.ReadString(source);
        model.DeviceInfo.ProductNumber = 37;
        foreach (var xml in new[] { CanOpenFile.Xdc.WriteToString(model), CanOpenFile.Xdc.UpdateString(source, model) })
            xml.Should().Contain("fileCreator=\"Network\"").And.Contain("fileModifiedBy=\"Tool\"");

        model.FileInfo.CreatedBy = "Replacement";
        var edited = XDocument.Parse(CanOpenFile.Xdc.UpdateString(source, model));
        edited.Descendants().Where(e => e.Name.LocalName == "ProfileBody")
            .Should().OnlyContain(e => (string?)e.Attribute("fileCreator") == "Replacement");
    }

    [Fact]
    public void RetainedChildren_KeepExtensionsWhenMetadataIsCleared()
    {
        var xml = Probe.Replace("fileCreator=", "fileModifiedBy=\"Test\" fileCreator=")
            .Replace("bitratesIndex=\"21\" baseClock=\"40\"", "bitratesIndex=\"fe\" baseClock=\"040\" xmlns:v=\"urn:test\" v:note=\"keep\"")
            .Replace("</ApplicationLayers>", """
                <networkVariableChannels>
                  <networkVariableChannel startIndex="A000" endIndex="A007" maxNumber="8" dataType="05" addressOffset="00" xmlns:v="urn:test" v:key="first"/>
                  <networkVariableChannel startIndex="A008" endIndex="A00F" maxNumber="8" dataType="05" addressOffset="08"/>
                </networkVariableChannels></ApplicationLayers>
                """);
        var model = CanOpenFile.Xdc.ReadString(xml);
        model.FileInfo.ModifiedBy = "";
        var fd = model.DeviceInfo.Fd!;
        fd.Bitrates[0] = fd.Bitrates[0] with { Info = "vendor" };
        fd.Channels[1] = fd.Channels[1] with { MaxNumber = 6 };
        foreach (var output in new[] { CanOpenFile.Xdc.WriteToString(model), CanOpenFile.Xdc.UpdateString(xml, model) })
        {
            output.Should().Contain("v:note=\"keep\"").And.Contain("v:key=\"first\"").And.NotContain("fileModifiedBy");
            CanOpenFile.Xdc.ReadString(output).DeviceInfo.Fd!.Channels[1].MaxNumber.Should().Be(6);
        }
    }

    [Fact]
    public void MissingTransport_IsInsertedBeforeManagementAndUnsupportedChannelEditsFail()
    {
        var doc = XDocument.Parse(Probe);
        doc.Descendants().Single(e => e.Name.LocalName == "TransportLayers").Remove();
        var model = CanOpenFile.Xdc.ReadString(doc.ToString());
        model.DeviceInfo.Fd!.Bitrates.Add(new("21", 40));
        var xml = CanOpenFile.Xdc.WriteToString(model);
        xml.IndexOf("<TransportLayers", StringComparison.Ordinal).Should()
            .BeLessThan(xml.IndexOf("<NetworkManagement", StringComparison.Ordinal));
        model.DeviceInfo.Fd.Channels.Add(new(7, 0xA000, 0xA001, 2, 0, null, new(null, null, Unit: "ms")));
        Assert.Throws<XdcWriteException>(() => CanOpenFile.Xdc.WriteToString(model));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(Probe.Replace("</ApplicationLayers>",
            "<networkVariableChannels/><networkVariableChannels/></ApplicationLayers>")));
    }

    [Fact]
    public void UpdateDescription_PreservesNamespacedExtension()
    {
        var input = Description.Replace("</DeviceFunction>", "<vendor xmlns=\"urn:test\" /></DeviceFunction>");
        var eds = CanOpenFile.Xdd.ReadString(input);
        eds.ObjectDictionary.Objects[0x1017].DefaultValue = "13";
        var output = CanOpenFile.Xdd.UpdateString(input, eds);
        output.Should().Contain("urn:test");
        CanOpenFile.Xdd.ReadString(output).ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("13");
    }
}
