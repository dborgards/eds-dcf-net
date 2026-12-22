namespace EdsDcfNet.Tests.Integration;

using System.Xml.Linq;
using EdsDcfNet.Diagnostics;
using EdsDcfNet.Models;

public class WriteDiagnosticTests
{
    private static string Load(string name)
        => File.ReadAllText(Path.Combine("Fixtures", "RoundTrip", name));

    [Fact]
    public void EdsToXdd_ReportsWholeModuleToolVendorSectionAndSpecificKeys()
    {
        var model = CanOpenFile.Eds.ReadString(Load("lf.eds") +
            "\n[SupportedModules]\nNrOfEntries=1\n[M1ModuleInfo]\nProductName=Valve\n" +
            "[M1FixedObjects]\nNrOfEntries=1\n1=0x6000\n[M1Fixed6000]\nParameterName=In\nObjectType=7\nDataType=5\n" +
            "[Tools]\nItems=1\n[Tool1]\nName=Setup\nCommand=setup.exe\n[VendorExtras]\nLevel=3\n");
        model.DeviceInfo.RemainingEntries["VendorKey"] = "value";
        model.FileInfo.Description = "note";
        model.FileInfo.FileRevision = 3;
        model.DeviceInfo.CompactPdo = 5;
        model.DeviceInfo.CANopenSafetySupported = true;
        model.DynamicChannels = new DynamicChannels();
        model.SectionRemainingEntries["DummyUsage"] = new OrderedStringDictionary { ["Other"] = "1" };
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.ObjectLinks.Add(0x1000);
        obj.SrdoMapping = false;
        obj.InvertedSrad = "1";
        obj.UploadFile = "read.bin";
        obj.DownloadFile = "write.bin";
        obj.ParamRefd = "ref";
        var before = CanOpenFile.Xdd.WriteToString(model);

        var losses = CanOpenFile.Xdd.GetWriteDiagnostics(model);

        losses.Select(d => d.Path).Should().Contain(new[]
        {
            "SupportedModules[0]", "Tools[0]", "AdditionalSections[VendorExtras]",
            "DeviceInfo.RemainingEntries[VendorKey]", "SectionRemainingEntries[DummyUsage][Other]",
            "FileInfo.Description", "FileInfo.FileRevision", "DeviceInfo.CompactPdo",
            "DeviceInfo.CANopenSafetySupported", "ObjectDictionary.Objects[0x2000].ObjectLinks",
            "ObjectDictionary.Objects[0x2000].SrdoMapping", "ObjectDictionary.Objects[0x2000].UploadFile"
        });
        losses.Should().Contain(d => d.Kind == WriteDiagnosticKind.Reduced &&
            d.Path == "ObjectDictionary.Objects[0x2000].AccessType");
        losses.Should().OnlyContain(d => d.Message.Length > 0);
        CanOpenFile.Xdd.WriteToString(model).Should().Be(before);
        CanOpenFile.Eds.GetWriteDiagnostics(model).Should().BeEmpty();
    }

    [Fact]
    public void XddToEds_ReportsUnmappedDataAndKeepsScalarMirrors()
    {
        var xml = Load("lf.xdd")
            .Replace("</co:vendorName>", "</co:vendorName><co:vendorText><label lang='de'>Gerät</label></co:vendorText>")
            .Replace("</co:orderNumber>", "</co:orderNumber><co:orderNumber>Other</co:orderNumber>")
            .Replace("</co:version>", "</co:version><co:version versionType='HW'>B</co:version>")
            .Replace("<co:DeviceManager />", "<co:DeviceManager custom='true'/>")
            .Replace("</co:DeviceFunction>", "</co:DeviceFunction><ApplicationProcess><parameterList/></ApplicationProcess>")
            .Replace("index=\"2000\"", "index=\"2000\" customAttr='7'")
            .Replace("<supportedBaudRate value=\"125 Kbps\" />",
                "<supportedBaudRate value='100 Kbps'/><supportedBaudRate value='auto-baudRate'/>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        var obj = model.ObjectDictionary.Objects[0x2000];
        obj.PdoMappingMode = PdoMappingMode.Tpdo;
        obj.UniqueIdRef = "P1";

        var losses = CanOpenFile.Eds.GetWriteDiagnostics(model);

        var paths = losses.Select(d => d.Path);
        paths.Should().Contain(new[]
        {
            "ApplicationProcess", "DeviceInfo.Versions[1]", "DeviceInfo.OrderNumbers[1]",
            "DeviceInfo.SupportedBaudRates.BaudRate100", "DeviceInfo.SupportedBaudRates.AutoBaudRate",
            "DeviceIdentity/vendorText", "DeviceProfileBody/DeviceManager", "ObjectDictionary.Objects[0x2000]/@customAttr",
            "ObjectDictionary.Objects[0x2000].UniqueIdRef", "ObjectDictionary.Objects[0x2000].PdoMappingMode"
        });
        paths.Should().NotContain("DeviceInfo.Versions[0]").And.NotContain("DeviceInfo.OrderNumbers[0]");
        var written = CanOpenFile.Eds.WriteToString(model);
        written.Should().Contain("RevisionNumber=0x10002").And.Contain("OrderCode=SVC-100");
        written.Should().NotContain("vendorText").And.NotContain("BaudRate_100=");
    }

    [Fact]
    public void SharedXmlValues_ProduceNoDiagnostic()
    {
        var model = CanOpenFile.Xdd.ReadString(Load("lf.xdd"));
        CanOpenFile.Eds.GetWriteDiagnostics(model).Should().BeEmpty();
        CanOpenFile.Xdd.GetWriteDiagnostics(model).Should().BeEmpty();
        CanOpenFile.Xdc.GetWriteDiagnostics(new DeviceConfigurationFile()).Should().BeEmpty();
    }

    [Fact]
    public void DcfAndXdc_InspectOnlyDataLostInTheRequestedDirection()
    {
        var model = CanOpenFile.Dcf.ReadString(Load("lf.dcf"));
        model.ConnectedModules.Add(1);
        model.FileInfo.LastEds = "original.eds";
        model.DeviceCommissioning.NetRefd = "net";
        model.DeviceCommissioning.NodeRefd = "ref";
        model.DeviceCommissioning.LssSerialNumber = 0;
        var losses = CanOpenFile.Xdc.GetWriteDiagnostics(model);
        losses.Select(d => d.Path).Should().Contain(new[]
        {
            "ConnectedModules", "FileInfo.LastEds", "DeviceCommissioning.NodeRefd",
            "DeviceCommissioning.NetRefd", "DeviceCommissioning.LssSerialNumber"
        });

        var xml = CanOpenFile.Xdc.ReadString(Load("crlf.xdc"));
        xml.ApplicationProcess = new ApplicationProcess();
        xml.DeviceInfo.SelfStartingDevice = true;
        xml.DeviceInfo.SdoRequestingDevice = true;
        xml.DeviceInfo.SdoManager = true;
        xml.DeviceInfo.FlyingMaster = true;
        xml.DeviceInfo.LayerSettingServiceMaster = true;
        xml.DeviceInfo.ConfigurationManager = true;
        xml.FileInfo.FileVersionText = "vendor";
        CanOpenFile.Dcf.GetWriteDiagnostics(xml).Select(d => d.Path).Should()
            .Contain("ApplicationProcess").And.Contain("DeviceInfo.SdoManager").And.Contain("FileInfo.FileVersionText");
    }

    [Fact]
    public void RetainedXmlAndNestedFields_KeepTheirLocations()
    {
        var source = Load("lf.xdd")
            .Replace("<ProfileName></ProfileName>", "<ProfileName>Custom</ProfileName>")
            .Replace("<co:vendorName>", "<co:vendorName custom='1'>")
            .Replace("<co:DeviceManager />", "<co:DeviceManager><custom/></co:DeviceManager>")
            .Replace("<co:DeviceIdentity>", "<!--retained--><co:DeviceIdentity>")
            .Replace("<co:ISO15745ProfileContainer ", "<!--root--><co:ISO15745ProfileContainer ");
        var model = CanOpenFile.Xdd.ReadString(source);
        var sub = model.ObjectDictionary.Objects[0x1018].SubObjects[0];
        sub.XddPreservedAttributes = new List<XAttribute> { new(XNamespace.Xmlns + "v", "urn:v"), new("extra", "one") };
        sub.UniqueIdRef = "P2";
        var paths = CanOpenFile.Eds.GetWriteDiagnostics(model).Select(d => d.Path);
        paths.Should().Contain("DeviceProfile/ProfileHeader").And.Contain("RootComments").And.Contain("DeviceIdentity/vendorName/@custom")
            .And.Contain("DeviceProfileBody/comments-or-processing-instructions")
            .And.Contain("ObjectDictionary.Objects[0x1018].SubObjects[0x00]/@extra");
        paths.Should().NotContain(p => p.Contains("xmlns"));
    }

    [Theory]
    [InlineData("12", true, null)]
    [InlineData("12", false, WriteDiagnosticKind.Reduced)]
    [InlineData("012", true, WriteDiagnosticKind.Reduced)]
    [InlineData("other", true, WriteDiagnosticKind.Omitted)]
    [InlineData("13", true, WriteDiagnosticKind.Omitted)]
    public void NumericFirmwareMirror_ReportsOnlyUnrepresentedData(string text, bool readOnly, WriteDiagnosticKind? expected)
    {
        var model = new ElectronicDataSheet();
        model.DeviceInfo.RevisionNumber = 12;
        model.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware, Value = text, ReadOnly = readOnly });
        var diagnostics = CanOpenFile.Eds.GetWriteDiagnostics(model);
        (diagnostics.SingleOrDefault()?.Kind).Should().Be(expected);
        diagnostics.Count.Should().Be(expected.HasValue ? 1 : 0);
    }

    [Fact]
    public void AmbiguousFirmwareAndEditedOrderCode_AreReported()
    {
        var model = CanOpenFile.Xdd.ReadString(Load("lf.xdd"));
        model.DeviceInfo.Versions.Add(new DeviceVersion { Type = DeviceVersionType.Firmware, Value = "11" });
        var order = model.DeviceInfo.OrderNumbers[0];
        order.ReadOnly = false;
        var diagnostics = CanOpenFile.Eds.GetWriteDiagnostics(model);
        diagnostics.Count(d => d.Path.StartsWith("DeviceInfo.Versions", StringComparison.Ordinal)).Should().Be(2);
        diagnostics.Should().Contain(d => d.Kind == WriteDiagnosticKind.Reduced && d.Path == "DeviceInfo.OrderNumbers[0]");
        order.ReadOnly = true;
        order.Value += " ";
        CanOpenFile.Eds.GetWriteDiagnostics(model).Should().Contain(d => d.Kind == WriteDiagnosticKind.Reduced);
        model.DeviceInfo.OrderCode = "changed";
        CanOpenFile.Eds.GetWriteDiagnostics(model).Should().Contain(d =>
            d.Kind == WriteDiagnosticKind.Omitted && d.Path == "DeviceInfo.OrderNumbers[0]");
    }

    [Fact]
    public void XmlParameterRetainsDirectionalAccess_UnlessTheReferenceChanges()
    {
        var model = new ElectronicDataSheet { ApplicationProcess = new ApplicationProcess() };
        model.ApplicationProcess.ParameterList.Add(new ApParameter { UniqueId = "ref", Access = "readWriteInput" });
        var obj = new CanOpenObject { AccessType = AccessType.ReadWriteInput, UniqueIdRef = "ref" };
        model.ObjectDictionary.Objects[0x2000] = obj;
        CanOpenFile.Xdd.GetWriteDiagnostics(model).Should().BeEmpty();

        obj.UniqueIdRef = null;
        CanOpenFile.Xdd.GetWriteDiagnostics(model).Should().ContainSingle()
            .Which.Path.Should().Be("ObjectDictionary.Objects[0x2000].AccessType");
    }

    [Fact]
    public void XdcToDcf_ReportsActiveCommissioningAndFileMetadataOnly()
    {
        var source = Load("crlf.xdc")
            .Replace("actualBaudRate=\"250 Kbps\"", "actualBaudRate=\"auto-baudRate\"")
            .Replace("networkNumber=\"1\"", "networkNumber=\"4294967296\"")
            .Replace("Network_CANopen\" fileName=\"sample-node.dcf\"", "Network_CANopen\" fileName=\"network.xdc\"");
        var model = CanOpenFile.Xdc.ReadString(source);
        var paths = CanOpenFile.Dcf.GetWriteDiagnostics(model).Select(d => d.Path);
        paths.Should().BeEquivalentTo(new[]
        {
            "NetworkProfileBody/@fileName", "DeviceCommissioning/@actualBaudRate", "DeviceCommissioning/@networkNumber"
        });
        CanOpenFile.Xdc.WriteToString(model).Should().Contain("4294967296").And.Contain("auto-baudRate");

        model.DeviceCommissioning.NetNumber = uint.MaxValue;
        model.DeviceCommissioning.Baudrate = 100;
        model.FileInfo.FileName = "edited.dcf";
        CanOpenFile.Dcf.GetWriteDiagnostics(model).Should().BeEmpty();
        CanOpenFile.Dcf.WriteToString(model).Should().Contain("Baudrate=100").And.Contain("NetNumber=4294967295");
    }

    [Fact]
    public void XdcToDcf_NumericAndClearedValuesAreRepresentable()
    {
        var xml = Load("crlf.xdc").Replace("actualBaudRate=\"250 Kbps\"", "actualBaudRate=\"100 Kbps\"")
            .Replace("networkNumber=\"1\"", "networkNumber=\"+4294967295\"");
        var model = CanOpenFile.Xdc.ReadString(xml);
        CanOpenFile.Dcf.GetWriteDiagnostics(model).Should().BeEmpty();
        model.DeviceCommissioning.Baudrate = 0;
        CanOpenFile.Dcf.GetWriteDiagnostics(model).Should().BeEmpty();
        var empty = CanOpenFile.Xdc.ReadString(Load("crlf.xdc").Replace("actualBaudRate=\"250 Kbps\"", "actualBaudRate=\"\""));
        CanOpenFile.Dcf.GetWriteDiagnostics(empty).Should().BeEmpty();
    }

    [Fact]
    public void DcfWithoutRetainedXml_DoesNotReportItsNativeChannelOrCommissioning()
    {
        var model = CanOpenFile.Dcf.ReadString(Load("lf.dcf"));
        model.DynamicChannels = new DynamicChannels();
        model.DynamicChannels.Segments.Add(new DynamicChannelSegment
        {
            Type = 1, Range = "0x1600-0x160F", PPOffsetAddressDifference = 8, PPOffset = uint.MaxValue
        });
        CanOpenFile.Dcf.GetWriteDiagnostics(model).Should().BeEmpty();
        CanOpenFile.Xdc.GetWriteDiagnostics(model).Should().Contain(d =>
            d.Path == "DynamicChannels.Segments[0].PPOffsetAddressDifference");
    }

    [Fact]
    public void DynamicChannel_ReportsOnlyPropertiesWithoutAnEquivalent()
    {
        var xml = Load("lf.xdd").Replace("</ApplicationLayers>",
            "<dynamicChannels><dynamicChannel dataType='07' accessType='readOnly' startIndex='1600' endIndex='17FF' " +
            "maxNumber='3' addressOffset='0100000000' bitAlignment='0'/></dynamicChannels></ApplicationLayers>");
        var model = CanOpenFile.Xdd.ReadString(xml);
        var segment = model.DynamicChannels!.Segments.Single();
        CanOpenFile.Eds.GetWriteDiagnostics(model).Select(d => d.Path).Should().BeEquivalentTo(new[]
        {
            "DynamicChannels.Segments[0].BitAlignment", "DynamicChannels.Segments[0].MaxNumber",
            "DynamicChannels.Segments[0]/@addressOffset"
        });
        CanOpenFile.Xdd.GetWriteDiagnostics(model).Should().BeEmpty();
        segment.BitAlignment = null;
        segment.MaxNumber = 512;
        segment.PPOffset = 1;
        CanOpenFile.Eds.GetWriteDiagnostics(model).Should().BeEmpty();

        segment.PPOffsetAddressDifference = 0;
        segment.Dir = AccessType.ReadWriteInput;
        CanOpenFile.Xdd.GetWriteDiagnostics(model).Select(d => d.Path).Should().BeEquivalentTo(new[]
        {
            "DynamicChannels.Segments[0].PPOffsetAddressDifference", "DynamicChannels.Segments[0].Dir"
        });
        var shared = CanOpenFile.Xdd.ReadString(xml.Replace("0100000000", "0000000001")
            .Replace("maxNumber='3' ", "").Replace("bitAlignment='0'", ""));
        CanOpenFile.Eds.GetWriteDiagnostics(shared).Should().BeEmpty();
        shared.DynamicChannels!.Segments.Add(new DynamicChannelSegment { Dir = AccessType.ReadWrite });
        shared.DynamicChannels.Segments.Add(new DynamicChannelSegment { Dir = AccessType.Constant });
        CanOpenFile.Xdd.GetWriteDiagnostics(shared).Should().HaveCount(2);
    }

    [Fact]
    public void IniConversion_ReportsActiveFlagsVersionAndNonDefaultBaudPreference()
    {
        var xml = Load("lf.xdd").Replace("index=\"2000\"", "index=\"2000\" objFlags='0100000000'")
            .Replace("subIndex=\"01\"", "subIndex=\"01\" objFlags='0100000000'")
            .Replace("fileVersion=\"1\"", "fileVersion=\"vendor\"")
            .Replace("defaultValue=\"250 Kbps\"", "defaultValue=\"auto-baudRate\"");
        var model = CanOpenFile.Xdd.ReadString(xml);
        CanOpenFile.Eds.GetWriteDiagnostics(model).Select(d => d.Path).Should().BeEquivalentTo(new[]
        {
            "FileInfo.FileVersionText", "DeviceInfo.SupportedBaudRates/@defaultValue",
            "ObjectDictionary.Objects[0x2000]/@objFlags", "ObjectDictionary.Objects[0x1018].SubObjects[0x01]/@objFlags"
        });
        model.DeviceInfo.SupportedBaudRates.BaudRate10 = true;
        model.FileInfo.FileVersion = 2;
        model.ObjectDictionary.Objects[0x2000].ObjFlags = 3;
        model.ObjectDictionary.Objects[0x1018].SubObjects[1].ObjFlags = 1;
        CanOpenFile.Eds.GetWriteDiagnostics(model).Should().BeEmpty();
    }

    [Fact]
    public void NullArguments_UseFormatSpecificNames()
    {
        Action eds = () => CanOpenFile.Eds.GetWriteDiagnostics(null!);
        Action dcf = () => CanOpenFile.Dcf.GetWriteDiagnostics(null!);
        Action xdd = () => CanOpenFile.Xdd.GetWriteDiagnostics(null!);
        Action xdc = () => CanOpenFile.Xdc.GetWriteDiagnostics(null!);
        eds.Should().Throw<ArgumentNullException>().WithParameterName("eds");
        dcf.Should().Throw<ArgumentNullException>().WithParameterName("dcf");
        xdd.Should().Throw<ArgumentNullException>().WithParameterName("xdd");
        xdc.Should().Throw<ArgumentNullException>().WithParameterName("xdc");
    }
}
