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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KnownAxisModes_AreIndependentOfPdoCounts(bool remove)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var objects = device.ObjectDictionary.Objects;
        foreach (ushort index in new ushort[] { 0x1600, 0x1601, 0x1A00, 0x1A02 })
        {
            if (remove)
                objects.Remove(index);
            else
                objects[index].SubObjects[0].DefaultValue = "0";
        }
        objects[0x6860] = new() { DataType = 2, DefaultValue = "6", ParameterValue = "5" };
        objects[0x6D02] = new() { DataType = 7, DefaultValue = "0" };
        var findings = CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile && i.Path == "0x6860").ToArray();
        findings.Should().HaveCount(2);
        findings[0].Message.Should().StartWith("Reserved");
        findings[1].Message.Should().StartWith("Factory default.");
        objects[0x1000].SubObjects[2] = new() { DataType = 7, DefaultValue = "0x00010191" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == "0x6860");
    }

    [Theory]
    [InlineData("0x00020192")]
    [InlineData("0x00220192")]
    [InlineData("0x00420192")]
    public void OtherDriveLayouts_AreNotRejected(string selection)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter").Replace("0x00610192", selection));
        var findings = CanOpenFile.Validate(device, Profiles);
        findings.Should().NotContain(i => i.Code == FdProfile);
        findings.Should().ContainSingle(i => i.Code == FdProfileUnsupported && i.Path == "0x1000:01");
    }

    [Fact]
    public void ActualOnlyType_StillChecksFixedFactoryEntries()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inverter"));
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.ParameterValue = type.DefaultValue;
        type.DefaultValue = null;
        objects[0x1A00].SubObjects[3].DefaultValue = "0x60430010";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:03");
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
        foreach (var issue in issues.Where(i => i.Path.StartsWith("0x1A00", StringComparison.Ordinal)))
            issue.Message.Should().StartWith("Configured").And.NotContain("Factory default.");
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
        device.ObjectDictionary.Objects[0x6104] = new() { ObjectType = 7, DataType = 5, DefaultValue = "255" };
        device.ObjectDictionary.Objects[0x6106] = new() { ObjectType = 7, DataType = 7, DefaultValue = "0xFFFFFFFF" };
        Set(0x1600, "61020020", "60400010", "00050008", "607A0020", "60FF0020", "00060010", "60FE0120", "60720010");
        Set(0x1A00, "61030020", "60410010", "60610008", "61060020", "606C0020", "60770010", "60FD0020");
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        var map = device.ObjectDictionary.Objects[0x1600].SubObjects;
        map[2].DefaultValue = "0x00060010";
        map.Remove(3);
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1600:02", "0x1600:03");
    }

    [Fact]
    public void ContiguousAxes_ShareTheFirstPdoSetAndCheckEachMode()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var objects = device.ObjectDictionary.Objects;
        var types = objects[0x1000].SubObjects;
        types[0].DefaultValue = "2";
        types[2] = new() { DataType = 7, DefaultValue = "0x00660192" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x6860] = new() { DataType = 2, DefaultValue = "5" };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6860");
        types[2].DefaultValue = "0x00610192";
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().Contain(["0x1600:00", "0x1640", "0x1A40"]);
    }

    [Theory]
    [InlineData("Axes", 0x6502)]
    [InlineData("Axes", 0x6D02)]
    [InlineData("Inverter", 0x6502)]
    public void SupportedModes_AreRequiredPerAxis(string fixture, ushort index)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(fixture));
        var objects = device.ObjectDictionary.Objects;
        var path = $"0x{index:X4}";
        objects.Remove(index);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path);
        objects[index] = new() { ObjectType = 7, DataType = 6 };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path);
        objects[index].DataType = null;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == path);
    }

    [Theory]
    [InlineData("5", "Reserved")]
    [InlineData("3", "CiA 402 operating mode")]
    public void SingleAxisOverride_StillChecksConfiguredModesOnFactoryAxes(string mode, string message)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].ParameterValue = "0x00620192";
        objects[0x6860] = new() { DataType = 2, DefaultValue = "0", ParameterValue = mode };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i =>
            i.Code == FdProfile && i.Path == "0x6860" && i.Message.StartsWith(message, StringComparison.Ordinal));
        var edition = objects[0x1030].SubObjects[2];
        edition.ParameterValue = edition.DefaultValue;
        edition.DefaultValue = "0x19216110";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == "0x6860");
        edition.DefaultValue = edition.ParameterValue;
        objects[0x1000].SubObjects[2] = new() { DataType = 7, DefaultValue = "0x00010191" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Path == "0x6860");
    }

    [Fact]
    public void ActualOnlyDrive_UsesFactoryNeighboursForTheSharedPdoSet()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var types = device.ObjectDictionary.Objects[0x1000].SubObjects;
        types[1].ParameterValue = types[1].DefaultValue;
        types[1].DefaultValue = null;
        types[2] = new() { DataType = 7, DefaultValue = "0x00010191", ParameterValue = "0x00660192" };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1600:00");
        types[2].DefaultValue = "0x00660192";
        types[2].ParameterValue = "0x00010191";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }

    [Fact]
    public void EightDeclaredAxes_RequireEightModeMasksEvenWithShortMappings()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var objects = device.ObjectDictionary.Objects;
        var types = objects[0x1000].SubObjects;
        types[0].DefaultValue = "8";
        for (byte key = 2; key <= 8; key++)
        {
            types[key] = new() { DataType = 7, DefaultValue = "0x00660192" };
            objects[(ushort)(0x6502 + (key - 1) * 0x800)] = new() { ObjectType = 7, DataType = 7 };
        }
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x9D02].ObjectType = 9;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x9D02");
    }

    [Fact]
    public void Axes_StopAtTheNextImplementedLogicalDevice()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Axes"));
        var types = device.ObjectDictionary.Objects[0x1000].SubObjects;
        types[0].DefaultValue = "2";
        types[2] = new() { DataType = 7, DefaultValue = "1" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        types[2].DefaultValue = "0x00010191";
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().Contain(["0x1600:00", "0x1601:00", "0x1A00:00", "0x1A02:00"]);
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
