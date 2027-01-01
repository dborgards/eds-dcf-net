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
        versions[2] = new() { DataType = 7, DefaultValue = "0x19640110", FdAccess = versions[1].FdAccess };
        versions[3] = new() { DataType = 7, DefaultValue = "0x19A40110", FdAccess = versions[1].FdAccess };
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
            .Should().BeEquivalentTo("0x1400", "0x1600", "0x6200", "0x1401", "0x1601", "0x6411", "0x1801", "0x1A01", "0x6401");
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
    [InlineData("0x818F0191", false)]
    [InlineData("0x07820191", false)]
    public void IoSelection_RespectsManufacturerMappingAndReservedBits(string word, bool invalid)
    {
        var model = CanOpenFile.Xdc.ReadString(Inputs.Replace("0x00010191", word));
        CanOpenFile.Validate(model).Should().BeEmpty();
        CanOpenFile.Validate(model, Profiles).Count(i => i.Code == FdProfile).Should().Be(invalid ? 1 : 0);
    }
}
