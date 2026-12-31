namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Extensions;
using EdsDcfNet.Models;
using EdsDcfNet.Utilities;

public class CanOpenFdReaderTests
{
    internal static string Probe => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Probe.xdc"));

    internal static string Description
    {
        get
        {
            var doc = XDocument.Parse(Probe);
            doc.Descendants().Where(x => x.Name.LocalName == "deviceCommissioning").Remove();
            doc.Descendants().Attributes("actualValue").Remove();
            return doc.ToString().Replace("Probe.xdc", "1234ABCD_Probe.xdd");
        }
    }

    [Fact]
    public void FeaturesAndPermissions_KeepDirectionAndPresence()
    {
        var xml = Description.Replace("</ApplicationLayers>", "<dummyUsage><dummy entry=\"Dummy0005=1\"/></dummyUsage></ApplicationLayers>")
            .Replace("</NetworkManagement>", "<CANopenFDMasterFeatures masterStartUpCapable=\"true\" flyingMaster=\"true\" configurationManager=\"true\" layerSettingServiceMaster=\"true\"/></NetworkManagement>")
            .Replace("accessPDO=\"t\"", "accessPDO=\"r\"").Replace("accessPDO=\"no\"", "accessPDO=\"tr\"")
            .Replace("accessSRDO=\"no\"", "accessSRDO=\"trx\"");
        var device = CanOpenFile.Xdd.ReadString(xml);
        device.DeviceInfo.SimpleBootUpMaster.Should().BeTrue();
        device.DeviceInfo.FlyingMaster.Should().BeTrue();
        device.DeviceInfo.ConfigurationManager.Should().BeTrue();
        device.DeviceInfo.LayerSettingServiceMaster.Should().BeTrue();
        var od = device.ObjectDictionary;
        od.DummyUsage[5].Should().BeTrue();
        od.GetParameterValue(0x1017, 0).Should().Be("0");
        od.Objects[0x2001].FdAccess!.Srdo.Should().Be(ProcessDataAccess.Both);
        od.Objects[0x2001].FdAccess!.Pdo.Should().Be(ProcessDataAccess.Receive);
        od.Objects[0x1017].FdAccess!.Pdo.Should().Be(ProcessDataAccess.Both);
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(xml.Replace("Dummy0005=1", "Dummy0001=1")));
    }

    [Fact]
    public void InvalidStructure_RejectsMisplacedConfigurationOrIncompleteObjects()
    {
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Description.Replace("ISO15745ProfileContainer", "Unknown")));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Description.Replace("fileName=", "formatVersion=\"2\" fileName=")));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Probe));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Description.Replace("</NetworkManagement>", "<deviceCommissioning/></NetworkManagement>")));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Description.Replace("name=\"Interval\"", "name=\"Interval\" paramRefd=\"P\"")));
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Description.Replace("subIndex=\"00\" name=\"Interval\"", "subIndex=\"01\" name=\"Interval\"")));
        var doc = XDocument.Parse(Description);
        doc.Descendants().First(e => e.Name.LocalName == "CANopenFDDataObject").RemoveNodes();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString()));
        doc.Descendants().First(e => e.Name.LocalName == "CANopenFDObjectList").RemoveNodes();
        Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(doc.ToString()));
    }

    [Fact]
    public void TypedRoundTrips_UseXmlNumberAndStringSyntax()
    {
        FdValue.Parse("-010", 3).Should().Be((short)-10);
        FdValue.Parse("", 15).Should().BeEquivalentTo(Array.Empty<byte>());
        FdValue.Format("Aü", 11).Should().Be("004100FC");
        var od = CanOpenFile.Xdd.ReadString(Description).ObjectDictionary;
        od.SetParameterValue(0x1017, (object)(ushort)41).Should().BeTrue();
        od.GetParameterValue<ushort>(0x1017, 0).Should().Be(41);
    }

    internal static string WithStructure => Probe.Replace("actualValue=\"250\"/>", """
        actualValue="250"/>
        <CANopenFDDataElement subIndex="FF" name="Structure" dataType="07" accessUSDO="ro" defaultValue="17"/>
        """);

    [Fact]
    public void Scalar_StructureIsSeparateFromSubindexZero()
    {
        var od = CanOpenFile.Xdc.ReadString(WithStructure).ObjectDictionary;
        od.GetParameterValue<ushort>(0x1017, 0).Should().Be(250);
        od.GetParameterValue<uint>(0x1017, 0xFF).Should().Be(17);
        od.Objects[0x1017].SubObjects.Should().ContainSingle();
    }

    [Fact]
    public void Read_SeparatesScalarAndRecordData()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.DeviceInfo.VendorNumber.Should().Be(0x1234ABCD);
        eds.DeviceInfo.Fd!.Capabilities.Should().Contain("Counter and status");
        eds.ObjectDictionary.Objects.Should().HaveCount(10);
        eds.ObjectDictionary.Objects[0x1017].ParameterValue.Should().BeNull();
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        od.Objects.Should().HaveCount(10);
        od.Objects[0x1017].SubObjects.Should().BeEmpty();
        od.GetParameterValue<ushort>(0x1017, 0).Should().Be(250);
        od.SetParameterValue(0x1017, 0, "500").Should().BeTrue();
        od.GetParameterValue(0x1017).Should().Be("500");
        od.Objects[0x1017].DefaultValue.Should().Be("0");
        od.GetParameterValue<byte>(0x1000, 0).Should().Be(1);
        od.Objects[0x2001].FdAccess!.Usdo.Should().Be(UsdoAccess.None);
        od.Objects[0x2001].FdAccess!.Pdo.Should().Be(ProcessDataAccess.Transmit);
    }

    [Theory]
    [InlineData("index=\"2001\"", "index=\"2000\"", "duplicate index")]
    [InlineData("subIndex=\"01\"", "subIndex=\"00\"", "duplicate")]
    [InlineData("actualValue=\"250\"", "actualValue=\"65536\"", "actualValue")]
    [InlineData("accessPDO=\"t\"", "accessPDO=\"tx\"", "accessPDO")]
    public void MalformedInput_IdentifiesXmlLocation(string token, string replacement, string problem)
        => Assert.Throws<EdsParseException>(() => CanOpenFile.Xdc.ReadString(Probe.Replace(token, replacement)))
            .Message.Should().Contain("CANopenFDDataObject[").And.Contain(problem);

    [Fact]
    public void DomainReference_RoundTripsThroughTypedSubIndexZero()
    {
        var od = CanOpenFile.Xdc.ReadString(Probe).ObjectDictionary;
        var item = od.Objects[0x2001];
        item.ObjectType = CanOpenObjectType.Domain;
        item.DataType = CanOpenDataType.Domain;
        item.DefaultValue = "file:///missing";
        var value = od.GetParameterValueAsObject(0x2001, 0);
        od.SetParameterValue(0x2001, 0, value!).Should().BeTrue();
        item.ParameterValue.Should().Be(item.DefaultValue);
        od.SetParameterValue(0x2001, 0, new byte[] { 10, 255 }).Should().BeTrue();
        item.ParameterValue.Should().Be("0AFF");
    }

    [Fact]
    public void Values_DoNotResolveUrisOrInterpretLeadingZeroAsOctal()
    {
        FdValue.Parse("file:///nonexistent/path", 15).Should().Be("file:///nonexistent/path");
        FdValue.Parse("00AF", 10).Should().BeEquivalentTo(new byte[] { 0, 175 });
        FdValue.Parse("004100FC", 11).Should().Be("Aü");
        FdValue.Parse("010", 5).Should().Be((byte)10);
        Assert.Throws<FormatException>(() => FdValue.Parse("AA", 11));
        var empty = CanOpenFile.Xdc.ReadString(Probe.Replace("actualValue=\"250\"", "actualValue=\"\""));
        empty.ObjectDictionary.Objects[0x1017].ParameterValue.Should().BeEmpty();
        empty.ObjectDictionary.GetParameterValueAsObject(0x1017, 0).Should().Be((ushort)0);
        empty.ObjectDictionary.Objects[0x1017].DefaultValue = "77";
        empty.ObjectDictionary.GetParameterValue(0x1017, 0).Should().Be("77");
        empty.ObjectDictionary.Objects[0x1000].SubObjects[0].ParameterValue = " ";
        empty.ObjectDictionary.GetParameterValue<byte>(0x1000, 0).Should().Be(1);
        empty.ObjectDictionary.Objects[0x1017].DataType = CanOpenDataType.VisibleString;
        empty.ObjectDictionary.GetParameterValueAsObject(0x1017, 0).Should().Be(string.Empty);
    }
}
