namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdDriveTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static string Xml(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc"));

    [Theory]
    [InlineData("Axes")]
    [InlineData("Inverter")]
    public void StrictFixture_ValidatesAndRoundTrips(string name)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name), new() { StrictParsing = true });
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        var output = CanOpenFile.Xdc.WriteToString(device, CanOpenWriteOptions.Validated);
        CanOpenFile.Validate(CanOpenFile.Xdc.ReadString(output), Profiles).Should().BeEmpty();
    }

    [Fact]
    public void DriveSelection_RequiresPartSixAndAnUnambiguousEdition()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes").Replace("0x00660192", "0x00630192"));
        var versions = device.ObjectDictionary.Objects[0x1030].SubObjects;
        versions[0].DefaultValue = "3";
        versions[3] = new() { DataType = 7, DefaultValue = "0x19212100" };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1000:01");
        versions[3].DefaultValue = "0x19216110";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        versions[2].DefaultValue = versions[3].DefaultValue = "0x19240100";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankOverrides_UseTheFixedFactoryCountAndTarget(string blank)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter"));
        var map = device.ObjectDictionary.Objects[0x1A00].SubObjects;
        map[0].ParameterValue = map[1].ParameterValue = blank;
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile || i.Code == FdMapping);
    }

    [Theory]
    [InlineData("5", "16", true)]
    [InlineData("14", "16", false)]
    [InlineData("15", "8192", false)]
    [InlineData("16", "16384", false)]
    [InlineData("16", "32768", true)]
    [InlineData("17", "65536", true)]
    [InlineData("127", "0", true)]
    [InlineData("0", "0", false)]
    [InlineData("-1", "0", false)]
    public void Mode_UsesTheDeclaredSupportBit(string mode, string mask, bool invalid)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x6060].DefaultValue = mode;
        objects[0x6502].DefaultValue = mask;
        CanOpenFile.Validate(device, Profiles).Any(i => i.Code == FdProfile && i.Path == "0x6060").Should().Be(invalid);
    }

    [Fact]
    public void FixedLayout_RequiresFactoryCountButAcceptsMatchingOverrides()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter"));
        var objects = device.ObjectDictionary.Objects;
        var entries = objects[0x1A00].SubObjects;
        entries[0].ParameterValue = "4";
        entries[1].ParameterValue = entries[1].DefaultValue;
        objects.Remove(0x6502);
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        entries.Remove(0);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:00");
    }

    [Theory]
    [InlineData("Axes", "0x00620192")]
    [InlineData("Inverter", "0x00660192")]
    public void ConfiguredType_DoesNotReselectTheFactoryTemplate(string file, string configured)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(file));
        device.ObjectDictionary.Objects[0x1000].SubObjects[1].ParameterValue = configured;
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile || i.Code == FdMapping);
    }

    [Fact]
    public void Converter_ChecksBothModesAndFixedEntries()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x6060].DefaultValue = "1";
        objects[0x6060].ParameterValue = "2";
        var entries = objects[0x1A00].SubObjects;
        entries[0].ParameterValue = "3";
        entries[3].ParameterValue = "0x60430010";
        entries[5] = entries[3];
        var issues = CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).ToList();
        issues.Select(i => i.Path).Should().BeEquivalentTo("0x6060", "0x1A00:00", "0x1A00:03");
        issues.Single(i => i.Path == "0x6060").Message.Should().Contain("Factory");
        entries[0].DefaultValue = "5";
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Message.Contains("4 active"));
        objects.Remove(0x1400);
        objects.Remove(0x1600);
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x1400");
    }

    [Theory]
    [InlineData("0x00620192")]
    [InlineData("0x00640192")]
    public void ServoAndStepper_AllowOnlySpecifiedSubstitutions(string word)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter").Replace("0x00610192", word));
        void Set(ushort index, params string[] entries)
        {
            var map = device.ObjectDictionary.Objects[index].SubObjects;
            map[0].DefaultValue = entries.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (byte i = 1; i <= entries.Length; i++)
                map[i] = new() { DataType = 7, DefaultValue = "0x" + entries[i - 1] };
        }
        Set(0x1600, "61020020", "60400010", "00050008", "607A0020", "60FF0020", "00060010", "60FE0120", "60720010");
        Set(0x1A00, "61030020", "60410010", "60610008", "61060020", "606C0020", "60770010", "60FD0020");
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        var map = device.ObjectDictionary.Objects[0x1600].SubObjects;
        map[2].DefaultValue = "0x00060010";
        map.Remove(3);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1600:02", "0x1600:03");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("3")]
    [InlineData("18")]
    [InlineData(null)]
    public void Axes_RejectInvalidGroups(string? count)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1601].SubObjects[0].DefaultValue = count;
        objects[0x1A02].SubObjects[4].DefaultValue = "0x606C0020";
        objects.Remove(0x1600);
        objects[0x1602] = objects[0x1601];
        objects[0x1A01] = objects[0x1A02];
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().Contain(["0x1600", "0x1601:00", "0x1A02:04"]);
    }
}
