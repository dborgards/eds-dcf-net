namespace EdsDcfNet.Tests;

using System.Text;
using System.Xml.Linq;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;

public class CanOpenFdWriterTests
{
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
