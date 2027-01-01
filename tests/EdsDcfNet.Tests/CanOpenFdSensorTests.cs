namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdSensorTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static string Xml(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc"));

    [Theory]
    [InlineData("Encoder", "0x60040020")]
    [InlineData("Slope", "0x60100010")]
    public void FactoryOnly_IgnoresTrailingEntriesAndAllowsRemapping(string name, string first)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name), new() { StrictParsing = true });
        device.DeviceInfo.Granularity = 8;
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        var objects = device.ObjectDictionary.Objects;
        var map = objects[0x1A00].SubObjects;
        map[3] = new() { DataType = 7, DefaultValue = "0" };
        objects[0x2200] = objects[name == "Encoder" ? (ushort)0x6004 : (ushort)0x6010];
        map[1].ParameterValue = name == "Encoder" ? "0x22000020" : "0x22000010";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile || i.Code == FdMapping);
        map[1].DefaultValue = "0x22000010";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Message.Contains(first));
        map[0].DefaultValue = "0";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:00");
    }

    [Theory]
    [InlineData("Encoder", "0x07010196", "0x00010196")]
    [InlineData("Slope", "0x0702019A", "0x0002019A")]
    public void FactorySelection_DoesNotFollowConfiguredType(string name, string vendor, string generic)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name));
        device.DeviceInfo.Granularity = 8;
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.DefaultValue = vendor;
        type.ParameterValue = generic;
        var entry = objects[0x1A00].SubObjects[1];
        entry.ParameterValue = entry.DefaultValue;
        objects[0x2200] = objects[name == "Encoder" ? (ushort)0x6004 : (ushort)0x6010];
        entry.DefaultValue = name == "Encoder" ? "0x22000020" : "0x22000010";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile || i.Code == FdMapping);
        type.DefaultValue = generic;
        type.ParameterValue = vendor;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i =>
            i.Code == FdProfile && i.Path == "0x1A00:01" && i.Message.Contains("Factory"));
    }

    [Theory]
    [InlineData("Encoder")]
    [InlineData("Slope")]
    public void ActualOnlyType_ChecksFactoryTargets(string name)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name));
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.ParameterValue = type.DefaultValue;
        type.DefaultValue = null;
        objects[0x1A00].SubObjects[1].DefaultValue = "0x22000010";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:01");
    }

    [Fact]
    public void Encoder_ChecksHighResolutionMultiSensorAndVendorPairs()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Encoder"));
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.DefaultValue = "0x000A0196";
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Message.Contains("0x60200120"));
        type.DefaultValue = "0x000B0196";
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x1A02");
        objects[0x1802] = objects[0x1801];
        var map = objects[0x1A02] = new() { DataType = 33, ObjectType = 9 };
        map.SubObjects[0] = new() { DataType = 5, DefaultValue = "1" };
        foreach (var target in new[] { "0x60080040", "0x60080140" })
        {
            map.SubObjects[1] = new() { DataType = 7, DefaultValue = target };
            CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == "0x1A02:01");
        }
        type.DefaultValue = "0x07010196";
        objects.Remove(0x1801);
        objects.Remove(0x1A01);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1801", "0x1A01");
    }

    [Theory]
    [InlineData("0x0102019A", "0x65110010", "0x60100010", "0x60200010")]
    [InlineData("0x0004019A", "0x61100020", "0x61200020")]
    [InlineData("0x0203019A", "0x61100020")]
    public void SecondDevice_OffsetsTargetsIndependently(string type, params string[] entries)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Slope"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[2] = new() { DataType = 7, DefaultValue = type };
        objects[0x1840] = objects[0x1800];
        var map = (objects[0x1A40] = new() { ObjectType = 9, DataType = 33 }).SubObjects;
        map[0] = new() { DataType = 5, DefaultValue = entries.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        for (byte i = 1; i <= entries.Length; i++)
            map[i] = new() { DataType = 7, DefaultValue = "0x" + (Convert.ToUInt32(entries[i - 1], 16) + 0x08000000).ToString("X8") };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path.StartsWith("0x1", StringComparison.Ordinal));
        map[1].DefaultValue = entries[0];
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x1A40:01");
    }

    [Fact]
    public void WideSlope_DefaultRequiresOneOfTheTwoDocumentedMaps()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Slope"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].DefaultValue = "0x0004019A";
        void Expect(string path) => CanOpenFile.Validate(device, Profiles)
            .Should().Contain(i => i.Code == FdProfile && i.Path == path);
        Expect("0x1A00:01");
        objects.Remove(0x1A00);
        objects.Remove(0x1800);
        Expect("0x1A01");
        objects[0x1801] = new() { ObjectType = 9, DataType = 32 };
        Expect("0x1A01");
        objects[0x1A01] = new() { ObjectType = 9, DataType = 33 };
        Expect("0x1A01:00");
    }

    [Theory]
    [InlineData("0x000B0196")]
    [InlineData("0x070B0196")]
    public void ConfiguredHighResolutionEncoder_RequiresThirdPairButLeavesFactoryContentsAlone(string type)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Encoder"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].ParameterValue = type;
        string[] ThirdPair() => CanOpenFile.Validate(device, Profiles)
            .Where(i => i.Code == FdProfile && (i.Path.StartsWith("0x1802", StringComparison.Ordinal) || i.Path.StartsWith("0x1A02", StringComparison.Ordinal)))
            .Select(i => i.Path).ToArray();
        ThirdPair().Should().BeEquivalentTo("0x1802", "0x1A02");
        objects[0x1802] = objects[0x1801];
        objects[0x1A02] = objects[0x1A01];
        ThirdPair().Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x0202019A")]
    [InlineData("0x0103019A")]
    public void Slope_UnspecifiedSpecialLayoutWarnsAndStillRequiresFirstPair(string type)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Slope"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].DefaultValue = type;
        var issues = CanOpenFile.Validate(device, Profiles);
        issues.Should().NotContain(i => i.Code == FdProfile && i.Path == "0x1000:01");
        issues.Should().ContainSingle(i => i.Code == FdProfileUnsupported && i.Severity == ValidationSeverity.Warning);
        objects.Remove(0x1A00);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00");
    }

    [Fact]
    public void Slope_ExemptsVendorContentsAndRequiresFirstPair()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Slope"));
        var type = device.ObjectDictionary.Objects[0x1000].SubObjects[1];
        type.DefaultValue = "0x0702019A";
        var objects = device.ObjectDictionary.Objects;
        objects[0x1A00].SubObjects[1].DefaultValue = "0x60200010";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects.Remove(0x1A00);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00");
        objects.Remove(0x1800);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1800", "0x1A00");
    }
}
