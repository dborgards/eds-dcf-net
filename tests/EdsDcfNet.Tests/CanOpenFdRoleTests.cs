namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdRoleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeclaredRoles_RequireCorrectObjects(bool compatibility)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenValidationOptions.TryParseFdRoles("sync-producer,sync-consumer, TIME,emcy-producer,nmt-manager", out var roles).Should().BeTrue();
        var options = new CanOpenValidationOptions { FdRoles = roles, FdCompatibility = compatibility };
        ushort[] required = { 0x1005, 0x1006, 0x1012, 0x1014, 0x1F80 };
        CanOpenFile.Validate(eds, options).Where(i => i.Code == FdMandatory).Select(i => i.Path)
            .Should().BeEquivalentTo(required.Select(n => $"0x{n:X4}"));
        foreach (var index in required)
            eds.ObjectDictionary.Objects[index] = new() { ObjectType = 7, DataType = 7 };
        CanOpenFile.Validate(eds, options).Should().NotContain(i => i.Code == FdMandatory || i.Code == FdType);
        eds.ObjectDictionary.Objects[0x1012].DataType = 5;
        eds.ObjectDictionary.Objects[0x1014].ObjectType = 8;
        CanOpenFile.Validate(eds, options).Count(i => i.Code == FdType).Should().Be(2);
    }

    [Theory]
    [InlineData("0xC0000080", "128")]
    [InlineData("128", "0x40000080")]
    public void ExplicitSettings_DeclareProducerAndManager(string factory, string actual)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.CANopenManager = true;
        device.ObjectDictionary.Objects[0x1005] = new() { DataType = 7, DefaultValue = factory, ParameterValue = actual };
        CanOpenFile.Validate(device).Where(i => i.Code == FdMandatory).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1006", "0x1F80");
    }

    [Fact]
    public void OptionalObjects_DoNotDeclareServices()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        foreach (ushort index in new ushort[] { 0x1013, 0x1015, 0x1028, 0x1005 })
            eds.ObjectDictionary.Objects[index] = new() { ObjectType = 7, DataType = 7, DefaultValue = "128" };
        var options = new CanOpenValidationOptions { FdRoles = CanOpenFdRoles.SyncConsumer };
        CanOpenFile.Validate(eds, options).Should().NotContain(i => i.Code == FdMandatory);
        eds.DeviceInfo.Fd!.MasterCapable = true;
        CanOpenFile.Validate(eds).Should().ContainSingle(i => i.Code == FdMandatory).Which.Path.Should().Be("0x1F80");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("time,")]
    [InlineData("1")]
    public void InvalidRoles_AreRejected(string? input)
    {
        CanOpenValidationOptions.TryParseFdRoles(input, out var roles).Should().BeFalse();
        roles.Should().Be(CanOpenFdRoles.None);
    }
}
