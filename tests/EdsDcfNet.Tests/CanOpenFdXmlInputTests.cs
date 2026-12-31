namespace EdsDcfNet.Tests;

using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using EdsDcfNet.Extensions;
using EdsDcfNet.Utilities;
using EdsDcfNet.Models;
using static CanOpenFdReaderTests;

public class CanOpenFdXmlInputTests
{
    [Fact]
    public void ReadText_AndDistinguishAbsentAndConfiguredSubobjects()
    {
        var xml = Probe.Replace("name=\"Flags\" dataType=\"06\"", "name=\"Flags\" dataType=\"09\" actualValue=\"ok\"")
            .Replace("name=\"Status\" objectType=\"7\" dataType=\"06\"", "name=\"Status\" objectType=\"7\" dataType=\"09\"");
        var od = CanOpenFile.Xdc.ReadString(xml).ObjectDictionary;
        od.GetParameterValue(0x2001, 0).Should().Be("ok");
        od.GetParameterValue(0x1000, 0).Should().Be("1");
        od.GetParameterValue(0x1000, 20).Should().BeNull();
        var count = od.Objects[0x1000].SubObjects[0];
        count.FdAccess = null;
        od.GetParameterValue(0x1000, 0).Should().Be("1");
        count.ParameterValue = "2";
        od.GetParameterValue(0x1000, 0).Should().Be("2");
    }

    [Fact]
    public void Channels_RetainOptionalAlignmentAndIndependentPermissions()
    {
        var xml = Description.Replace("</ApplicationLayers>", """
            <networkVariableChannels>
              <networkVariableChannel dataType="05" startIndex="A000" endIndex="A00F" maxNumber="16" addressOffset="0100"
                  accessUSDO="wo" accessSRDO="tx" byteAlignment="4"/>
              <networkVariableChannel dataType="06" startIndex="A010" endIndex="A01F" maxNumber="8" addressOffset="0200"
                  accessSRDO="rx"/>
            </networkVariableChannels></ApplicationLayers>
            """).Replace("<deviceName>Counter</deviceName>", "<vendorInfo><label lang=\"en\">Lab</label></vendorInfo><productCode>123</productCode>");
        var info = CanOpenFile.Xdd.ReadString(xml).DeviceInfo;
        info.VendorName.Should().Be("Lab");
        info.ProductName.Should().BeEmpty();
        info.ProductNumber.Should().Be(123);
        var channels = info.Fd!.Channels;
        channels[0].ByteAlignment.Should().Be(4);
        channels[0].AddressOffset.Should().Be(256);
        channels[0].Access.Usdo.Should().Be(UsdoAccess.WriteOnly);
        channels[0].Access.Srdo.Should().Be(ProcessDataAccess.Transmit);
        channels[1].Access.Srdo.Should().Be(ProcessDataAccess.Receive);
        channels[1].Access.Pdo.Should().BeNull();
        channels[1].ByteAlignment.Should().BeNull();
    }

    [Fact]
    public void QualifiedProfiles_ReadWithoutNetworkManagement()
    {
        var doc = XDocument.Parse(Description);
        doc.Descendants().Single(e => e.Name.LocalName == "NetworkManagement").Remove();
        doc.Root!.SetAttributeValue(XNamespace.Xmlns + "fd", doc.Root.Name.NamespaceName);
        var xml = doc.ToString().Replace("xsi:type=\"ProfileBody_", "xsi:type=\"fd:ProfileBody_");
        CanOpenFile.Xdd.ReadString(xml).DeviceInfo.Fd.Should().NotBeNull();
        CanOpenFile.Xdc.ReadString(xml).DeviceInfo.Fd.Should().NotBeNull();
    }

    [Theory]
    [InlineData("xsi:type=\"ProfileBody_Device_CANopenFD\"", "")]
    [InlineData("xsi:type=\"ProfileBody_Device_CANopenFD\"", "xsi:type=\":ProfileBody_Device_CANopenFD\"")]
    [InlineData("xsi:type=\"ProfileBody_Device_CANopenFD\"", "xmlns:v=\"urn:vendor\" xsi:type=\"v:ProfileBody_Device_CANopenFD\"")]
    [InlineData("DeviceIdentity", "OtherIdentity")]
    [InlineData("0x1234ABCD", "invalid")]
    [InlineData("index=\"2001\"", "index=\"200\"")]
    [InlineData("index=\"2001\"", "index=\"002001\"")]
    [InlineData("index=\"2001\"", "index=\"zzzz\"")]
    [InlineData("name=\"Interval\"", "")]
    [InlineData("granularity=\"0\"", "granularity=\"256\"")]
    [InlineData("granularity=\"0\"", "granularity=\"bad\"")]
    [InlineData("accessUSDO=\"no\"", "accessUSDO=\"bad\"")]
    [InlineData("accessSRDO=\"no\"", "accessSRDO=\"bad\"")]
    [InlineData("modification=\"true\"", "modification=\"bad\"")]
    [InlineData("name=\"Interval\"", "name=\"Interval\" denotation=\"Clock\"")]
    [InlineData("subIndex=\"00\" name=\"Interval\"", "subIndex=\"FF\" name=\"Interval\"")]
    [InlineData("name=\"Flags\" dataType=\"06\"", "name=\"Flags\" dataType=\"07\"")]
    public void MalformedProfile_IsRejected(string original, string replacement)
        => Assert.Throws<EdsParseException>(() => CanOpenFile.Xdd.ReadString(Description.Replace(original, replacement)));

    [Theory]
    [InlineData("2", CanOpenObjectType.Domain)]
    [InlineData("5", CanOpenObjectType.DefType)]
    public void ScalarTypes_ExposeSubindexZero(string code, byte expected)
    {
        var xml = Probe.Replace("name=\"Status\" objectType=\"7\"", $"name=\"Status\" objectType=\"{code}\"")
            .Replace("name=\"Flags\"", "name=\"Flags\" objFlags=\"0A\" actualValue=\" \" defaultValue=\"8\"")
            .Replace("modification=\"true\"", "modification=\"1\"").Replace("modification=\"false\"", "modification=\"0\"");
        var od = CanOpenFile.Xdc.ReadString(xml).ObjectDictionary;
        od.Objects[0x2001].ObjectType.Should().Be(expected);
        od.Objects[0x2001].ObjFlags.Should().Be(10);
        od.GetParameterValue<ushort>(0x2001, 0).Should().Be(8);
        od.SetParameterValue(0x1000, 1, (object)12u).Should().BeTrue();
        od.GetParameterValue<uint>(0x1000, 1).Should().Be(12);
    }

    [Fact]
    public void TypedValues_PreserveEmptyTextBinaryAndNumericSemantics()
    {
        FdValue.Parse("", CanOpenDataType.UnicodeString).Should().Be("");
        FdValue.Parse("", CanOpenDataType.OctetString).Should().BeEquivalentTo(Array.Empty<byte>());
        FdValue.Parse(" ", CanOpenDataType.Real32).Should().BeNull();
        FdValue.Parse("1.5", CanOpenDataType.Real32).Should().Be(1.5f);
        FdValue.Parse("1.5", CanOpenDataType.Real64).Should().Be(1.5d);
        FdValue.Parse("text", CanOpenDataType.VisibleString).Should().Be("text");
        FdValue.Resolve(null, "plain", null).Should().Be("plain");
        FdValue.Format("file:sample", CanOpenDataType.OctetString).Should().Be("file:sample");
        FdValue.Format(new byte[] { 0xFE }, CanOpenDataType.OctetString).Should().Be("FE");
        Assert.Throws<NotSupportedException>(() => FdValue.Format("other", CanOpenDataType.Domain));
    }
}
