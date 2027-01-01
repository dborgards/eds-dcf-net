namespace EdsDcfNet.Tests;

using EdsDcfNet.Validation;
using EdsDcfNet.Exceptions;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdRoleTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(95, false)]
    [InlineData(96, true)]
    public void RelativeSync_ChecksProducerThresholdEvenWithOverride(byte nodeId, bool expected)
    {
        var options = new CanOpenValidationOptions { FdCompatibility = true };
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var config = CanOpenFile.Xdc.ReadString(Probe);
        config.DeviceCommissioning.NodeId = nodeId;
        var sync = eds.ObjectDictionary.Objects[0x1005] = new()
        {
            DataType = 7, ObjectType = 7, DefaultValue = "$NODEID+0x3FFFFFA0"
        };
        CanOpenFile.Validate(eds, options).Should().ContainSingle(i => i.Path == "0x1006");
        config.ObjectDictionary.Objects[0x1005] = sync;
        sync.ParameterValue = "128";
        CanOpenFile.Validate(config, options).Any(i => i.Path == "0x1006").Should().Be(expected);
    }

    [Fact]
    public async Task ValidatedWrites_EnforceDeclaredRoles()
    {
        var options = new CanOpenWriteOptions
        {
            ValidateBeforeWrite = true, AllowWarnings = true, ValidationOptions = new() { FdRoles = CanOpenFdRoles.Time }
        };
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var sync = Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdd.WriteToString(eds, options));
        sync.Issues.Should().Contain(i => i.Path == "0x1012" && i.Code == FdMandatory);
        using var buffer = new MemoryStream();
        var error = await Assert.ThrowsAsync<ModelValidationException>(() =>
            CanOpenFile.Xdc.WriteStreamAsync(device, buffer, options, TestContext.Current.CancellationToken));
        error.Issues.Should().Contain(i => i.Path == "0x1012" && i.Code == FdMandatory);
        buffer.Length.Should().Be(0);
    }

    [Fact]
    public void XmlOptions_KeepAllNonIniChecks()
    {
        var original = new CanOpenValidationOptions();
        var properties = typeof(CanOpenValidationOptions).GetProperties().Where(p => p.CanWrite).ToArray();
        foreach (var property in properties)
            property.SetValue(original, property.PropertyType == typeof(bool) ? true :
                property.PropertyType == typeof(ushort?) ? (ushort)406 : CanOpenFdRoles.Time);
        var copy = CanOpenWriteGuard.XmlValidationOptions(original);
        foreach (var property in properties)
        {
            var iniOnly = property.Name is "RequireIso646" or "CheckLineLength" or "CheckObjectListEntries";
            property.GetValue(copy).Should().Be(iniOnly ? false : property.GetValue(original), property.Name);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeclaredRoles_RequireCorrectObjects(bool compatibility)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenValidationOptions.TryParseFdRoles("sync-producer,sync-consumer, TIME,emcy-producer,nmt-manager", out var roles).Should().BeTrue();
        var options = new CanOpenValidationOptions { FdRoles = roles, FdCompatibility = compatibility };
        ushort[] required = { 0x1005, 0x1006, 0x1019, 0x1012, 0x1014, 0x1F80 };
        CanOpenFile.Validate(eds, options).Where(i => i.Code == FdMandatory).Select(i => i.Path)
            .Should().BeEquivalentTo(required.Select(n => $"0x{n:X4}"));
        foreach (var index in required)
            eds.ObjectDictionary.Objects[index] = new() { ObjectType = 7, DataType = index == 0x1019 ? (ushort)5 : (ushort)7 };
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
            .Should().BeEquivalentTo("0x1006", "0x1019", "0x1F80");
    }

    [Fact]
    public void OptionalObjects_DoNotDeclareServices()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        foreach (ushort index in new ushort[] { 0x1013, 0x1015, 0x1005 })
            eds.ObjectDictionary.Objects[index] = new() { ObjectType = 7, DataType = 7, DefaultValue = "128" };
        eds.ObjectDictionary.Objects[0x1028] = new()
        {
            ObjectType = 8, DataType = 7,
            SubObjects = { [0] = new() { DataType = 5, DefaultValue = "1" }, [1] = new() { DataType = 7 } }
        };
        var options = new CanOpenValidationOptions { FdRoles = CanOpenFdRoles.SyncConsumer };
        CanOpenFile.Validate(eds, options).Should().NotContain(i => i.Code == FdMandatory);
        eds.ObjectDictionary.Objects[0x1005].DataType = null;
        CanOpenFile.Validate(eds, options).Should().Contain(i => i.Code == FdType && i.Path == "0x1005");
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
