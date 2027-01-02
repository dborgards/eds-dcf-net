namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdProfileAuditTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static string Xml(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc"));

    [Theory]
    [InlineData("Encoder", 0x6000, "rw/no")]
    [InlineData("Encoder", 0x6004, "ro/t")]
    [InlineData("Slope", 0x6020, "ro/t")]
    [InlineData("Valve", 0x6040, "rw/tr")]
    [InlineData("HydraulicDrive", 0x6041, "ro/t")]
    [InlineData("Inverter", 0x6102, "rw/r")]
    [InlineData("Inverter", 0x6103, "ro/t")]
    public void ScalarRights_ApplyEvenOutsideActiveMaps(string name, ushort index, string expected)
    {
        var model = CanOpenFile.Xdc.ReadString(Xml(name));
        CanOpenFile.Validate(model, Profiles).Should().BeEmpty();
        var obj = model.ObjectDictionary.Objects[index];
        var original = obj.FdAccess!;
        foreach (var changed in new[] { original with { Usdo = UsdoAccess.WriteOnly }, original with
            { Pdo = original.Pdo == ProcessDataAccess.None ? ProcessDataAccess.Receive : ProcessDataAccess.None } })
        {
            obj.FdAccess = changed;
            CanOpenFile.Validate(model).Should().NotContain(i => i.Code == FdProfile);
            var issue = CanOpenFile.Validate(model, Profiles).Should().ContainSingle(i => i.Code == FdProfile).Which;
            issue.Path.Should().Be($"0x{index:X4}");
            issue.Message.Should().Contain(expected);
        }
    }

    [Theory]
    [InlineData("Encoder", "0x19620100", "0x19620110")]
    [InlineData("Encoder", "0x19620110", "0x19620200")]
    [InlineData("Slope", "0x19A20110", "0x19A20100")]
    public void BaseEditions_RespectActiveCountAndBothViews(string name, string known, string conflict)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml(name));
        var versions = device.ObjectDictionary.Objects[0x1030].SubObjects;
        versions[3] = new() { DataType = 7, DefaultValue = known, FdAccess = versions[2].FdAccess };
        versions[4] = new() { DataType = 7, DefaultValue = conflict, FdAccess = versions[2].FdAccess };
        versions[0].DefaultValue = "3";
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfileUnsupported);
        versions[0].ParameterValue = "4";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        versions[0].DefaultValue = "4";
        versions[0].ParameterValue = "3";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported)
            .Which.Message.Should().StartWith("Factory default.");
        versions.Remove(4);
        versions[0].DefaultValue = "3";
        versions[3].DefaultValue = "0x19620200";
        versions[3].ParameterValue = "0x19A20200";
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
    }

    [Theory]
    [InlineData(7, "0x6008")]
    [InlineData(8, "0x6008:01")]
    [InlineData(9, "0x6008:01")]
    public void HighResolutionPosition_UsesMappedElementRights(byte kind, string path)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Encoder"));
        var obj = device.ObjectDictionary.Objects[0x6008] = new() { ObjectType = kind, DataType = 0x1B };
        CanOpenFile.Validate(device, Profiles).Should().NotContain(i => i.Code == FdProfile && i.Message.Contains("ro/t"));
        foreach (var rights in new CanOpenFdAccess[] { new(UsdoAccess.ReadWrite, ProcessDataAccess.Transmit),
            new(UsdoAccess.ReadOnly, ProcessDataAccess.None), new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit) })
        {
            if (kind == 7)
                obj.FdAccess = rights;
            else
                obj.SubObjects[1] = new() { DataType = 0x1B, FdAccess = rights };
            CanOpenFile.Validate(device, Profiles).Any(i => i.Code == FdProfile && i.Path == path && i.Message.Contains("ro/t"))
                .Should().Be(rights.Usdo != UsdoAccess.ReadOnly || rights.Pdo != ProcessDataAccess.Transmit);
        }
    }

    [Fact]
    public void SecondDevice_ValidatesOptionalSlopeAtShiftedAddress()
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Slope"));
        var objects = device.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[2] = new() { DataType = 7, DefaultValue = "0x0001019A" };
        objects[0x6920] = new() { ObjectType = 7, DataType = 4, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.Transmit) };
        CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x6920");
    }

    [Theory]
    [InlineData("0", "1", false)]
    [InlineData("2", "0", true)]
    [InlineData("1", "255", true)]
    public void AnalogEnable_ChecksBothViews(string initial, string actual, bool invalid)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Inputs").Replace("0x00010191", "0x00840191"));
        device.ObjectDictionary.Objects[0x64A3] = new() { ObjectType = 7, DataType = 5, DefaultValue = initial, ParameterValue = actual };
        CanOpenFile.Validate(device, Profiles).Any(i => i.Code == FdProfile && i.Path == "0x64A3").Should().Be(invalid);
    }

    [Theory]
    [InlineData(0x6000, "1001", "1000")]
    [InlineData(0x6000, "1", "0")]
    [InlineData(0x6000, "10", "2")]
    [InlineData(0x6000, "65535", "100")]
    [InlineData(0x6011, "4", "0xE3")]
    [InlineData(0x6021, "0xE3", "8")]
    [InlineData(0x6111, "16", "3")]
    [InlineData(0x6121, "0", "0x1C")]
    public void SlopeValues_CheckBothViewsIncludingOptionalAxes(ushort index, string initial, string actual)
    {
        var device = CanOpenFile.Xdc.ReadString(Xml("Slope"));
        var objects = device.ObjectDictionary.Objects;
        if (!objects.ContainsKey(index))
            objects[index] = new() { Index = index, ObjectType = 7, DataType = 5, ParameterName = "Axis",
                FdAccess = objects[0x6011].FdAccess };
        var item = objects[index];
        item.DefaultValue = initial;
        item.ParameterValue = actual;
        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdProfile);
        var issue = CanOpenFile.Validate(device, Profiles).Should().ContainSingle(i => i.Code == FdProfile).Which;
        issue.Path.Should().Be($"0x{index:X4}");
        issue.Message.Should().Contain("CiA 410-B");
        item.DefaultValue = index == 0x6000 ? "1" : "0xE3";
        item.ParameterValue = index == 0x6000 ? "1000" : "3";
        CanOpenFile.Validate(device, Profiles).Should().BeEmpty();
    }
}
