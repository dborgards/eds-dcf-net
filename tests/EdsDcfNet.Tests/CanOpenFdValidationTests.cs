namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdValidationTests
{
    private static readonly CanOpenFdAccess ReadOnlyAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false);

    [Fact]
    public void DescriptionProfiles_SkipUnknownAndOutOfRangeSlots()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenFdIoTests.DeclareProfiles(eds.ObjectDictionary);
        var slots = eds.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[1].DefaultValue = null;
        slots[9] = new() { DataType = 7, DefaultValue = "0x00010196" };
        var options = new CanOpenValidationOptions { CheckFdProfiles = true };
        CanOpenFile.Validate(eds, options).Should().NotContain(i => i.Code == FdProfile);
        slots[1].DefaultValue = "0x00010196";
        CanOpenFile.Validate(eds, options).Should().ContainSingle(i => i.Path == "0x6004");
    }

    [Theory]
    [InlineData("0x0001019A", 3, 0x6000, 0x6010, 0x6011)]
    [InlineData("0x0002019A", 3, 0x6000, 0x6010, 0x6011, 0x6020, 0x6021)]
    [InlineData("0x0003019A", 4, 0x6000, 0x6110, 0x6111)]
    [InlineData("0x0204019A", 4, 0x6000, 0x6110, 0x6111, 0x6120, 0x6121)]
    public void InclinometerProfile_ChecksClassObjectsAndTypes(string type, int slope, params int[] required)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenFdIoTests.DeclareProfiles(eds.ObjectDictionary);
        var objects = eds.ObjectDictionary.Objects;
        objects[0x1000].SubObjects[1].DefaultValue = type;
        var map = type == "0x0003019A" ? 0x1A01 : 0x1A00;
        objects[(ushort)(map - 512)] = new() { ObjectType = 9, DataType = 32 };
        var entries = (objects[(ushort)map] = new() { ObjectType = 9, DataType = 33 }).SubObjects;
        entries[0] = new() { DefaultValue = required.Length == 5 ? "2" : "1" };
        entries[1] = new() { DefaultValue = slope == 3 ? "0x60100010" : "0x61100020" };
        if (required.Length == 5)
            entries[2] = new() { DefaultValue = slope == 3 ? "0x60200010" : "0x61200020" };
        var options = new CanOpenValidationOptions { CheckFdProfiles = true };
        CanOpenFile.Validate(eds, options).Where(i => i.Code == FdProfile).Select(i => i.Path)
            .Should().BeEquivalentTo(required.Select(index => "0x" + index.ToString("X4")));

        foreach (var index in required)
            objects[(ushort)index] = new() { ObjectType = 7, DataType = (ushort)(index == 0x6000 ? 6 : (index & 1) == 0 ? slope : 5) };
        CanOpenFile.Validate(eds, options).Should().NotContain(i => i.Code == FdProfile || i.Code == FdProfileUnsupported);
        objects[(ushort)required[1]].DataType = 2;
        CanOpenFile.Validate(eds, options).Should().ContainSingle(i => i.Code == FdProfile)
            .Which.Message.Should().Contain("data type");
    }

    [Theory]
    [InlineData("0x0000019A")]
    [InlineData("0x0005019A")]
    [InlineData("0x3001019A")] // CANopen Safety is not part of CiA 410-F
    [InlineData("0x0301019A")]
    public void InclinometerProfile_RejectsReservedDeviceTypes(string type)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenFdIoTests.DeclareProfiles(eds.ObjectDictionary);
        eds.ObjectDictionary.Objects[0x1000].SubObjects[1].DefaultValue = type;
        CanOpenFile.Validate(eds, new CanOpenValidationOptions { CheckFdProfiles = true })
            .Should().ContainSingle(i => i.Code == FdProfile && i.Path == "0x1000:01");
    }

    [Fact]
    public void FactoryProfile_UsesFactoryTypeAndCapabilitiesEvenWithConfiguredOverrides()
    {
        var device = CanOpenFile.Xdc.ReadString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CanOpenFd", "Encoder.xdc")));
        var objects = device.ObjectDictionary.Objects;
        var slot = objects[0x1000].SubObjects[1];
        slot.DefaultValue = "0x00000196";
        slot.ParameterValue = "0x00010196";
        var status = ReadOnlyAccess with { Modification = true };
        objects[0x6500] = new() { ObjectType = 7, DataType = 6, FdAccess = status };
        foreach (var address in new ushort[] { 0x6501, 0x6502 })
            objects[address] = new() { ObjectType = 7, DataType = 7, FdAccess = status };
        var options = new CanOpenValidationOptions { CheckFdProfiles = true };
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Validate(device, options).Should().ContainSingle(i =>
            i.Path == "0x1000:01" && i.Code == FdProfile && i.Message.Contains("Factory"));

        slot.DefaultValue = slot.ParameterValue;
        slot.ParameterValue = null;
        objects[0x650E] = new() { ObjectType = 7, DataType = 6, FdAccess = ReadOnlyAccess, DefaultValue = "4", ParameterValue = "1" };
        objects[0x6502].DefaultValue = "0";
        objects[0x6502].ParameterValue = "1";
        var issues = CanOpenFile.Validate(device, options);
        issues.Should().Contain(i => i.Path == "0x650E" && i.Message.Contains("Factory"));
        issues.Should().Contain(i => i.Path == "0x6510" && i.Message.Contains("Factory"));
        objects[0x650E].DefaultValue = "1";
        objects[0x6502].DefaultValue = "1";
        CanOpenFile.Validate(device, options).Should().BeEmpty();

        objects.Remove(0x6004);
        CanOpenFile.Validate(device, options).Should().ContainSingle(i => i.Path == "0x6004");
    }

    [Fact]
    public void MissingDataTypes_FailEvenForAnOtherwiseValidValue()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var objects = device.ObjectDictionary.Objects;
        objects[0x1017].DataType = null;
        objects[0x1042] = new() { ObjectType = 7, ParameterValue = "32" };
        var issues = CanOpenFile.Validate(device);
        issues.Should().Contain(i => i.Code == FdType && i.Path == "0x1017");
        issues.Should().Contain(i => i.Code == FdValue && i.Path == "0x1042");
    }

    [Fact]
    public void MissingDeviceInfo_StillReportsFileMetadataErrorsForBothFormats()
    {
        foreach (var model in new object[] { new ElectronicDataSheet { DeviceInfo = null! }, new DeviceConfigurationFile { DeviceInfo = null! } })
        {
            var issues = new List<ValidationIssue>();
            XmlWriteRules.Apply(model, issues);
            issues.Should().Contain(i => i.Path == "FileInfo.FileName");
        }
    }

    [Fact]
    public void Commissioning_RequiresAdvertisedRatesOnlyForConfiguredNodes()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.FdBitrateIndex = 99;
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdBitrate &&
            i.Path == "DeviceCommissioning.FdBitrateIndex");
        device.DeviceCommissioning = new();
        CanOpenFile.Validate(device).Should().BeEmpty();
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenFile.Xdd.WriteToString(eds, new() { ValidateBeforeWrite = true }).Should().Contain("CANopenFDObjectList");
    }

    [Theory]
    [InlineData(0x9FFF, 0xA000, 1, false)]
    [InlineData(0xAFFF, 0xB000, 1, false)]
    [InlineData(0xA001, 0xA000, 1, false)]
    [InlineData(0xA000, 0xA000, 2, true)]
    [InlineData(0xA000, 0xA000, 254, true)]
    [InlineData(0xA000, 0xA000, 255, false)]
    [InlineData(0xA000, 0xA001, 508, true)]
    [InlineData(0xA000, 0xA001, 509, false)]
    [InlineData(0xA000, 0xAFFF, 1040384, true)]
    [InlineData(0xA000, 0xAFFF, 1040385, false)]
    [InlineData(0xA000, 0xAFFF, 4096, true)]
    public void ChannelCapacity_IsLimitedByInclusiveRange(ushort start, ushort end, uint count, bool valid)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.DeviceInfo.DynamicChannelsSupported = 1;
        eds.DeviceInfo.Fd!.Channels.Add(new(5, start, end, count, 0, null, new(UsdoAccess.None, ProcessDataAccess.Both)));
        CanOpenFile.Validate(eds).Any(i => i.Code == FdChannel).Should().Be(!valid);
    }

    [Fact]
    public void RequiredRecords_RejectInvalidObjectCodeAndMissingCount()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var objects = device.ObjectDictionary.Objects;
        objects[0x1001].ObjectType = CanOpenObjectType.Array;
        objects[0x1018].SubObjects.Remove(0);
        objects[0x1800].SubObjects.Remove(1);
        var issues = CanOpenFile.Validate(device);
        issues.Should().Contain(i => i.Code == FdType && i.Path == "0x1001");
        issues.Should().Contain(i => i.Code == FdType && i.Path == "0x1018:00");
        issues.Should().Contain(i => i.Code == FdPdoParameter && i.Path == "0x1800:01");
    }

    [Fact]
    public void ReservedIntervals_LeaveNeighboringIndicesUsable()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var objects = device.ObjectDictionary.Objects;
        ushort[] reserved = [0, 1, 0x260, 0xFFF, 0x1004, 0x100B, 0x101A, 0x101F, 0x1021, 0x1022, 0x102A, 0x102F, 0x1033, 0x103F];
        ushort[] available = [2, 0x25F, 0x1002, 0x1005, 0x100A, 0x1010, 0x1019, 0x1020, 0x1023, 0x1029, 0x1040];
        foreach (var index in reserved.Concat(available))
            objects[index] = new() { Index = index, ObjectType = 7, DataType = 5 };
        CanOpenFile.Validate(device).Where(i => i.Code == FdReserved).Select(i => i.Path)
            .Should().BeEquivalentTo(reserved.Select(index => $"0x{index:X4}"));
    }

    [Theory]
    [InlineData(7, 6, "32", "64", true)]
    [InlineData(7, 6, "65", "32", false)]
    [InlineData(7, 6, "32", "31", false)]
    [InlineData(7, 6, "32", "65", false)]
    [InlineData(7, 5, "32", "32", false)]
    [InlineData(8, 6, "32", "32", false)]
    public void PayloadObject_RequiresCorrectTypeAndBothValuesInRange(byte code, ushort type, string initial, string actual, bool valid)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.ObjectDictionary.Objects[0x1042] = new()
        {
            ObjectType = code, DataType = type, DefaultValue = initial, ParameterValue = actual
        };
        CanOpenFile.Validate(device).Any(i => i.Path == "0x1042" && i.Code == FdValue).Should().Be(!valid);
    }

    [Fact]
    public async Task ValidDevice_AcceptsFdValuesOnReadAndValidatedWrite()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        CanOpenFile.Validate(device).Should().BeEmpty();
        CanOpenFile.Xdc.WriteToString(device, new() { ValidateBeforeWrite = true }).Should().Contain("actualBitrates");
        var description = CanOpenFile.Xdd.ReadString(Description);
        (await CanOpenFile.ValidateAsync(description, CanOpenValidationOptions.Strict, TestContext.Current.CancellationToken))
            .Should().BeEmpty();
        device.ObjectDictionary.Objects[0x1032].SubObjects[0].ParameterValue = "7";
        device.ObjectDictionary.Objects[0x1030].SubObjects[1].DefaultValue = "0x51500200";
        CanOpenFile.Validate(device).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0x1000)]
    [InlineData(0x1001)]
    [InlineData(0x1017)]
    [InlineData(0x1018)]
    [InlineData(0x1030)]
    [InlineData(0x1032)]
    public void RequiredTypesAndPresence(ushort index)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var obj = device.ObjectDictionary.Objects[index];
        obj.DataType = 8;
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdType);
        device.ObjectDictionary.Objects.Remove(index);
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdMandatory);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("9", "0")]
    [InlineData("1", "1")]
    [InlineData("1", "0x1000")]
    public void LogicalDeviceRejectsInvalidCountsAndFlags(string count, string word)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var slots = device.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[0].ParameterValue = count;
        slots[1].ParameterValue = word;
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdLogicalDevice);
    }

    [Fact]
    public void InvalidManufacturerCodeAndHiddenSlotDefaultAreReported()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.ObjectDictionary.Objects[0x2001].ObjectType = 255;
        var slots = device.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[0].DefaultValue = null;
        slots[0].ParameterValue = "1";
        slots[1].DefaultValue = "0x1000";
        slots[1].ParameterValue = "0";
        var issues = CanOpenFile.Validate(device);
        issues.Should().Contain(i => i.Code == FdType);
        issues.Should().Contain(i => i.Code == FdLogicalDevice);
    }

    [Fact]
    public void GapsUseOneAndDoNotCount()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var slots = device.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[2] = new() { DataType = 7, DefaultValue = "1", FdAccess = slots[1].FdAccess };
        slots[3] = new() { DataType = 7, DefaultValue = "402" };
        slots[0].DefaultValue = "2";
        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdLogicalDevice);
        slots[2].DefaultValue = "0";
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdLogicalDevice);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(128)]
    public void CommissioningAndDefaults_AreIndependentlyValidated(byte nodeId)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.NodeId = nodeId;
        var objects = device.ObjectDictionary.Objects;
        objects[0x1042] = new() { DataType = 6, DefaultValue = "7", ParameterValue = "64" };
        objects[0x1800].SubObjects[1].DefaultValue = "0x101";
        objects[0x1000].SubObjects[1].DefaultValue = "1";
        objects[0x1000].SubObjects[1].ParameterValue = "0";
        objects[0x2002] = new() { DataType = 6, FdAccess = new(null, null) { IsBoolean = true } };
        var issues = CanOpenFile.Validate(device);
        issues.Should().Contain(i => i.Path == "DeviceCommissioning.NodeId");
        issues.Should().Contain(i => i.Path == "0x1042");
        issues.Should().Contain(i => i.Path == "0x1800:01");
        issues.Should().Contain(i => i.Path == "0x1000:01");
        issues.Should().Contain(i => i.Path == "0x2002");
    }

    [Fact]
    public void IncompleteConfiguration_MarksTheMissingSelectionAndInvalidCountType()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.FdBitrateIndex = null;
        device.DeviceInfo.Fd!.Bitrates.Clear();
        device.ObjectDictionary.Objects[0x1030].SubObjects[0].DataType = 6;
        var issues = CanOpenFile.Validate(device);
        issues.Count(i => i.Code == FdBitrate).Should().Be(2);
        issues.Should().Contain(i => i.Path == "0x1030:00" && i.Code == FdType);
    }

    [Fact]
    public void StructureIsMetadataAndDisabledPdosDoNotUseTheirCanId()
    {
        var device = CanOpenFile.Xdc.ReadString(WithStructure);
        var objects = device.ObjectDictionary.Objects;
        foreach (var obj in objects.Values)
            obj.SubObjects[0xFF] = new() { SubIndex = 0xFF, DataType = 7, FdAccess = ReadOnlyAccess,
                DefaultValue = FormattableString.Invariant($"0x{obj.DataType:X4}{obj.ObjectType:X2}") };
        objects[0x1800].SubObjects[1].ParameterValue = "0x80000000";
        objects[0x1800].SubObjects[2].ParameterValue = " ";
        CanOpenFile.Validate(device).Should().BeEmpty();
        objects[0x1800].SubObjects[1].ParameterValue = "0xC0000000";
        objects[0x1000].SubObjects[0xFF].DataType = 5;
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdPdoParameter);
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdType && i.Path == "0x1000:FF");
    }

    [Fact]
    public void ReservedCommunicationRanges_ExcludePayloadAndNmtStartup()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var od = device.ObjectDictionary.Objects;
        foreach (var key in new ushort[] { 0x1043, 0x1200, 0x1300, 0x13FF, 0x1C00, 0x1F7F, 0x1F81, 0x1FFF })
            od[key] = new() { DataType = 7 };
        od[0x1042] = new() { DataType = 6, DefaultValue = "64" };
        od[0x1F80] = new() { DataType = 7 };
        CanOpenFile.Validate(device).Count(i => i.Code == FdReserved).Should().Be(8);
    }

    [Fact]
    public void IdentityAndNonNumericLimits_AreCheckedAtTheAffectedAddress()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var objects = device.ObjectDictionary.Objects;
        objects[0x1018].SubObjects.Remove(1);
        objects[0x1018].SubObjects[2] = new() { DataType = 5 };
        objects[0x2002] = new() { DataType = 9, LowLimit = "A" };
        objects[0x100F] = new() { DataType = 5 };
        var issues = CanOpenFile.Validate(device);
        issues.Should().Contain(i => i.Code == FdMandatory && i.Path == "0x1018:01");
        issues.Should().Contain(i => i.Code == FdType && i.Path == "0x1018:02");
        issues.Should().Contain(i => i.Code == FdValue && i.Path == "0x2002");
        issues.Should().Contain(i => i.Code == FdReserved && i.Path == "0x100F");
    }

    [Fact]
    public void ReservedIndicesAndBooleanSemantics_AreScoped()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var objects = device.ObjectDictionary.Objects;
        foreach (var index in new ushort[] { 0xA000, 0xBFFF, 0x1003, 0x100C, 0xC000 })
            objects[index] = new() { Index = index, DataType = 5, DefaultValue = "42" };
        objects[0x2002] = new() { DataType = 1 };
        CanOpenFile.Validate(device).Where(i => i.Code == FdReserved).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1003", "0x100C", "0xC000", "0x2002");
        CanOpenFile.Validate(device).Should().NotContain(i => i.Code == FdValue);
        objects[0xA000].FdAccess = new(null, null) { IsBoolean = true };
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdValue && i.Path == "0xA000");
    }

    [Theory]
    [InlineData(0x1800, 0, 6)]
    [InlineData(0x1800, 1, 5)]
    [InlineData(0x1800, 2, 6)]
    [InlineData(0x1800, 3, 5)]
    [InlineData(0x1800, 5, 7)]
    [InlineData(0x1800, 6, 6)]
    [InlineData(0x1A00, 0, 7)]
    [InlineData(0x1A00, 1, 6)]
    public void PdoEntries_RejectWrongDataTypesBeforeWriting(ushort index, byte key, ushort wrongType)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var entries = device.ObjectDictionary.Objects[index].SubObjects;
        if (!entries.ContainsKey(key))
            entries[key] = new() { SubIndex = key, DefaultValue = "0" };
        entries[key].DataType = wrongType;
        if (key == 2)
            entries[key].DefaultValue = "256";
        var path = $"0x{index:X4}:{key:X2}";
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdType && i.Path == path);
        Assert.Throws<EdsDcfNet.Exceptions.ModelValidationException>(() =>
            CanOpenFile.Xdc.WriteToString(device, new() { ValidateBeforeWrite = true }));
    }

    [Theory]
    [InlineData(1, "0x40000187")]
    [InlineData(1, "0x20000101")]
    [InlineData(1, "0x101")]
    [InlineData(1, "0x67F")]
    [InlineData(1, "0x780")]
    [InlineData(2, "0xF1")]
    [InlineData(2, "0xFD")]
    [InlineData(4, "0")]
    public void CommunicationErrors_IdentifyEntry(byte key, string value)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.ObjectDictionary.Objects[0x1800].SubObjects[key] = new() { ParameterValue = value };
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdPdoParameter && i.Path.StartsWith("0x1800:"));
    }

    [Theory]
    [InlineData("0", "100")]
    [InlineData("501", "500")]
    [InlineData("0", "invalid")]
    public void Limits_IncludeConfiguredAndDefaultValues(string low, string high)
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var heartbeat = device.ObjectDictionary.Objects[0x1017];
        heartbeat.LowLimit = low;
        heartbeat.HighLimit = high;
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdValue && i.Path == "0x1017");
    }

    [Fact]
    public void InvalidConfiguration_ReportsBitrateChannelAndProfile()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        device.DeviceCommissioning.FdBitrateIndex = 99;
        device.DeviceInfo.Fd!.Channels.Add(new(7, 0xB000, 0xB001, 2, 0, null, new(null, null)));
        var issues = CanOpenFile.Validate(device, new() { FdProfileOverride = 402 });
        issues.Should().Contain(i => i.Code == FdBitrate);
        issues.Should().Contain(i => i.Code == FdChannel);
        issues.Should().ContainSingle(i => i.Code == FdProfileUnsupported && i.Severity == ValidationSeverity.Warning);
    }

    [Fact]
    public void ProfileRules_RespectLogicalDeviceOffsetsAndGaps()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        CanOpenFdIoTests.DeclareProfiles(device.ObjectDictionary);
        var slots = device.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[0].DefaultValue = "2";
        slots[2] = new() { DataType = 7, DefaultValue = "1", FdAccess = slots[1].FdAccess };
        slots[3] = new() { DataType = 7, DefaultValue = "0x00010196", FdAccess = slots[1].FdAccess };
        CanOpenFile.Validate(device).Should().BeEmpty();
        var issues = CanOpenFile.Validate(device, new() { CheckFdProfiles = true });
        issues.Should().Contain(i => i.Code == FdProfile && i.Path == "0x7004");
        issues.Should().NotContain(i => i.Path == "0x6004" || i.Path == "0x6804");
        device.ObjectDictionary.Objects[0x7004] = new() { DataType = 6 };
        device.ObjectDictionary.Objects[0x750E] = new() { DataType = 6, DefaultValue = "2" };
        CanOpenFile.Validate(device, new() { CheckFdProfiles = true })
            .Should().Contain(i => i.Code == FdProfile && i.Path == "0x7004");
        device.ObjectDictionary.Objects[0x750E].DefaultValue = "4";
        CanOpenFile.Validate(device, new() { CheckFdProfiles = true })
            .Should().Contain(i => i.Code == FdProfile && i.Path == "0x750E");
    }

    [Fact]
    public void MappingAndDirectionAreCheckedTogether()
    {
        var device = CanOpenFile.Xdc.ReadString(Probe);
        var objects = device.ObjectDictionary.Objects;
        objects[0x1400] = objects[0x1800];
        objects[0x1400].SubObjects[6] = new() { DefaultValue = "0" };
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdPdoPair);
        CanOpenFile.Validate(device).Should().Contain(i => i.Path == "0x1400:06");
        objects[0x1600] = objects[0x1A00];
        CanOpenFile.Validate(device).Should().Contain(i => i.Code == FdMapping && i.Path == "0x1600:01");
    }
}
