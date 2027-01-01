namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdJoystickTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static DeviceConfigurationFile Read(int axes = 2) =>
        CanOpenFile.Xdc.ReadString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", $"Joystick{axes}D.xdc")));

    [Theory]
    [InlineData(2, "0x04860191")]
    [InlineData(3, "0x03860191")]
    public void SpecialMapping_ChecksFactoryEvenWhenRemapped(int axes, string optional)
    {
        var device = Read(axes);
        var objects = device.ObjectDictionary.Objects;
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        objects[0x1000].SubObjects[1].ParameterValue = optional;
        var map = objects[0x1A00].SubObjects;
        map[1].ParameterValue = "0x64010210";
        map[2].ParameterValue = "0x64010110";
        map[7] = new() { DataType = 7, DefaultValue = "0" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        map[1].DefaultValue = "0x60000108";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i =>
            i.Code == FdProfile && i.Path == "0x1A00:01" && i.Message.Contains("Factory"));
    }

    [Theory]
    [InlineData(0x1000, 1, "0x03850191")]
    [InlineData(0x1000, 1, "0x01070191")]
    [InlineData(0x1A00, 0, "5")]
    [InlineData(0x1A00, 0, "7")]
    [InlineData(0x1A00, 3, "0x60000108")]
    [InlineData(0x1600, 1, "0x62000208")]
    [InlineData(0x6000, 1, "4")]
    [InlineData(0x6401, 0, "1")]
    public void AnnexB_RejectsInvalidDeclarations(ushort index, byte sub, string value)
    {
        var device = Read();
        device.ObjectDictionary.Objects[index].SubObjects[sub].DefaultValue = value;
        CanOpenFile.Validate(device, Profiles).Should().Contain(i =>
            i.Code == FdProfile && i.Path == $"0x{index:X4}:{sub:X2}");
    }

    [Fact]
    public void MissingMemoryGroup_IsReportedWithoutReadingItsValue()
    {
        var device = Read();
        device.ObjectDictionary.Objects[0x6000].SubObjects.Remove(1);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6000:01");
    }

    [Fact]
    public void OptionalPdos_OnlyCheckDeclaredPairsAndAdditionalProportionalInputs()
    {
        var device = Read();
        var objects = device.ObjectDictionary.Objects;
        objects.Remove(0x1800);
        objects.Remove(0x1A00);
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x1802] = new();
        objects[0x1A02] = new();
        var map = objects[0x1A02].SubObjects;
        map[0] = new() { DefaultValue = "1" };
        map[1] = new() { DefaultValue = "0x64010210" };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A02:01");
        map[1].DefaultValue = "0x64010310";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A02:01");
        var channels = objects[0x6401].SubObjects;
        channels[0].DefaultValue = "3";
        channels[3] = channels[2];
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }

    [Fact]
    public void GenericJoystick_TypeOneRequiresSecondTpdo()
    {
        var device = Read();
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.DefaultValue = "0x02070191";
        var first = objects[0x1A00].SubObjects;
        first[0].DefaultValue = "1";
        first[1].DefaultValue = "0x60000108";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        type.DefaultValue = "0x01050191";
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1801", "0x1A01");
        objects[0x1801] = new();
        objects[0x1A01] = new();
        objects[0x1A01].SubObjects[0] = new() { DefaultValue = "1" };
        objects[0x1A01].SubObjects[1] = new() { DefaultValue = "0x64010110" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }

    [Fact]
    public void SecondDevice_OffsetsAxesAndGroupsIndependentlyOfPdoNumbers()
    {
        var device = Read(3);
        var objects = device.ObjectDictionary.Objects;
        var slots = objects[0x1000].SubObjects;
        slots[0].DefaultValue = "2";
        slots[2] = slots[1];
        slots[1] = new() { DefaultValue = "1", DataType = 7 };
        foreach (var index in objects.Keys.Where(i => i >= 0x1400).ToArray())
        {
            var obj = objects[index];
            objects.Remove(index);
            objects[(ushort)(index + (index >= 0x6000 ? 0x800 : 0x40))] = obj;
            if (index is 0x1600 or 0x1A00)
                foreach (var pair in obj.SubObjects.Where(p => p.Key > 0))
                    pair.Value.DefaultValue = $"0x{Convert.ToUInt32(pair.Value.DefaultValue, 16) + 0x08000000:X8}";
        }
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x1A40].SubObjects[5].DefaultValue = "0x60000108";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A40:05");
        objects.Remove(0x1030);
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfileUnsupported)
            .And.NotContain(i => i.Code == FdProfile);
    }
}
