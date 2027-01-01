namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdIoTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static string Inputs => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Inputs.xdc"));

    internal static void DeclareProfiles(ObjectDictionary dictionary)
    {
        var versions = dictionary.Objects[0x1030].SubObjects;
        versions[0].DefaultValue = "3";
        versions[2] = new() { DataType = 7, DefaultValue = "0x19640110", FdAccess = versions[0].FdAccess };
        versions[3] = new() { DataType = 7, DefaultValue = "0x19A40110", FdAccess = versions[0].FdAccess };
    }

    [Fact]
    public void SecondDevice_UsesSeparateCommunicationAndApplicationOffsets()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var objects = device.ObjectDictionary.Objects;
        var slots = objects[0x1000].SubObjects;
        slots[0].DefaultValue = "2";
        slots[2] = new() { DataType = 7, DefaultValue = "0x00020191", FdAccess = slots[1].FdAccess };
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1440", "0x1640", "0x6A00");
        objects[0x1440] = new() { ObjectType = 9, DataType = 0x20 };
        objects[0x1640] = new() { ObjectType = 9, DataType = 0x21 };
        objects[0x6A00] = new() { ObjectType = 8, DataType = 5 };
        objects[0x6A00].SubObjects[0] = objects[0x6000].SubObjects[0];
        objects[0x6A00].SubObjects[1] = new() { DataType = 5, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Receive) };
        var map = objects[0x1640].SubObjects;
        map[0] = new() { DataType = 5, DefaultValue = "1" };
        map[1] = new() { DataType = 7, DefaultValue = "0x6A000108" };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        map[1].DefaultValue = "0x62000108";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1640:01");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ActualOnlyDeclaration_StillSelectsFactoryMap(string? missing)
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var objects = device.ObjectDictionary.Objects;
        var type = objects[0x1000].SubObjects[1];
        type.ParameterValue = type.DefaultValue;
        type.DefaultValue = missing;
        objects[0x1A00].SubObjects[1].DefaultValue = "0x60000208";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:01");
    }

    [Fact]
    public void ConfiguredGenericSelection_DoesNotConstrainTheVendorFactoryMap()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        device.DeviceInfo.Granularity = 8;
        var objects = device.ObjectDictionary.Objects;
        objects[0x2000] = objects[0x6000];
        var type = objects[0x1000].SubObjects[1];
        type.DefaultValue = "0x00810191";
        type.ParameterValue = "0x00010191";
        var entry = objects[0x1A00].SubObjects[1];
        entry.DefaultValue = "0x20000108";
        entry.ParameterValue = "0x60000108";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile || i.Code == FdMapping);
        type.DefaultValue = type.ParameterValue;
        type.ParameterValue = "0x00810191";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i =>
            i.Code == FdProfile && i.Path == "0x1A00:01" && i.Message.Contains("Factory"));
    }

    [Fact]
    public void FactoryMap_RequiresProfileTargetEvenWhenConfiguredDifferently()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var objects = device.ObjectDictionary.Objects;
        var map = objects[0x1A00].SubObjects;
        objects[0x2000] = objects[0x6000];
        map[1].ParameterValue = "0x20000108";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        map[1].ParameterValue = "0x60000108";
        map[1].DefaultValue = "0x20000108";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:01");
        map[1].DefaultValue = "0x60000108";
        map[0].DefaultValue = "2";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:02");
        foreach (var count in new string?[] { "0", "65", null })
        {
            map[0].DefaultValue = count;
            CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:00");
        }
        map.Remove(0);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A00:00");
    }

    [Theory]
    [InlineData("1", "2", false)]
    [InlineData("2", "1", true)]
    public void Profile_UsesFactoryCountForTrailingEntries(string factory, string configured, bool invalid)
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        device.DeviceInfo.Granularity = 8;
        var objects = device.ObjectDictionary.Objects;
        objects[0x2000] = objects[0x6000];
        var map = objects[0x1A00].SubObjects;
        map[0].DefaultValue = factory;
        map[0].ParameterValue = configured;
        map[2] = new() { DataType = 7, DefaultValue = "0x20000108", FdAccess = map[1].FdAccess };
        var issues = CanOpenFile.Validate(device, Profiles);
        issues.Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().Equal(invalid ? new[] { "0x1A00:02" } : Array.Empty<string>());
        issues.Should().NotContain(i => i.Code == FdMapping);
    }

    [Theory]
    [InlineData(7, null)]
    [InlineData(7, 6)]
    [InlineData(8, 5)]
    public void AnalogEnable_RequiresUnsignedByteVariable(byte code, int? type)
    {
        var model = CanOpenFile.Xdc.ReadString(Inputs.Replace("0x00010191", "0x00840191"));
        model.ObjectDictionary.Objects[0x64A3] = new() { ObjectType = code, DataType = (ushort?)type };
        CanOpenFile.Validate(model, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x64A3");
    }

    [Fact]
    public void ArrayAndElementTypesAndCountPermissions_AreIndependent()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var array = device.ObjectDictionary.Objects[0x6000];
        var count = array.SubObjects[0];
        array.DataType = null;
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6000");
        array.DataType = array.SubObjects[1].DataType = count.DataType = 6;
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x6000", "0x6000:00", "0x6000:01");

        array.DataType = array.SubObjects[1].DataType = count.DataType = 5;
        foreach (var access in new CanOpenFdAccess[]
        {
            new(UsdoAccess.ReadWrite, ProcessDataAccess.None),
            new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit),
            new(null, ProcessDataAccess.None),
            new(UsdoAccess.ReadOnly, null)
        })
        {
            count.FdAccess = access;
            CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6000:00");
        }
        array.SubObjects[1].FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Transmit);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6000:01");
    }

    [Fact]
    public void AnalogInputs_Require16BitMapping()
    {
        var model = CanOpenFile.Xdc.ReadString(Inputs.Replace("0x00010191", "0x00040191")
            .Replace("1800", "1801").Replace("1A00", "1A01").Replace("6000", "6401"));
        var array = model.ObjectDictionary.Objects[0x6401];
        array.DataType = array.SubObjects[1].DataType = CanOpenDataType.Integer16;
        model.ObjectDictionary.Objects[0x64A3] = new() { ObjectType = 7, DataType = 5 };
        var entry = model.ObjectDictionary.Objects[0x1A01].SubObjects[1];
        CanOpenFile.Validate(model, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1A01:01");
        entry.DefaultValue = "0x64010110";
        CanOpenFile.Validate(model, Profiles).Should().NotContain(i => i.Code == FdProfile);
        CanOpenFile.Validate(model, new() { FdProfileOverride = 408 }).Should()
            .ContainSingle(i => i.Code == FdProfileUnsupported).Which.Message.Should().Contain("1030h");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("255")]
    public void ChannelCount_MustBePresentAndInRange(string? count)
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var data = device.ObjectDictionary.Objects[0x6000].SubObjects;
        if (count == null)
            data.Remove(0);
        else
            data[0].DefaultValue = count;
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x6000:00");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ChannelCount_UsesTheOnlyDeclaredValue(string? missing)
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var objects = device.ObjectDictionary.Objects;
        var count = objects[0x6000].SubObjects[0];
        count.ParameterValue = count.DefaultValue;
        count.DefaultValue = missing;
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        count.ParameterValue = "0";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6000:00");
        count.ParameterValue = "1";
        count.DefaultValue = "0";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i =>
            i.Code == FdProfile && i.Path == "0x6000:00" && i.Message.StartsWith("Factory default."));
    }

    [Fact]
    public void ChannelCount_ChecksAllElementsAndActiveTargets()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var objects = device.ObjectDictionary.Objects;
        var data = objects[0x6000].SubObjects;
        var map = objects[0x1A00].SubObjects;
        map[0].DefaultValue = "2";
        map[2] = new() { DataType = 7, DefaultValue = "0x60000208" };
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x1A00:02");
        data[0].DefaultValue = "254";
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x6000:FE");
        for (byte i = 2; i <= 254; i++)
            data[i] = data[1];
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        data[0].ParameterValue = "1";
        CanOpenFile.Validate(device, Profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x6000:02");
    }

    [Fact]
    public void AnalogOutput_ManufacturerMappingStillChecksDataAndBaseEdition()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs.Replace("0x00010191", "0x00880191"));
        var objects = device.ObjectDictionary.Objects;
        var versions = objects[0x1030].SubObjects;
        versions[0].DefaultValue = "3";
        versions[3] = new() { DataType = 7, DefaultValue = "0x19120100" };
        var output = objects[0x6411] = new() { DataType = 3, ObjectType = 8 };
        output.SubObjects[0] = new() { DataType = 5, DefaultValue = "1", FdAccess = objects[0x6000].SubObjects[0].FdAccess };
        var channel = output.SubObjects[1] = new() { DataType = 3, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Receive) };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile || i.Code == FdProfileUnsupported);
        channel.FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Transmit);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6411:01");
        output.SubObjects[0].FdAccess = null;
        channel.FdAccess = null;
        output.ObjectType = 9;
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Should().HaveCount(3);
        versions[3].DefaultValue = "0x19120110";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
    }

    [Fact]
    public void DigitalInputs_CheckDefaultMappingAndProfileVersion()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs, new() { StrictParsing = true });
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
        var objects = device.ObjectDictionary.Objects;
        objects[0x1030].SubObjects[0].DefaultValue = "3";
        objects[0x1030].SubObjects[3] = new() { DataType = 7, DefaultValue = "0x19140110" };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        objects[0x1030].SubObjects[3].DefaultValue = null;
        objects[0x1000].SubObjects[1].ParameterValue = "0x000F0191";
        CanOpenFile.Validate(device, Profiles).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1400", "0x1600", "0x6200", "0x1401", "0x1601", "0x6411", "0x1801", "0x1A01", "0x6401", "0x64A3");
        objects[0x1030].SubObjects[2].ParameterValue = "0x19100300";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects.Remove(0x1030);
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
    }

    [Fact]
    public void InvalidVersionTable_CannotEnableChecks()
    {
        var device = CanOpenFile.Xdc.ReadString(Inputs);
        var table = device.ObjectDictionary.Objects[0x1030];
        void Unchecked() => CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        table.ObjectType = 9;
        Unchecked();
        table.ObjectType = 8;
        table.DataType = 6;
        Unchecked();
        table.DataType = 7;
        table.SubObjects[2].DataType = 6;
        Unchecked();
        table.SubObjects[2].DataType = 7;
        table.SubObjects[3] = table.SubObjects[2];
        table.SubObjects.Remove(2);
        Unchecked();
        foreach (var limit in new string?[] { null, "1", "255" })
        {
            table.SubObjects[0].DefaultValue = limit;
            Unchecked();
        }
        table.SubObjects.Remove(0);
        Unchecked();
    }

    [Theory]
    [InlineData("0x19100300")]
    [InlineData("0x19120100")]
    [InlineData("0x19141100")]
    [InlineData("0x19140200")]
    public void OtherPartsOrEditions_AreUnchecked(string version)
    {
        var model = CanOpenFile.Xdc.ReadString(Inputs.Replace("0x19140100", version).Replace("0x00010191", "0x00000191"));
        CanOpenFile.Validate(model, Profiles).Should().ContainSingle().Which.Code.Should().Be(FdProfileUnsupported);
    }

    [Theory]
    [InlineData("0x00000191", true)]
    [InlineData("0x00110191", true)]
    [InlineData("0x08010191", true)]
    [InlineData("0x80010191", true)]
    [InlineData("0x81810191", false)]
    [InlineData("0x07810191", false)]
    public void IoSelection_RespectsManufacturerMappingAndReservedBits(string word, bool invalid)
    {
        var model = CanOpenFile.Xdc.ReadString(Inputs.Replace("0x00010191", word));
        CanOpenFile.Validate(model).Should().BeEmpty();
        CanOpenFile.Validate(model, Profiles).Count(i => i.Code == FdProfile).Should().Be(invalid ? 1 : 0);
    }
}
