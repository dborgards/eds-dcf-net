namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdAccessMatrixTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static DeviceConfigurationFile Read(string name) =>
        CanOpenFile.Xdc.ReadString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc")));

    [Theory]
    [InlineData("Inputs", 0x6000, 1)]
    [InlineData("Inverter", 0x6105, 0)]
    [InlineData("Inverter", 0x6102, 0)]
    [InlineData("Encoder", 0x6501, 0)]
    [InlineData("Valve", 0x6044, 0)]
    [InlineData("Slope", 0x6011, 0)]
    public void Modification_ChecksDeclaredDataEvenOutsideActivePdos(string name, ushort index, byte sub)
    {
        var device = Read(name);
        var item = device.ObjectDictionary.Objects[index];
        static CanOpenFdAccess Flip(CanOpenFdAccess access) => access with { Modification = !access.Modification };
        if (sub == 0)
            item.FdAccess = Flip(item.FdAccess!);
        else
            item.SubObjects[sub].FdAccess = Flip(item.SubObjects[sub].FdAccess!);
        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdProfile);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile)
            .Which.Message.Should().Contain("modification=");
    }

    [Fact]
    public void Encoder_OptionalArraysAndReservedIndex()
    {
        var device = Read("Encoder");
        var objects = device.ObjectDictionary.Objects;
        objects[0x650C] = new() { ObjectType = 8, DataType = 4 };
        objects[0x67FF] = new() { ObjectType = 7, DataType = 7 };
        var array = objects[0x6300] = new() { ObjectType = 8, DataType = 5 };
        array.SubObjects[1] = new() { DataType = 5 };
        objects[0x6010] = new() { ObjectType = 8, DataType = 4 };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        array.SubObjects[1].DataType = 6;
        objects[0x6200] = new();
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x6200", "0x6300:01");
        objects[0x1000].SubObjects[1].ParameterValue = "0x00060196";
        objects[0x6004].DataType = 4;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6004")
            .Which.Message.Should().StartWith("Factory default.");
    }

    [Theory]
    [InlineData(0x6401, 4, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x6402, 4, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x6411, 0x15, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x6412, 0x15, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x650F, 0x15, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x6302, 5, UsdoAccess.ReadWrite, ProcessDataAccess.Both)]
    [InlineData(0x650C, 4, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x650A, 4, UsdoAccess.ReadOnly, ProcessDataAccess.None)]
    [InlineData(0x6301, 5, UsdoAccess.ReadWrite, ProcessDataAccess.Both)]
    [InlineData(0x6010, 4, UsdoAccess.ReadWrite, ProcessDataAccess.None)]
    [InlineData(0x6020, 4, UsdoAccess.ReadOnly, ProcessDataAccess.Transmit)]
    [InlineData(0x6310, 4, UsdoAccess.ReadWrite, ProcessDataAccess.None)]
    public void Encoder_ChecksArrayShapeAndMemberAccess(ushort index, ushort type, UsdoAccess service, ProcessDataAccess process)
    {
        var device = Read("Encoder");
        var array = device.ObjectDictionary.Objects[index] = new() { ObjectType = 8, DataType = type };
        var countAccess = index is 0x6301 or 0x6302 or 0x6310 ? UsdoAccess.ReadWrite : UsdoAccess.ReadOnly;
        array.SubObjects[0] = new() { DataType = 5, DefaultValue = "1", FdAccess = new(countAccess, ProcessDataAccess.None, Modification: false) };
        array.SubObjects[1] = new() { DataType = type, FdAccess = new(service, process, Modification: index != 0x650A) };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path.StartsWith($"0x{index:X4}", StringComparison.Ordinal));
        array.SubObjects[1].FdAccess = new(UsdoAccess.WriteOnly, process);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{index:X4}:01");
        array.SubObjects.Clear();
        array.ObjectType = 7;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{index:X4}");
    }

    [Theory]
    [InlineData(0x6300, false)]
    [InlineData(0x6301, true)]
    [InlineData(0x6302, true)]
    [InlineData(0x6310, true)]
    [InlineData(0x6317, true)]
    [InlineData(0x6324, true)]
    [InlineData(0x6337, true)]
    [InlineData(0x6340, true)]
    [InlineData(0x6353, true)]
    [InlineData(0x6367, true)]
    [InlineData(0x6400, false)]
    [InlineData(0x6412, false)]
    public void Encoder_CountAccessFollowsTheCamTable(ushort index, bool writable)
    {
        var device = Read("Encoder");
        ushort type = index switch
        {
            0x6310 or 0x6317 or 0x6324 => 4,
            0x6337 or 0x6367 => 6,
            0x6340 or 0x6353 or 0x6412 => 0x15,
            _ => 5
        };
        var array = device.ObjectDictionary.Objects[index] = new() { ObjectType = 8, DataType = type };
        var count = array.SubObjects[0] = new() { DataType = 5, DefaultValue = "1" };
        var path = $"0x{index:X4}:00";
        var service = writable ? UsdoAccess.ReadWrite : UsdoAccess.ReadOnly;
        foreach (var modification in new[] { false, true })
        {
            count.FdAccess = new(service, ProcessDataAccess.None, Modification: modification);
            CanOpenFile.Validate(device, Profiles).Any(i => i.Code == FdProfile && i.Path == path)
                .Should().Be(!writable && modification);
        }
        count.FdAccess = new(writable ? UsdoAccess.ReadOnly : UsdoAccess.ReadWrite, ProcessDataAccess.None);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path)
            .Which.Message.Should().Contain(writable ? "rw/no" : "ro/no");
        count.FdAccess = new(service, ProcessDataAccess.Transmit);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path);
    }

    [Theory]
    [InlineData("Valve", 0x6042)]
    [InlineData("Valve", 0x6043)]
    [InlineData("HydraulicDrive", 0x6042)]
    [InlineData("HydraulicDrive", 0x6043)]
    public void Hydraulic_ModeIsVariableEvenWithReadOnlyServiceAccess(string fixture, ushort index)
    {
        var device = Read(fixture);
        var mode = device.ObjectDictionary.Objects[index];
        foreach (var service in new[] { UsdoAccess.ReadOnly, UsdoAccess.ReadWrite })
        {
            mode.FdAccess = new(service, ProcessDataAccess.Both, Modification: true);
            CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
            mode.FdAccess = mode.FdAccess with { Modification = false };
            CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{index:X4}")
                .Which.Message.Should().Contain("modification=true");
        }
    }

    [Fact]
    public void AnalogInputOffset_UsesUnsignedArrayAndMembers()
    {
        var device = Read("Inputs");
        var offset = device.ObjectDictionary.Objects[0x6431] = new() { ObjectType = 8, DataType = 7 };
        offset.SubObjects[0] = new() { DataType = 5, DefaultValue = "1", FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false) };
        offset.SubObjects[1] = new() { DataType = 7, DefaultValue = "4294967295", FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Both, Modification: true) };
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        offset.DataType = offset.SubObjects[1].DataType = 4;
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x6431", "0x6431:01");
    }

    [Theory]
    [InlineData(0x6104, 5, "255", "0xFF")]
    [InlineData(0x6105, 6, "65535", "0xFFFF")]
    [InlineData(0x6106, 7, "4294967295", "0xFFFFFFFF")]
    public void Drive_PlaceholdersRequireAllBitsSetInBothViews(ushort index, ushort type, string number, string hex)
    {
        var device = Read("Inverter");
        var item = device.ObjectDictionary.Objects[index] = new()
        {
            ObjectType = 7, DataType = type, DefaultValue = number, ParameterValue = hex,
            FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false)
        };
        var path = $"0x{index:X4}";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        item.DefaultValue = "0";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path)
            .Which.Message.Should().StartWith("Factory default.").And.Contain(hex);
        item.ParameterValue = "1";
        CanOpenFile.Validate(device, Profiles).Count(i => i.Code == FdProfile && i.Path == path).Should().Be(2);
        item.DefaultValue = number;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path)
            .Which.Message.Should().StartWith("Configured").And.Contain(hex);
        item.DefaultValue = "0";
        item.ParameterValue = null;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path);
        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdProfile);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    public void CompositePosition_UsesMemberSignednessOnlyOnLinearEncoders(byte kind)
    {
        var device = Read("Encoder");
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].DefaultValue = "0x00060196";
        var position = objects[0x6008] = new() { ObjectType = kind, DataType = 0x81 };
        position.SubObjects[1] = new() { DataType = 0x15, FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit) };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == "0x6008:01");
        objects[0x1000].SubObjects[1].ParameterValue = "0x00010196";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6008:01")
            .Which.Message.Should().NotStartWith("Factory default.");
        position.SubObjects[1].DataType = 0x1B;
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == "0x6008:01");
    }

    [Theory]
    [InlineData(0x6031)]
    [InlineData(0x6041)]
    [InlineData(0x6051)]
    public void Encoder_ParameterRecordUsesUnsignedIntegrationTime(ushort index)
    {
        var device = Read("Encoder");
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].DefaultValue = "0x000B0196";
        var speed = objects[index] = new() { ObjectType = 9, DataType = 0x81 };
        speed.SubObjects[1] = new() { DataType = 5 };
        speed.SubObjects[2] = new() { DataType = 6, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Both) };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path.StartsWith($"0x{index:X4}", StringComparison.Ordinal));
        speed.SubObjects[2].FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{index:X4}:02")
            .Which.Message.Should().Contain("rw/tr");
        speed.SubObjects[2].DataType = 3;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{index:X4}:02");
    }

    [Theory]
    [InlineData(0x6080)]
    [InlineData(0x6090)]
    [InlineData(0x60A0)]
    [InlineData(0x60B0)]
    [InlineData(0x60C0)]
    [InlineData(0x6280)]
    [InlineData(0x6290)]
    [InlineData(0x62A0)]
    [InlineData(0x62B0)]
    [InlineData(0x62C0)]
    public void SingleLineIo_OnlyTheFirstEightIndicesInEachGroupAreArrays(ushort first)
    {
        var device = Read("Inputs");
        var objects = device.ObjectDictionary.Objects;
        for (var i = 0; i < 16; i++)
            objects[(ushort)(first + i)] = new() { ObjectType = CanOpenObjectType.Var, DataType = CanOpenDataType.Integer32 };

        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdProfile);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo(Enumerable.Range(first, 8).Select(index => $"0x{index:X4}"));

        for (var i = 0; i < 8; i++)
        {
            var array = objects[(ushort)(first + i)];
            array.ObjectType = CanOpenObjectType.Array;
            array.DataType = CanOpenDataType.Unsigned8;
            array.SubObjects[0] = objects[0x6000].SubObjects[0];
            array.SubObjects[1] = new() { DataType = CanOpenDataType.Unsigned8, DefaultValue = "1",
                FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: true) };
        }
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[first].SubObjects[1].DataType = CanOpenDataType.Unsigned16;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{first:X4}:01");
    }

    [Fact]
    public void SingleLineIo_UsesBaseModificationFlagsWithoutInferringAccess()
    {
        var device = Read("Inputs");
        var array = device.ObjectDictionary.Objects[0x62C7] = new() { ObjectType = 8, DataType = 5 };
        var count = array.SubObjects[0] = new() { DataType = 5, DefaultValue = "1",
            FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit, Modification: false) };
        var output = array.SubObjects[1] = new() { DataType = 5, DefaultValue = "0",
            FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit, Modification: true) };
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();

        count.FdAccess = count.FdAccess! with { Modification = true };
        output.FdAccess = output.FdAccess! with { Modification = false };
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x62C7:00", "0x62C7:01");
    }

    [Theory]
    [InlineData(0x6002, 5, UsdoAccess.ReadWrite, ProcessDataAccess.Both)]
    [InlineData(0x620F, 6, UsdoAccess.WriteOnly, ProcessDataAccess.None)]
    [InlineData(0x632F, 0x1B, UsdoAccess.WriteOnly, ProcessDataAccess.None)]
    [InlineData(0x6404, 6, UsdoAccess.ReadOnly, ProcessDataAccess.Transmit)]
    [InlineData(0x6501, 5, UsdoAccess.ReadOnly, ProcessDataAccess.Both)]
    public void OptionalIoArrays_CheckRightsIndependentlyOfWidth(ushort index, ushort type, UsdoAccess service, ProcessDataAccess process)
    {
        var device = Read("Inputs");
        var objects = device.ObjectDictionary.Objects;
        var array = objects[index] = new() { ObjectType = 8, DataType = type };
        array.SubObjects[0] = objects[0x6000].SubObjects[0];
        array.SubObjects[1] = new() { DataType = type, FdAccess = new(service, process) };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        array.SubObjects[1].FdAccess = new(UsdoAccess.None, process);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == $"0x{index:X4}:01");
    }

    [Theory]
    [InlineData("Inputs", 0x67AA)]
    [InlineData("Valve", 0x67AA)]
    [InlineData("Slope", 0x63FE)]
    [InlineData("Slope", 0x67AA)]
    [InlineData("Encoder", 0x61FE)]
    [InlineData("Encoder", 0x6120)]
    [InlineData("Encoder", 0x67AA)]
    public void UnlistedOrClassicOnlyEntries_DoNotInheritClassicRules(string name, ushort index)
    {
        var device = Read(name);
        device.ObjectDictionary.Objects[index] = new() { DataType = 7 };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == $"0x{index:X4}");
    }

    [Fact]
    public void Drive_PredefinedObjectsCheckConstantAndSrdo()
    {
        var device = Read("Inverter");
        var objects = device.ObjectDictionary.Objects;
        var constant = objects[0x6105];
        constant.FdAccess = constant.FdAccess! with { Pdo = ProcessDataAccess.Transmit };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        foreach (var direction in new[] { ProcessDataAccess.Transmit, ProcessDataAccess.Receive, ProcessDataAccess.Both })
        {
            constant.FdAccess = constant.FdAccess with { Srdo = direction };
            CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6105")
                .Which.Message.Should().Contain("accessSRDO=no");
        }
        objects.Remove(0x6105);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6105");
    }

    [Theory]
    [InlineData(0x6246, 0x80, 5)]
    [InlineData(0x6331, 0x81, 6)]
    [InlineData(0x6132, 0x82, 7)]
    public void Hydraulic_OptionalRecordsCheckValueUnitAndPrefix(ushort index, ushort type, ushort value)
    {
        var device = Read("Valve");
        var obj = device.ObjectDictionary.Objects[index] = new() { ObjectType = 9, DataType = type };
        obj.SubObjects[1] = new() { DataType = value, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Both) };
        obj.SubObjects[2] = new() { DataType = 5, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None) };
        obj.SubObjects[3] = new() { DataType = 2, FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None) };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        obj.SubObjects[1].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Both);
        obj.SubObjects[2].DataType = 2;
        obj.SubObjects[3].FdAccess = new(UsdoAccess.WriteOnly, ProcessDataAccess.None);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo($"0x{index:X4}:01", $"0x{index:X4}:02", $"0x{index:X4}:03");
    }

    [Fact]
    public void Resolution_AllowsConstantOrWritable()
    {
        var device = Read("Slope");
        var resolution = device.ObjectDictionary.Objects[0x6000];
        resolution.FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Both, Modification: false);
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        resolution.FdAccess = resolution.FdAccess with { Modification = true };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6000");
    }

    [Fact]
    public void OptionalEntry_DependsOnActiveEditionInEachViewAndLogicalOffset()
    {
        var device = Read("Slope");
        var objects = device.ObjectDictionary.Objects;
        objects[0x67FF] = new() { ObjectType = 7, DataType = 7, FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None) };
        objects[0x1000].SubObjects[2] = new() { DataType = 7, DefaultValue = "0x0001019A" };
        objects[0x6FFF] = new() { ObjectType = 7, DataType = 7, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None) };
        var versions = objects[0x1030].SubObjects;
        versions[3] = new() { DataType = 7, DefaultValue = "0x19A20100" };
        versions[0].ParameterValue = "3";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6FFF")
            .Which.Message.Should().StartWith("Factory default.");
        versions[0].DefaultValue = "3";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }
}
