namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdCompatibilityTests
{
    private static readonly CanOpenValidationOptions Compatible = new() { FdCompatibility = true };

    [Theory]
    [InlineData("0", "1", false)]
    [InlineData("true", "false", false)]
    [InlineData("0x01", "", false)]
    [InlineData(" ", "1", false)]
    [InlineData("0", "\t ", false)]
    [InlineData(" ", "2", true)]
    [InlineData("2", "0", true)]
    [InlineData("", "invalid", true)]
    public void LegacyBooleans_AreWarningsButStillCheckValues(string initial, string actual, bool invalid)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var obj = model.ObjectDictionary.Objects[0x2002] = new()
        {
            ObjectType = CanOpenObjectType.Var, DataType = 1, DefaultValue = initial, ParameterValue = actual,
            FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: true) { IsBoolean = true }
        };
        var issues = CanOpenFile.Validate(model, Compatible);
        issues.Should().ContainSingle(i => i.Code == FdReserved && i.Severity == ValidationSeverity.Warning);
        issues.Any(i => i.Severity == ValidationSeverity.Error).Should().Be(invalid);
        obj.DataType.Should().Be(1);
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdReserved && i.Severity == ValidationSeverity.Error);
        obj.DataType = 7;
        CanOpenFile.Validate(model, Compatible).Should().Contain(i => i.Code == FdValue);
    }

    [Theory]
    [InlineData(0, ValidationSeverity.Warning)]
    [InlineData(128, ValidationSeverity.Error)]
    [InlineData(255, ValidationSeverity.Error)]
    public void OnlyZeroIsAnUnassignedNode(byte id, ValidationSeverity severity)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.DeviceCommissioning.NodeId = id;
        model.ObjectDictionary.Objects[0x1003] = new() { DataType = 7 };
        var issues = CanOpenFile.Validate(model, Compatible);
        issues.Should().ContainSingle(i => i.Path == "DeviceCommissioning.NodeId" && i.Severity == severity);
        issues.Should().Contain(i => i.Code == FdReserved && i.Severity == ValidationSeverity.Error);
        CanOpenFile.Validate(model).Should().Contain(i => i.Path == "DeviceCommissioning.NodeId" && i.Severity == ValidationSeverity.Error);
        Assert.Throws<EdsDcfNet.Exceptions.ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(model, CanOpenWriteOptions.Validated));
    }

    [Fact]
    public void NodeRelativeDefaults_RespectConfiguredIdAndKeepActualValuesIndependent()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var cob = model.ObjectDictionary.Objects[0x1800].SubObjects[1];
        cob.DefaultValue = "$NODEID+0x180";
        cob.LowLimit = "391";
        cob.HighLimit = "391";
        CanOpenFile.Validate(model, Compatible).Should().BeEmpty();
        CanOpenFile.Validate(model).Should().ContainSingle(i => i.Code == FdValue);
        model.DeviceCommissioning.NodeId = 8;
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdValue);
        model.DeviceCommissioning.NodeId = 7;
        cob.ParameterValue = cob.DefaultValue;
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdValue);
        cob.ParameterValue = "0x101";
        CanOpenFile.Validate(model, Compatible).Should().Contain(i => i.Code == FdPdoParameter);
        cob.DefaultValue.Should().Be("$NODEID+0x180");
    }

    [Theory]
    [InlineData("$NODEID+0xFFFFFF80", "0xFFFFFF81", "0xFFFFFFFF", false)]
    [InlineData("$NODEID+0x180", "386", null, true)]
    [InlineData("$NODEID+0x180", null, "510", true)]
    [InlineData("$NODEID+0xFFFFFF81", null, null, true)]
    [InlineData("$NODEID+0xGG", null, null, true)]
    [InlineData("$NODEID+0x180", "$NODEID+0x180", null, true)]
    public void Description_ChecksBothEndsAndRejectsMalformedFormulas(string value, string? low, string? high, bool invalid)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.ObjectDictionary.Objects[0x2002] = new() { DataType = 7, DefaultValue = value, LowLimit = low, HighLimit = high };
        CanOpenFile.Validate(eds, Compatible).Any(i => i.Code == FdValue).Should().Be(invalid);
    }

    [Theory]
    [InlineData(0x1400, "$NODEID+0x40000200", false)]
    [InlineData(0x15FF, "$NODEID+0x40000200", false)]
    [InlineData(0x1800, "$NODEID+0x40000180", true)]
    [InlineData(0x19FF, "$NODEID+0xC0000180", true)]
    [InlineData(0x1800, "$NODEID+0x180", false)]
    [InlineData(0x1800, "$NODEID+0x681", true)]
    [InlineData(0x1800, "$NODEID+0x580", true)]
    [InlineData(0x1800, "$NODEID+0x5FF", true)]
    [InlineData(0x1800, "$NODEID+0x700", true)]
    [InlineData(0x1800, "$NODEID+0x800", true)]
    [InlineData(0x1800, "$NODEID+0x20000800", false)]
    [InlineData(0x1600, "$NODEID+0x40000200", false)]
    [InlineData(0x1A00, "$NODEID+0x40000180", false)]
    public void Description_ValidatesCobIdsOnlyInCommunicationRecords(ushort index, string formula, bool invalid)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var objects = eds.ObjectDictionary.Objects;
        var record = objects[index] = objects[0x1800];
        if (index != 0x1800)
            objects.Remove(0x1800);
        record.SubObjects[0].DefaultValue = "3";
        record.SubObjects[1].DefaultValue = formula;
        record.SubObjects[3] = new() { DataType = 7, DefaultValue = "$NODEID+0x40000180" };
        var issues = CanOpenFile.Validate(eds, Compatible);
        issues.Count(i => i.Code == FdPdoParameter).Should().Be(invalid ? 1 : 0);
        issues.Should().NotContain(i => i.Code == FdValue);
    }

    [Theory]
    [InlineData("0xC0000180", "0x181", "bit 30")]
    [InlineData("0x181", "0x40000180", "bit 30")]
    [InlineData("0x181", "0x180", "Restricted CAN-ID")]
    [InlineData("0x181", "0x80000800", "11-bit")]
    public void Configuration_IdentifiesCobProblemInEitherValue(string factory, string configured, string reason)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var cob = model.ObjectDictionary.Objects[0x1800].SubObjects[1];
        cob.DefaultValue = factory;
        cob.ParameterValue = configured;
        var message = CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdPdoParameter)
            .Which.Message;
        message.Should().StartWith(factory == "0x181" ? "Configured value." : "Default value.").And.Contain(reason);
        if (configured == "0x40000180")
            message.Should().Contain("Table 223").And.Contain("Table 51");
    }

    [Theory]
    [InlineData("0x40000180", true)]
    [InlineData("0x40000181", false)]
    [InlineData("0xC0000180", false)]
    public void Rpdo_IgnoresBit30ButKeepsRestrictedIdentifierCheck(string value, bool restricted)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        var record = objects[0x1400] = objects[0x1800];
        record.Index = 0x1400;
        objects.Remove(0x1800);
        record.SubObjects[1].ParameterValue = value;
        foreach (var options in new[] { CanOpenValidationOptions.Default, CanOpenValidationOptions.Strict, Compatible })
        {
            var issues = CanOpenFile.Validate(model, options).Where(i => i.Path == "0x1400:01").ToList();
            issues.Should().NotContain(i => i.Message.Contains("bit 30"));
            if (restricted)
            {
                var issue = issues.Should().ContainSingle().Which;
                issue.Code.Should().Be(FdPdoParameter);
                issue.Severity.Should().Be(ValidationSeverity.Error);
                issue.Message.Should().Contain("Restricted CAN-ID");
            }
            else
                issues.Should().BeEmpty();
        }
    }

    [Fact]
    public void Configuration_DistinguishesDifferentValuesAndGroupsIdenticalOnes()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var cob = model.ObjectDictionary.Objects[0x1800].SubObjects[1];
        cob.DefaultValue = "0x40000181";
        cob.ParameterValue = "0x40000182";
        var issues = CanOpenFile.Validate(model, Compatible).Where(i => i.Code == FdPdoParameter).ToList();
        issues.Should().HaveCount(2);
        issues.Should().OnlyContain(i => i.Path == "0x1800:01" && i.Severity == ValidationSeverity.Error);
        issues.Should().ContainSingle(i => i.Message.StartsWith("Default value.") && i.Message.Contains("bit 30"));
        issues.Should().ContainSingle(i => i.Message.StartsWith("Configured value.") && i.Message.Contains("bit 30"));
        cob.ParameterValue = cob.DefaultValue;
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdPdoParameter)
            .Which.Message.Should().StartWith("Default and configured value.");
    }

    [Fact]
    public void Configuration_ChecksTheFactoryCobIdEvenWithAnOverride()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var cob = model.ObjectDictionary.Objects[0x1800].SubObjects[1];
        cob.DefaultValue = "$NODEID+0x680";
        CanOpenFile.Validate(model, Compatible).Should().BeEmpty();
        model.DeviceCommissioning.NodeId = 96;
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdPdoParameter);
        model.DeviceCommissioning.NodeId = 0;
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdPdoParameter);
    }

    [Fact]
    public void VariableProfiles_ReportOncePerSlotAndStillCheckSupportedIds()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenFdIoTests.DeclareProfiles(eds.ObjectDictionary);
        var slots = eds.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[0].DefaultValue = "2";
        slots[1].DefaultValue = "$NODEID+0x10000";
        slots[2] = new() { DataType = 7, DefaultValue = "$NODEID+0x10195" };
        var options = new CanOpenValidationOptions { FdCompatibility = true, CheckFdProfiles = true };
        var issues = CanOpenFile.Validate(eds, options);
        issues.Where(i => i.Code == FdProfileUnsupported).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1000:01", "0x1000:02");
        issues.Should().Contain(i => i.Code == FdLogicalDevice && i.Path == "0x1000:01");
        issues.Should().Contain(i => i.Code == FdProfile && i.Message.Contains("410-F"));

        var forced = new CanOpenValidationOptions { FdCompatibility = true, FdProfileOverride = 402 };
        CanOpenFile.Validate(eds, forced).Where(i => i.Code == FdProfileUnsupported)
            .Should().HaveCount(2).And.OnlyContain(i => i.Message.Contains("CiA 402"));
    }

    [Fact]
    public void Description_GroupsProfilesUsingOnlyDefaultsEvenWithStrayConfiguredValues()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var slot = eds.ObjectDictionary.Objects[0x1000].SubObjects[1];
        var options = new CanOpenValidationOptions { FdCompatibility = true, CheckFdProfiles = true };
        slot.DefaultValue = "$NODEID+0x10000";
        slot.ParameterValue = "402";
        var issues = CanOpenFile.Validate(eds, options);
        issues.Should().ContainSingle(i => i.Code == FdProfileUnsupported);
        issues.Should().Contain(i => i.Code == FdAttribute && i.Path == "0x1000:01");

        slot.DefaultValue = "402";
        slot.ParameterValue = "$NODEID+0x10000";
        eds.ObjectDictionary.Objects[0x650E] = new() { DataType = 7, DefaultValue = "$NODEID+0x0" };
        CanOpenFile.Validate(eds, options).Should().ContainSingle(i =>
            i.Code == FdProfileUnsupported && i.Message.Contains("CiA 402"));
    }

    [Fact]
    public void VariableFactoryProfile_KeepsTheConfiguredProfileNumber()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.DeviceCommissioning.NodeId = 0;
        var slot = model.ObjectDictionary.Objects[0x1000].SubObjects[1];
        slot.DefaultValue = "$NODEID+0x10000";
        slot.ParameterValue = "402";
        var options = new CanOpenValidationOptions { FdCompatibility = true, CheckFdProfiles = true };
        var warnings = CanOpenFile.Validate(model, options).Where(i => i.Code == FdProfileUnsupported).ToList();
        warnings.Should().HaveCount(2);
        warnings.Should().ContainSingle(i => i.Message.Contains("CiA 402"));
        warnings.Should().ContainSingle(i => i.Message.Contains("Factory default"));
        slot.ParameterValue = null;
        CanOpenFile.Validate(model, options).Should().ContainSingle(i => i.Code == FdProfileUnsupported);
    }

    [Fact]
    public void UnassignedNode_PrefersConfiguredProfileIssuesAcrossAllPossibleIds()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        CanOpenFdIoTests.DeclareProfiles(model.ObjectDictionary);
        model.DeviceCommissioning.NodeId = 0;
        var objects = model.ObjectDictionary.Objects;
        // The encoder type changes from 10 to 11 at ID 2. At ID 1 only the factory
        // capability is inconsistent. Type 11 also requires the configured high-resolution bit.
        objects[0x1000].SubObjects[1].DefaultValue = "$NODEID+0xAFFFE";
        objects[0x650E] = new() { DataType = 6, DefaultValue = "33", ParameterValue = "1" };
        var options = new CanOpenValidationOptions { FdCompatibility = true, FdProfileOverride = 406 };
        var issues = CanOpenFile.Validate(model, options);
        var issue = issues.Should().ContainSingle(i => i.Path == "0x650E" && i.Message.Contains("Inconsistent")).Which;
        issue.Message.Should().NotContain("Factory");
    }

    [Fact]
    public void LogicalDeviceChecks_ResolveBothFactoryAndConfiguredDeclarations()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        CanOpenFdIoTests.DeclareProfiles(model.ObjectDictionary);
        var slot = model.ObjectDictionary.Objects[0x1000].SubObjects[1];
        slot.DefaultValue = "$NODEID+0x1000";
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdLogicalDevice && i.Path == "0x1000:01");
        slot.ParameterValue = "0";
        CanOpenFile.Validate(model, Compatible).Should().ContainSingle(i => i.Code == FdLogicalDevice);
        var profiles = new CanOpenValidationOptions { FdCompatibility = true, CheckFdProfiles = true };
        slot.DefaultValue = "$NODEID+0x1018F";
        CanOpenFile.Validate(model, profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x6004");
        slot.ParameterValue = null;
        slot.DefaultValue = null;
        CanOpenFile.Validate(model, profiles).Should().NotContain(i => i.Code == FdProfile);
    }

    [Fact]
    public void Description_ChecksLogicalCountsForAllIdsAndReportsEachProblemOnce()
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        CanOpenFdIoTests.DeclareProfiles(eds.ObjectDictionary);
        var slots = eds.ObjectDictionary.Objects[0x1000].SubObjects;
        slots[1].DefaultValue = "$NODEID+0x0FFF";
        slots[2] = new() { DataType = 7, DefaultValue = "$NODEID+0x0" };
        var issues = CanOpenFile.Validate(eds, Compatible);
        issues.Should().ContainSingle(i => i.Code == FdLogicalDevice && i.Path == "0x1000:00");
        issues.Should().ContainSingle(i => i.Code == FdLogicalDevice && i.Path == "0x1000:01");
        slots[1].DefaultValue = "0x00010196";
        slots.Remove(2);
        eds.ObjectDictionary.Objects[0x650E] = new() { DataType = 7, DefaultValue = "$NODEID+0x0" };
        var profiles = new CanOpenValidationOptions { FdCompatibility = true, CheckFdProfiles = true };
        CanOpenFile.Validate(eds, profiles).Should().Contain(i => i.Code == FdProfile && i.Path == "0x600C");
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(null, " ")]
    [InlineData("\t", null)]
    public void EmptyPlaceholders_RequireOptInAndDoNotChangeTheModel(string? low, string? high)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var obj = eds.ObjectDictionary.Objects[0x2002] = new() { DataType = 9, LowLimit = low, HighLimit = high };
        CanOpenFile.Validate(eds, Compatible).Should().NotContain(i => i.Code == FdValue);
        CanOpenFile.Validate(eds).Should().ContainSingle(i => i.Path == "0x2002" && i.Code == FdValue);
        CanOpenFile.Validate(eds, CanOpenValidationOptions.Strict).Should().ContainSingle(i => i.Path == "0x2002" && i.Code == FdValue);
        obj.LowLimit.Should().Be(low);
        obj.HighLimit.Should().Be(high);
    }

    [Fact]
    public void Compatibility_StillChecksPopulatedLimitsAndDomainAttributes()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        objects[0x2002] = new() { DataType = 9, LowLimit = "A" };
        objects[0x2003] = new() { DataType = 9, LowLimit = "", HighLimit = "0" };
        objects[0x2004] = new() { ObjectType = CanOpenObjectType.Domain, DataType = 15, LowLimit = "",
            FdAccess = new(UsdoAccess.ReadOnly, null, Modification: false) };
        objects[0x1017].HighLimit = "249";
        var issues = CanOpenFile.Validate(model, Compatible);
        issues.Where(i => i.Code == FdValue).Select(i => i.Path).Should().BeEquivalentTo("0x2002", "0x2003", "0x1017");
        issues.Should().Contain(i => i.Code == FdAttribute && i.Path == "0x2004" && i.Message.Contains("DOMAIN"));
    }
}
