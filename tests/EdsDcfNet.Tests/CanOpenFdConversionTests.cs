namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;
using static CanOpenFdConverter;

public class CanOpenFdConversionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UncommissionedXdc_PreservesDefaultsWithoutLoss(bool keepManagement)
    {
        var doc = System.Xml.Linq.XDocument.Parse(CanOpenFdReaderTests.Description);
        if (!keepManagement)
            doc.Descendants(doc.Root!.Name.Namespace + "NetworkManagement").Single().Remove();
        var input = CanOpenFile.Xdc.ReadString(doc.ToString().Replace("1234ABCD_Probe.xdd", "Empty.xdc"));
        CanOpenFdConverter.GetDescriptionLosses(input).Should().BeEmpty();
        var eds = CanOpenFdConverter.ToDescription(input, "1234ABCD_Device.xdd");
        eds.ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("0");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Commission_PreservesIdentityAndDefaults(bool imported)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        if (!imported)
            eds.DeviceInfo.Fd!.Source = null;
        var device = Commission(eds, "Node.xdc", 11, 21, 4);
        device.ObjectDictionary.Objects[0x1017].ParameterValue = "300";
        var text = CanOpenFile.Xdc.WriteToString(device);
        var copy = CanOpenFile.Xdc.ReadString(text, new() { StrictParsing = true });
        copy.DeviceCommissioning.NodeId.Should().Be(11);
        copy.DeviceCommissioning.NetNumber.Should().Be(4);
        copy.DeviceCommissioning.FdBitrateIndex.Should().Be(21);
        copy.FileInfo.FileName.Should().Be("Node.xdc");
        copy.DeviceInfo.VendorNumber.Should().Be(0x1234ABCD);
        copy.ObjectDictionary.Objects[0x1018].SubObjects[1].DefaultValue.Should().Be("0x1234ABCD");
        copy.ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("300");
        eds.ObjectDictionary.Objects[0x1017].ParameterValue.Should().BeNull();
        device.DeviceInfo.Fd!.Bitrates.Clear();
        eds.DeviceInfo.Fd!.Bitrates.Should().HaveCount(4);
        Assert.Throws<EdsWriteException>(() => CanOpenFile.Eds.WriteToString(eds));
        Assert.Throws<DcfWriteException>(() => CanOpenFile.Dcf.WriteToString(copy));
        Assert.Throws<InvalidOperationException>(() => CanOpenFile.Eds.ConvertToDcf(eds, 11));
    }

    [Fact]
    public void Conversion_KeepsDateOffsetsOnBothProfiles()
    {
        var source = Description.Replace("fileCreationDate=\"2026-12-31\"",
            "fileCreationDate=\"2026-12-31+02:00\" fileModificationDate=\"2027-01-01Z\"");
        var device = Commission(CanOpenFile.Xdd.ReadString(source), "Unit.xdc", 7, 21);
        var copy = ToDescription(device, "1234ABCD_New.xdd", true);
        foreach (var xml in new[] { CanOpenFile.Xdc.WriteToString(device), CanOpenFile.Xdd.WriteToString(copy) })
            xml.Should().Contain("2026-12-31+02:00").And.Contain("2027-01-01Z");
    }

    [Fact]
    public void TextualVersion_StillFollowsNumericEditsAfterConversion()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description.Replace("fileVersion=\"1\"", "fileVersion=\"1.0\""));
        var device = Commission(eds, "Unit.xdc", 7, 21);
        CanOpenFile.Xdc.WriteToString(device).Should().Contain("fileVersion=\"1.0\"");
        device.FileInfo.FileVersion = 2;
        CanOpenFile.Xdc.WriteToString(device).Should().Contain("fileVersion=\"2\"");
        var copy = ToDescription(device, "1234ABCD_New.xdd", true);
        CanOpenFile.Xdd.WriteToString(copy).Should().Contain("fileVersion=\"2\"");
        copy.FileInfo.FileVersion = 3;
        CanOpenFile.Xdd.WriteToString(copy).Should().Contain("fileVersion=\"3\"");
    }

    [Fact]
    public void Description_RequiresExplicitConsentAndNeverPromotesActualValues()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.ObjectDictionary.Objects[0x1017].Denotation = "";
        device.ObjectDictionary.Objects[0x1800].SubObjects[1].ParamRefd = "ref";
        const string name = "1234ABCD_New.xdd";
        GetDescriptionLosses(device).Should().BeEquivalentTo("DeviceCommissioning", "0x1017.actualValue",
            "0x1017.denotation", "0x1800:01.paramRefd", "0x1800:01.actualValue");
        Assert.Throws<InvalidOperationException>(() => ToDescription(device, name)).Message.Should().Contain("0x1017.actualValue");
        var eds = ToDescription(device, name, discardConfiguration: true);
        var text = CanOpenFile.Xdd.WriteToString(eds);
        text.Should().NotContain("actualValue").And.NotContain("deviceCommissioning").And.NotContain("paramRefd").And.NotContain("denotation");
        CanOpenFile.Xdd.ReadString(text).ObjectDictionary.Objects[0x1017].DefaultValue.Should().Be("0");
        var fresh = Commission(eds, "Next.xdc", 5, 30);
        CanOpenFile.Xdc.WriteToString(fresh).Should().NotContain("actualValue");
        device.ObjectDictionary.Objects[0x1017].ParameterValue.Should().Be("250");
        fresh.DeviceCommissioning = new();
        GetDescriptionLosses(fresh).Should().ContainSingle(); // Retained source may carry vendor content.
        fresh.DeviceInfo.Fd!.Source = null;
        GetDescriptionLosses(fresh).Should().BeEmpty();
        fresh.DeviceCommissioning.RemainingEntries["Extra"] = "value";
        GetDescriptionLosses(fresh).Should().ContainSingle();
        fresh.DeviceCommissioning = new();
        ToDescription(fresh, name).FileInfo.FileName.Should().Be(name);
        fresh.DeviceCommissioning.NodeId = 2;
        GetDescriptionLosses(fresh).Should().ContainSingle();
    }

    [Fact]
    public void Commission_RejectsInvalidInputs()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        Assert.Throws<ArgumentNullException>(() => Commission(null!, "Test.xdc", 7, 21));
        Assert.Throws<ArgumentException>(() => Commission(new(), "Test.xdc", 7, 21));
        Assert.Throws<ArgumentOutOfRangeException>(() => Commission(eds, "Test.xdc", 0, 21));
        Assert.Throws<ArgumentException>(() => Commission(eds, "Test.xdc", 7, 0x21));
        Assert.Throws<ArgumentNullException>(() => Commission(eds, null!, 7, 21)).ParamName.Should().Be("fileName");
        Assert.Throws<ArgumentException>(() => Commission(eds, "Test.xdd", 7, 21)).Message.Should().Contain(".xdc");
        Assert.Throws<ArgumentException>(() => ToDescription(CanOpenFile.Xdc.ReadString(Probe), "Test.xdd")).ParamName.Should().Be("fileName");
        var incomplete = CanOpenFile.Xdd.ReadString(Description);
        incomplete.FileInfo.CreationDate = "";
        Assert.Throws<XdcWriteException>(() => Commission(incomplete, "Unit.xdc", 7, 21)).Message.Should().Contain("creation date");
        eds.DeviceInfo.Fd!.Bitrates.Add(new("AF", 20));
        Commission(eds, "Test.xdc", 7, 0xAF).DeviceCommissioning.FdBitrateIndex.Should().Be(175);
    }
}
