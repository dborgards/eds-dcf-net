namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdGatewayTests
{
    private static readonly CanOpenValidationOptions Profiles = new() { CheckFdProfiles = true };
    private static readonly CanOpenFileOptions Strict = new() { StrictParsing = true };
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", name + ".xdc"));
    private static DeviceConfigurationFile Read(string name = "Gateway") => CanOpenFile.Xdc.ReadString(Fixture(name), Strict);

    private static string Finding(DeviceConfigurationFile model, string path) =>
        CanOpenFile.Validate(model, Profiles).Should().ContainSingle(i =>
            i.Code == FdProfile && i.Path == path && i.Severity == ValidationSeverity.Error).Which.Message;

    [Theory]
    [InlineData("Gateway")]
    [InlineData("GatewayDual")]
    public void Description_HasFactoryPortAndMapping(string name)
    {
        var sheet = CanOpenFdConverter.ToDescription(Read(name), "1234ABCD_Gateway.xdd", discardConfiguration: true);
        var xml = CanOpenFile.Xdd.WriteToString(sheet, CanOpenWriteOptions.Validated);
        var description = CanOpenFile.Xdd.ReadString(xml, Strict);
        CanOpenFile.Validate(description, Profiles).Should().BeEmpty();
        var objects = description.ObjectDictionary.Objects;
        objects[0x6400].SubObjects[1].DefaultValue.Should().Be("3");
        objects[0x1600].SubObjects[1].DefaultValue.Should().Be("0x60010208");
        objects[0x6002].SubObjects[11].DefaultValue = "33";
        CanOpenFile.Validate(description, Profiles).Should().ContainSingle().Which.Path.Should().Be("0x6002:0B");
    }

    [Fact]
    public void ReassignPorts_CompatibleUpdatePreservesFactoryMapping()
    {
        var model = Read("GatewayDual");
        var objects = model.ObjectDictionary.Objects;
        objects[0x6400].SubObjects[1].ParameterValue.Should().Be("0");
        objects[0x6410].SubObjects[1].ParameterValue.Should().Be("3");
        objects[0x1600].SubObjects[1].ParameterValue.Should().Be("0x60110208");
        objects[0x1A00].SubObjects[1].ParameterValue.Should().Be("0x60100208");
        objects[0x1600].SubObjects[1].ParameterValue = "0x60110108";
        var edited = CanOpenFile.Xdc.UpdateCompatibleString(Fixture("GatewayDual"), model);
        var copy = CanOpenFile.Xdc.ReadString(edited, Strict);
        CanOpenFile.Validate(copy, Profiles).Should().BeEmpty();
        var map = copy.ObjectDictionary.Objects[0x1600].SubObjects[1];
        map.DefaultValue.Should().Be("0x60010208");
        map.ParameterValue.Should().Be("0x60110108");
        map.DefaultValue = "0x60000208";
        CanOpenFile.Validate(copy, Profiles).Should().ContainSingle(i =>
            i.Code == FdMapping && i.Path == "0x1600:01" && i.Message.Contains("Default mapping"));
    }

    [Theory]
    [InlineData("0x1CF20110")]
    [InlineData("0x1CF40110")]
    public void ConflictingOrUnknownBaseOrMapping_SkipsGatewayRules(string version)
    {
        var model = Read();
        var versions = model.ObjectDictionary.Objects[0x1030].SubObjects;
        versions[3].DefaultValue = version;
        model.ObjectDictionary.Objects.Remove(0x60);
        CanOpenFile.Validate(model, Profiles).Should().ContainSingle().Which.Code.Should().Be(FdProfileUnsupported);
        versions[0].DefaultValue = "2";
        Finding(model, "0x0060").Should().Contain("Missing");
        versions[0].DefaultValue = "1";
        CanOpenFile.Validate(model, Profiles).Should().Contain(i => i.Code == FdProfileUnsupported);
    }

    [Fact]
    public void PortCount_ZeroAndReservedIndices()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        foreach (var address in objects.Keys.Where(i => i >= 0x6000).ToArray())
            objects.Remove(address);
        foreach (ushort reserved in new ushort[] { 0x6006, 0x6101, 0x6200, 0x64FF })
            objects[reserved] = new();
        Finding(model, "0x1000:01").Should().Contain("at least one");
        CanOpenFile.Validate(model, Profiles).Count(i => i.Code == FdProfile && i.Message.Contains("Reserved")).Should().Be(4);
    }

    [Fact]
    public void AllSixteenPorts_UseTheirOwnDescriptorsAndLengths()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        for (var port = 1; port < 16; port++)
        {
            var next = Read().ObjectDictionary.Objects;
            foreach (var obj in next.Values.Where(o => o.Index >= 0x6000))
            {
                obj.Index += (ushort)(port * 16);
                objects.Add(obj.Index, obj);
            }
        }
        CanOpenFile.Validate(model, Profiles).Should().BeEmpty();
        objects[0x60F2].SubObjects[10].ParameterValue = "33";
        Finding(model, "0x60F2:0A").Should().Contain("32 octets");
        objects.Remove(0x64F0);
        Finding(model, "0x64F0").Should().Contain("Missing");
    }

    private static DeviceConfigurationFile TwoLogicalGateways()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        var second = Read().ObjectDictionary.Objects;
        var device = second[0x1000].SubObjects[1];
        device.SubIndex = 2;
        objects[0x1000].SubObjects[2] = device;
        objects[0x1000].SubObjects[0].DefaultValue = "2";
        foreach (var obj in second.Values.Where(o => o.Index < 0x1000 || o.Index >= 0x6000))
        {
            obj.Index += (ushort)(obj.Index < 0x1000 ? 0x40 : 0x800);
            if (obj.DataType is ushort type && type >= 0x60)
                obj.DataType = (ushort)(type + 0x40);
            objects.Add(obj.Index, obj);
        }
        return model;
    }

    [Fact]
    public void SecondLogicalDevice_MailboxUsesItsOwnDescriptorWithoutProfileChecks()
    {
        var model = TwoLogicalGateways();
        var xml = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        var copy = CanOpenFile.Xdc.ReadString(xml, Strict);
        var objects = copy.ObjectDictionary.Objects;
        objects[0x6100].DataType.Should().Be(0x0083);
        objects[0x6900].DataType.Should().Be(0x00C3);
        CanOpenFile.Validate(copy).Should().BeEmpty();

        void ExpectSecondMailboxOnly()
        {
            var issue = CanOpenFile.Validate(copy).Should().ContainSingle().Which;
            issue.Path.Should().Be("0x6900:01");
            issue.Code.Should().Be(FdType);
            issue.Severity.Should().Be(ValidationSeverity.Error);
            issue.Message.Should().Contain("DEFSTRUCT");
        }

        // Change just the second descriptor. The first mailbox still matches 0083h.
        var field = objects[0x00C3].SubObjects[1];
        field.DefaultValue = "6";
        ExpectSecondMailboxOnly();
        objects[0x6900].SubObjects[1].DataType = CanOpenDataType.Unsigned16;
        CanOpenFile.Validate(copy).Should().BeEmpty();
        field.ParameterValue = "10";
        ExpectSecondMailboxOnly();
    }

    [Fact]
    public void SecondLogicalDevice_ShiftsTypesAndApplicationsIndependently()
    {
        var model = TwoLogicalGateways();
        var objects = model.ObjectDictionary.Objects;
        CanOpenFile.Validate(model, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x6804].DataType = 0x60;
        Finding(model, "0x6804").Should().Contain("data type");
        objects.Remove(0xC2);
        Finding(model, "0x00C2").Should().Contain("descriptor");
    }

    [Fact]
    public void InactivePort_RetainsBlocksAndRequiresByteArraysWhenEnabled()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        var mode = objects[0x6400].SubObjects[1];
        mode.DefaultValue = "0";
        foreach (ushort key in new ushort[] { 0x6000, 0x6001, 0x1400, 0x1600, 0x1800, 0x1A00 })
            objects.Remove(key);
        CanOpenFile.Validate(model, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects.Remove(0x6004);
        Finding(model, "0x6004").Should().Contain("Missing");
        mode.ParameterValue = "3";
        Finding(model, "0x6001").Should().Contain("Missing");
        mode.DefaultValue = "3";
        mode.ParameterValue = "0";
        Finding(model, "0x6001").Should().StartWith("Factory default.");
        mode.DefaultValue = "0";
        objects[0x6002].SubObjects[1].ParameterValue = "3";
        Finding(model, "0x6000").Should().Contain("Missing");
    }

    [Theory]
    [InlineData(0x6002, 1, "4")]
    [InlineData(0x6002, 10, "33")]
    [InlineData(0x6002, 11, "255")]
    [InlineData(0x6400, 1, "4")]
    [InlineData(0x6400, 7, "3")]
    [InlineData(0x6400, 8, "3")]
    [InlineData(0x6000, 1, "4")]
    [InlineData(0x6001, 1, "1")]
    [InlineData(0x6003, 1, "7")]
    [InlineData(0x6003, 5, "0x8000")]
    [InlineData(0x6003, 5, "0xFFC0")]
    [InlineData(0x6000, 0, "32")]
    [InlineData(0x0080, 5, "6")]
    public void Values_ValidateBothPasses(ushort index, byte sub, string invalid)
    {
        var model = Read();
        var member = model.ObjectDictionary.Objects[index].SubObjects[sub];
        var path = $"0x{index:X4}:{sub:X2}";
        var original = member.DefaultValue;
        member.ParameterValue = invalid;
        CanOpenFile.Validate(model).Should().NotContain(i => i.Code == FdProfile);
        Finding(model, path).Should().NotStartWith("Factory default.");
        member.ParameterValue = original ?? "0";
        member.DefaultValue = invalid;
        Finding(model, path).Should().StartWith("Factory default.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DiagnosticDescriptor_OnlyExplicitRowsConstrainModification(bool variable)
    {
        var model = Read();
        var members = model.ObjectDictionary.Objects[0x0081].SubObjects;
        for (byte sub = 7; sub <= 12; sub++)
            members[sub].FdAccess = members[sub].FdAccess! with { Modification = variable };

        var xml = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        var copy = CanOpenFile.Xdc.ReadString(xml, Strict);
        CanOpenFile.Validate(copy, Profiles).Should().BeEmpty();

        members[6].FdAccess = members[6].FdAccess! with { Modification = true };
        members[13].FdAccess = members[13].FdAccess! with { Modification = false };
        Finding(model, "0x0081:06").Should().Contain("modification=false");
        Finding(model, "0x0081:0D").Should().Contain("modification=true");
        members[7].FdAccess = members[7].FdAccess! with { Usdo = UsdoAccess.ReadWrite };
        Finding(model, "0x0081:07").Should().Contain("accessUSDO");
    }

    [Fact]
    public void DiagnosticControl_UsesOnlyLowSixBitsOnEachPort()
    {
        var model = Read("GatewayDual");
        var control = model.ObjectDictionary.Objects[0x6013].SubObjects[5];
        control.DefaultValue = "0x003F";
        control.ParameterValue = "0";
        CanOpenFile.Validate(model, Profiles).Should().BeEmpty();
        control.ParameterValue = "0x0040";
        Finding(model, "0x6013:05").Should().Contain("Reserved IO-Link diagnostic control bits");
    }

    [Fact]
    public void OptionalOffsetAndFullDiagnosticBuffer_RespectReservedHoles()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        foreach (ushort index in new ushort[] { 0x80, 0x6002 })
        {
            var info = objects[index].SubObjects;
            info[12] = info[index == 0x80 ? (byte)11 : (byte)10];
            info[0].DefaultValue = "12";
        }
        foreach (ushort index in new ushort[] { 0x81, 0x6003 })
        {
            var entries = objects[index].SubObjects;
            entries[0].DefaultValue = "69";
            for (byte sub = 14; sub <= 69; sub++)
                entries[sub] = entries[13];
        }
        objects[0x6003].SubObjects[1].DefaultValue = "64";
        objects[0x6003].SubObjects[2].DefaultValue = "6";
        objects[0x6002].SubObjects[10].DefaultValue = "0";
        objects[0x6000].SubObjects[1].DefaultValue = "3";
        objects[0x6001].SubObjects[1].DefaultValue = "2";
        CanOpenFile.Validate(model, Profiles).Should().NotContain(i => i.Code == FdProfile);
        objects[0x6003].SubObjects.Remove(68);
        objects[0x6003].SubObjects[70] = new();
        objects[0x0080].SubObjects[7] = new();
        objects[0x6002].SubObjects[9] = new();
        Finding(model, "0x6003:44").Should().Contain("Missing");
        Finding(model, "0x6003:46").Should().Contain("Reserved");
        Finding(model, "0x0080:07").Should().Contain("Reserved");
        Finding(model, "0x6002:09").Should().Contain("Reserved");
    }

    [Fact]
    public void Descriptor_OptionalFieldsMustBeDescribedAndMailboxMayUseRecord()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        objects[0x6100].ObjectType = CanOpenObjectType.Record;
        CanOpenFile.Validate(model, Profiles).Should().BeEmpty();
        var info = objects[0x6002].SubObjects;
        info[12] = info[10];
        info[0].DefaultValue = "12";
        Finding(model, "0x6002:0C").Should().Contain("descriptor");
        objects.Remove(0x80);
        Finding(model, "0x0080").Should().Contain("Missing");
        objects[0x6100].ObjectType = CanOpenObjectType.Var;
        Finding(model, "0x6100").Should().Contain("object code");
    }

    [Fact]
    public void IncompleteObjects_ReportShapeAndMemberTypes()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        objects[0x6002].SubObjects.Remove(1);
        objects[0x6003].ObjectType = CanOpenObjectType.Array;
        objects[0x6005].ObjectType = CanOpenObjectType.Domain;
        objects[0x6000].ObjectType = CanOpenObjectType.Record;
        Finding(model, "0x6000").Should().Contain("object code");
        objects[0x6400].DataType = 0x80;
        objects[0x6100].SubObjects[0].DataType = 6;
        objects[0x6100].SubObjects[1].DataType = 5;
        objects[0x0082].SubObjects[1].DataType = 6;
        foreach (var path in new[] { "0x6002:01", "0x6003", "0x6005", "0x6400", "0x6100:00", "0x6100:01", "0x0082:01" })
            Finding(model, path).Should().NotBeEmpty();
        objects.Remove(0x6002);
        Finding(model, "0x6002").Should().Contain("Missing");
    }

    [Fact]
    public void SafetyMapping_ExplicitDisableSurvivesStrictRoundTrip()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        foreach (var member in new[] { objects[0x6000].SubObjects[1], objects[0x6001].SubObjects[1],
                     objects[0x6002].SubObjects[5], objects[0x6400].SubObjects[1] })
            member.FdAccess = member.FdAccess! with { Srdo = ProcessDataAccess.None };
        var xml = CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated);
        xml.Should().Contain("accessSRDO=\"no\"");
        var copy = CanOpenFile.Xdc.ReadString(xml, Strict);
        CanOpenFile.Validate(copy, Profiles).Should().BeEmpty();

        var input = copy.ObjectDictionary.Objects[0x6000].SubObjects[1];
        input.FdAccess = input.FdAccess! with { Srdo = ProcessDataAccess.Both };
        Finding(copy, "0x6000:01").Should().Contain("accessSRDO");
        var serial = copy.ObjectDictionary.Objects[0x6002].SubObjects[6];
        serial.FdAccess = serial.FdAccess! with { Srdo = ProcessDataAccess.Transmit };
        Finding(copy, "0x6002:06").Should().Contain("accessSRDO");
    }

    [Fact]
    public void Access_RejectsWrongServicePdoSafetyAndModificationFlags()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        var request = objects[0x6100].SubObjects[1];
        request.FdAccess = request.FdAccess! with { Usdo = UsdoAccess.ReadWrite };
        var control = objects[0x6400].SubObjects[1];
        control.FdAccess = control.FdAccess! with { Pdo = ProcessDataAccess.Transmit };
        var block = objects[0x6005];
        block.FdAccess = block.FdAccess! with { Srdo = ProcessDataAccess.Transmit };
        foreach (var path in new[] { "0x6100:01", "0x6400:01", "0x6005" })
            Finding(model, path).Should().Contain("accessUSDO/accessPDO/accessSRDO");
        var count = objects[0x6400].SubObjects[0];
        count.FdAccess = count.FdAccess! with { Modification = true };
        Finding(model, "0x6400:00").Should().Contain("modification=false");
        var output = objects[0x6001].SubObjects[33];
        output.FdAccess = output.FdAccess! with { Modification = false };
        Finding(model, "0x6001:21").Should().Contain("modification=true");
    }

    [Fact]
    public void OptionalLiteralsAndMissingAccess_DoNotDuplicateGenericFindings()
    {
        var model = Read();
        var objects = model.ObjectDictionary.Objects;
        objects[0x60].DefaultValue = null;
        objects[0x80].SubObjects[1].DefaultValue = null;
        objects[0x6000].SubObjects[0].DefaultValue = null;
        var info = objects[0x6002].SubObjects;
        info[1].FdAccess = null;
        info[2].FdAccess = info[2].FdAccess! with { Usdo = null };
        info[3].FdAccess = info[3].FdAccess! with { Pdo = null };
        info[4].FdAccess = info[4].FdAccess! with { Modification = null };
        info[255] = new() { DataType = 7 };
        var issues = CanOpenFile.Validate(model, Profiles);
        issues.Should().Contain(i => i.Code == FdAttribute).And.NotContain(i => i.Code == FdProfile);
    }

    [Fact]
    public async Task GatewayValidation_ObservesCancellation()
    {
        var model = Read();
        using var source = new CancellationTokenSource();
        var objects = model.ObjectDictionary.Objects;
        Assert.Throws<OperationCanceledException>(() => Cia463Fd.Check(1, objects,
            (_, _) => { source.Cancel(); return null; }, (_, _, _) => { }, source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CanOpenModelValidator.ValidateAsync(model, Profiles, source.Token));
    }
}
