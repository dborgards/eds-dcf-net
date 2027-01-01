namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdHydraulicTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static string Xml(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc"));

    [Theory]
    [InlineData("HydraulicDrive")]
    [InlineData("Valve")]
    public void StrictExamples_RequireMatchingBaseAndMappingEditions(string name)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name), new() { StrictParsing = true });
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        var copy = CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(device, CanOpenWriteOptions.Validated));
        CanOpenFile.Validate(copy, Profiles).Should().BeEmpty();
        var versions = device.ObjectDictionary.Objects[0x1030].SubObjects;
        versions[2].DefaultValue = "0x19800300";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        versions[2].DefaultValue = "0x19820100";
        versions[4] = new() { DataType = 7, DefaultValue = "0x19820110" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfileUnsupported);
        versions[0].DefaultValue = "4";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
    }

    [Theory]
    [InlineData("0x00800198", "2", "0x1000:01")]
    [InlineData("0xA0800198", "2", "0x1000:01")]
    [InlineData("0x20800198", "7", "0x6043")]
    [InlineData("0x20800198", "16", "0x6043")]
    [InlineData("0x40800198", "2", "0x6309")]
    [InlineData("0x21000198", "4", "0x6381")]
    [InlineData("0x41000198", "3", "0x6389")]
    [InlineData("0x22000198", "5", "0x640E")]
    [InlineData("0x40010198", "6", "0x6480")]
    [InlineData("0x40040198", "8", "0x6580")]
    [InlineData("0x40080198", "9", "0x6600")]
    [InlineData("0x24000198", "13", "0x6700")]
    [InlineData("0x48000198", "14", "0x6709")]
    [InlineData("0x30000198", "15", "0x6781")]
    public void Mode_SelectsRequiredObjects(string word, string mode, string expected)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve").Replace("0x20800198", word));
        device.ObjectDictionary.Objects[0x6043].DefaultValue = mode;
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == expected);
    }

    [Theory]
    [InlineData("0x20800198", 0)]
    [InlineData("0x40800198", 2)]
    [InlineData("0x60800198", 2)]
    public void WideWords_FollowResolution(string word, int errors)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve").Replace("0x20800198", word));
        device.ObjectDictionary.Objects.Remove(0x6044);
        device.ObjectDictionary.Objects.Remove(0x6045);
        CanOpenFile.Validate(device, Profiles).Count(i => i.Code == FdProfile && (i.Path == "0x6044" || i.Path == "0x6045"))
            .Should().Be(errors);
    }

    [Theory]
    [InlineData("0x20800198", "1")]
    [InlineData("0x21000198", "3")]
    [InlineData("0x42000198", "5")]
    [InlineData("0x20800198", null)]
    [InlineData("0x20800198", "-1")]
    public void NoClosedLoopFeedback_IsInferredForOtherModes(string word, string? mode)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve").Replace("0x20800198", word));
        var objects = device.ObjectDictionary.Objects;
        objects[0x6043].DefaultValue = mode;
        objects.Remove(0x6301);
        objects[0x6380] = objects[0x6300];
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }

    [Theory]
    [InlineData("Valve", 2, 0x6300, 0xC4)]
    [InlineData("HydraulicDrive", 3, 0x6500, 0x105)]
    [InlineData("Valve", 8, 0x6300, 0x244)]
    public void ProcessRecords_UseTheLogicalDeviceTypeRange(string name, byte slot, ushort process, ushort expected)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name));
        var objects = device.ObjectDictionary.Objects;
        var source = CanOpenFile.Xdc.ReadString(Xml(name)).ObjectDictionary.Objects;
        objects[0x1000].SubObjects[0].DefaultValue = "2";
        objects[0x1000].SubObjects[slot] = source[0x1000].SubObjects[1];
        var offset = (slot - 1) * 0x800;
        foreach (var pair in source.Where(p => p.Key >= 0x6000))
            objects[(ushort)(pair.Key + offset)] = pair.Value;
        var path = $"0x{process + offset:X4}";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path);
        source[process].DataType = source[(ushort)(process + 1)].DataType = expected;
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        source[process].SubObjects[1].DataType = 7;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path + ":01");
    }

    [Fact]
    public void InvalidObjects_ReportTheBrokenLevel()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x6040].ObjectType = 9;
        objects[0x6041].DataType = 4;
        objects[0x6300].ObjectType = 7;
        objects[0x6301].SubObjects.Remove(1);
        objects[0x1600].SubObjects.Remove(0);
        objects[0x1A00].SubObjects.Remove(2);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x6040", "0x6041", "0x6300", "0x6301:01");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("16")]
    public void ActualOnlyType_ConfiguredModeDoesNotReplaceTheFactoryMode(string mode)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve"));
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.ParameterValue = type.DefaultValue;
        type.DefaultValue = null;
        var edition = objects[0x1030].SubObjects[3];
        edition.ParameterValue = edition.DefaultValue;
        edition.DefaultValue = null;
        objects[0x6043].ParameterValue = mode;
        objects[0x1A00].SubObjects[2].DefaultValue = "0x63000110";
        var issues = CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).ToList();
        issues.Should().ContainSingle(i => i.Path == "0x1A00:02" && i.Message.StartsWith("Factory default."));
        issues.Any(i => i.Path == "0x6043").Should().Be(mode == "16");
    }

    [Theory]
    [InlineData(0, "3", "2")]
    [InlineData(2, "0x19820100", "0x19820110")]
    [InlineData(3, "0x19840110", "0x19840100")]
    public void ActualOnlyType_HonoursFactoryEditionAndActiveCount(byte key, string supported, string unsupported)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve"));
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.ParameterValue = type.DefaultValue;
        type.DefaultValue = null;
        objects[0x1A00].SubObjects[2].DefaultValue = "0x63000110";
        var edition = objects[0x1030].SubObjects[key];
        edition.ParameterValue = unsupported;
        var issues = CanOpenFile.Validate(device, Profiles);
        issues.Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        issues.Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:02");

        edition.DefaultValue = unsupported;
        edition.ParameterValue = supported;
        issues = CanOpenFile.Validate(device, Profiles);
        issues.Should().ContainSingle(i => i.Code == FdProfileUnsupported && i.Message.StartsWith("Factory default."));
        issues.Should().NotContain(i => i.Code == FdProfile && i.Path == "0x1A00:02");
    }

    [Fact]
    public void ActualOnlyType_StillChecksFactoryDirection()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve"));
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.ParameterValue = type.DefaultValue;
        type.DefaultValue = "";
        objects[0x1600].SubObjects[2].DefaultValue = "0x63010110";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1600:02");
    }

    [Fact]
    public void Map_UsesOnlyActiveFactoryFamilies()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Valve"));
        var objects = device.ObjectDictionary.Objects;
        var entries = objects[0x1A00].SubObjects;
        entries[2].DefaultValue = "0x63000110";
        entries[2].ParameterValue = "0x63010110";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:02");
        entries[0].DefaultValue = "1";
        entries[0].ParameterValue = "2";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        entries[0].DefaultValue = "2";
        entries[2].DefaultValue = "0x20000110";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        device.DeviceInfo.Fd!.DeviceClass = "modular";
        entries[2].DefaultValue = "0x63000110";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x6300].SubObjects[1].DataType = 4;
        objects[0x6301].DataType = 0x85;
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x6300:01", "0x6301");
        objects[0x6043].DefaultValue = "0";
        // Optional declarations still have a fixed shape in vendor modes.
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x6300:01", "0x6301");
        objects[0x6300].SubObjects[1].DataType = 3;
        objects[0x6301].DataType = 0x84;
        objects.Remove(0x6043);
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }
}
