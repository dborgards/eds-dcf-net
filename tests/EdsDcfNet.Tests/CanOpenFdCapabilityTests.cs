namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdCapabilityTests
{
    private static CanOpenFdChannel Channel(ushort first, ushort last) =>
        new(5, first, last, 1, 0, null, new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit));

    [Fact]
    public void Channels_PreserveInputPositionsAndDetectNestedAndEndpointOverlap()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.DeviceInfo.DynamicChannelsSupported = 3;
        var list = model.DeviceInfo.Fd!.Channels;
        list.AddRange([Channel(0xA010, 0xAFFF), Channel(0xA000, 0xA010), Channel(0xA001, 0xA002)]);
        CanOpenFile.Validate(model).Select(i => i.Path).Should().BeEquivalentTo(
            "DeviceInfo.Fd.Channels[0]", "DeviceInfo.Fd.Channels[2]");
        list[1] = Channel(0xA010, 0xA010);
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Path.Should().Be("DeviceInfo.Fd.Channels[1]");
        list[1] = Channel(0xA000, 0xA000);
        var xml = CanOpenFile.Xdd.WriteToString(model, CanOpenWriteOptions.Validated);
        var copy = CanOpenFile.Xdd.ReadString(xml, new() { StrictParsing = true });
        CanOpenFile.Validate(copy).Should().BeEmpty();
        copy.DeviceInfo.Fd!.Channels.Should().Equal(list);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(255u)]
    [InlineData(uint.MaxValue)]
    public void Channel_ChecksCapacityAndBothRights(uint count)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.DeviceInfo.DynamicChannelsSupported = 1;
        var list = model.DeviceInfo.Fd!.Channels;
        list.Add(Channel(0xAFFF, 0xAFFF) with { MaxNumber = count, Access = new(UsdoAccess.None, null) });
        CanOpenFile.Validate(model).Where(i => i.Code == FdChannel).Select(i => i.Path)
            .Should().BeEquivalentTo("DeviceInfo.Fd.Channels[0].MaxNumber", "DeviceInfo.Fd.Channels[0].Access");
        list[0] = list[0] with { MaxNumber = 1, Access = new(null, ProcessDataAccess.None) };
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Code.Should().Be(FdChannel);
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, false)]
    [InlineData(16, true)]
    [InlineData(63, false)]
    [InlineData(64, true)]
    [InlineData(72, false)]
    [InlineData(248, false)]
    [InlineData(255, false)]
    public void Granularity_PreservesPlausibleByteAndBitCounts(byte value, bool valid)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.DeviceInfo.Granularity = value;
        CanOpenFile.Validate(eds).Any(i => i.Path == "DeviceInfo.Granularity").Should().Be(!valid);
        var field = FormattableString.Invariant($"granularity=\"{value}\"");
        var result = CanOpenFile.Xdc.ExportStrictString(Probe.Replace("granularity=\"0\"", field), "Probe.xdc");
        if (valid)
            result.Xml.Should().Contain(field);
        else
            result.Blockers.Should().ContainSingle(b => b.Path == "DeviceInfo.Granularity" && b.Code == FdAttribute);
    }

    [Fact]
    public void Bitrates_DistinguishClockFromLabelAndVendorCode()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var list = model.DeviceInfo.Fd!.Bitrates;
        list.AddRange([new("21", 80), new("AF", 255)]);
        CanOpenFile.Validate(model).Should().BeEmpty();
        list.AddRange([new("af", 255), new("FF", 0), new("FG", 40), new("0", 40), new(null!, 40)]);
        CanOpenFile.Validate(model).Where(i => i.Code == FdBitrate).Select(i => i.Path).Should().BeEquivalentTo(
            "DeviceInfo.Fd.Bitrates[6]", "DeviceInfo.Fd.Bitrates[7].BaseClock",
            "DeviceInfo.Fd.Bitrates[8].Index", "DeviceInfo.Fd.Bitrates[9].Index", "DeviceInfo.Fd.Bitrates[10].Index");
    }

    [Theory]
    [InlineData(0x1030, 1)]
    [InlineData(0x1000, 0)]
    [InlineData(0x1000, 1)]
    public void BasePairs_UseActualOnlyDeclarations(ushort index, byte key)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceInfo.Fd!.Bitrates.RemoveAt(1);
        var entry = device.ObjectDictionary.Objects[index].SubObjects[key];
        entry.ParameterValue = entry.DefaultValue;
        entry.DefaultValue = null;
        CanOpenFile.Validate(device).Should().ContainSingle(i => i.Code == FdBitrate && i.Message.Contains("22"));
        entry.ParameterValue = null;
        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdBitrate);
    }

    [Fact]
    public void BasePairs_RequireUnambiguousEditionAndUnprofiledDevice()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        model.DeviceInfo.Fd!.Bitrates.RemoveAt(1);
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Message.Should().Contain("22");
        var version = objects[0x1030].SubObjects[1];
        version.ParameterValue = "0x51500100";
        CanOpenFile.Validate(model).Should().BeEmpty();
        version.ParameterValue = version.DefaultValue;
        objects[0x1000].SubObjects[1].DefaultValue = "401";
        CanOpenFile.Validate(model).Should().BeEmpty();
        objects[0x1000].SubObjects[1].DefaultValue = "0";
        objects[0x1030].SubObjects.Remove(1);
        CanOpenFile.Validate(model).Should().NotContain(i => i.Code == FdBitrate);
    }

    [Theory]
    [InlineData("0x02", "0x28", false)]
    [InlineData("0x0B", "1", false)]
    [InlineData("0x21", "1", true)]
    [InlineData("1", "0x80000001", true)]
    public void Startup_ManagerMaskChecksBothValues(string initial, string actual, bool invalid)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.ObjectDictionary.Objects[0x1F80] = new() { ObjectType = 7, DataType = 7,
            DefaultValue = initial, ParameterValue = actual, FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: true) };
        CanOpenFile.Validate(model).Any(i => i.Code == FdValue && i.Path == "0x1F80").Should().Be(invalid);
    }

    [Theory]
    [InlineData("0x21", "0x22")]
    [InlineData("0x28", "0x21")]
    public void Startup_FlyingManagerBitIsDistinctFromStartupDetection(string initial, string actual)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.DeviceInfo.FlyingMaster = true;
        model.ObjectDictionary.Objects[0x1F80] = new() { ObjectType = 7, DataType = 7,
            DefaultValue = initial, ParameterValue = actual, FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: true) };
        var issue = CanOpenFile.Validate(model).Should().ContainSingle().Which;
        issue.Path.Should().Be("0x1F80");
        issue.Message.Should().Contain("bit 5").And.Contain("flying manager");
        model.ObjectDictionary.Objects[0x1F80].DefaultValue = "0x22";
        model.ObjectDictionary.Objects[0x1F80].ParameterValue = "0x28";
        CanOpenFile.Validate(model).Should().BeEmpty();
    }

    [Fact]
    public void Manager_DisabledAndUncommissionedAcceptsPassiveStartup()
    {
        const string feature = "<CANopenFDMasterFeatures masterCapable='false'/>";
        var sheet = CanOpenFile.Xdd.ReadString(Description.Replace("</NetworkManagement>", feature + "</NetworkManagement>"));
        sheet.ObjectDictionary.Objects[0x1F80] = new() { ObjectType = 7, DataType = 7, DefaultValue = "0x02",
            FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: true) };
        CanOpenFile.Validate(sheet).Should().BeEmpty();
        sheet.ObjectDictionary.Objects[0x1F80].DefaultValue = "1";
        CanOpenFile.Validate(sheet).Should().ContainSingle().Which.Path.Should().Be("0x1F80");

        var device = CanOpenFile.Xdc.ReadString(Probe.Replace("<deviceCommissioning ", feature + "<deviceCommissioning "));
        CanOpenFile.Validate(device).Should().BeEmpty();
    }

    [Fact]
    public void Manager_DistinguishesExplicitFalseFromOmission()
    {
        var xml = Probe.Replace("<deviceCommissioning ", "<CANopenFDMasterFeatures masterCapable='false'/><deviceCommissioning ");
        var model = CanOpenFile.Xdc.ReadString(xml);
        model.DeviceInfo.FlyingMaster = true;
        CanOpenFile.Validate(model).Select(i => i.Path).Should().BeEquivalentTo("0x1F80", "DeviceInfo.Fd.MasterCapable");
        model.DeviceInfo.FlyingMaster = false;
        model.DeviceCommissioning.CANopenManager = true;
        model.ObjectDictionary.Objects[0x1F80] = new() { ObjectType = 7, DataType = 7, DefaultValue = "0", ParameterValue = "1",
            FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: true) };
        CanOpenFile.Validate(model).Select(i => i.Path).Should().BeEquivalentTo("0x1F80", "DeviceInfo.Fd.MasterCapable");
        model.DeviceInfo.Fd!.MasterCapable = true;
        CanOpenFile.Validate(model).Should().BeEmpty();
    }
}
