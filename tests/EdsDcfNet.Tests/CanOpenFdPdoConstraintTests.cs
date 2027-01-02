namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdPdoConstraintTests
{
    [Theory]
    [InlineData(0x1400, 5)]
    [InlineData(0x1800, 6)]
    public void Communication_ChecksCountAndPermissions(ushort index, byte last)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        var entries = (objects[index] = objects[0x1800]).SubObjects;
        entries[last] = new() { DataType = last == 5 ? (ushort)6 : (ushort)5, FdAccess = entries[1].FdAccess };
        var path = $"0x{index:X4}:00";
        CanOpenFile.Validate(model).Should().Contain(i => i.Path == path && i.Code == FdValue);
        entries[0].DefaultValue = last.ToString(System.Globalization.CultureInfo.InvariantCulture);
        CanOpenFile.Validate(model).Should().NotContain(i => i.Path == path);
        entries[0].ParameterValue = "1";
        entries[0].FdAccess = entries[1].FdAccess;
        CanOpenFile.Validate(model).Count(i => i.Path == path).Should().Be(3);
    }

    [Theory]
    [InlineData(0x1400, 6)]
    [InlineData(0x1800, 7)]
    [InlineData(0x1800, 4)]
    public void Communication_RequiresCountAndIgnoresReservedSlots(ushort index, byte reserved)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        var entries = (objects[index] = objects[0x1800]).SubObjects;
        var path = $"0x{index:X4}:00";
        entries[0].DefaultValue = null;
        CanOpenFile.Validate(model, CanOpenValidationOptions.Strict)
            .Should().ContainSingle(i => i.Code == FdMandatory && i.Path == path);
        entries[0].ParameterValue = "2";
        entries[reserved] = entries[2];
        var issues = CanOpenFile.Validate(model);
        issues.Should().NotContain(i => i.Path == path);
        issues.Should().Contain(i => i.Code == FdPdoParameter && i.Path == $"0x{index:X4}:{reserved:X2}");
    }

    [Theory]
    [InlineData("0", null, FdMandatory)]
    [InlineData("1", null, FdMapping)]
    [InlineData("1", "0", FdMapping)]
    [InlineData("0", "1", FdMapping)]
    [InlineData("1", "1", FdMapping)]
    public void MissingFirstMapping_IsReportedOnceAcrossViews(string initial, string? actual, string code)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        model.DeviceInfo.Granularity = 8;
        var entries = model.ObjectDictionary.Objects[0x1A00].SubObjects;
        entries.Remove(1);
        entries[0].DefaultValue = initial;
        entries[0].ParameterValue = actual;
        CanOpenFile.Validate(model).Should().ContainSingle(i => i.Path == "0x1A00:01")
            .Which.Code.Should().Be(code);
    }

    [Fact]
    public void Mapping_SlotsAndTargetsHaveDistinctBounds()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var entries = model.ObjectDictionary.Objects[0x1A00].SubObjects;
        entries[64] = entries[2];
        entries[0xFF] = new() { SubIndex = 0xFF, DataType = 7, DefaultValue = "0x2109", FdAccess = entries[2].FdAccess };
        CanOpenFile.Validate(model).Should().BeEmpty();
        entries[65] = entries[2];
        entries[1].DefaultValue = "0x2000FF40";
        entries[1].FdAccess = new(UsdoAccess.WriteOnly, ProcessDataAccess.Transmit, Modification: true);
        var findings = CanOpenFile.Validate(model);
        findings.Should().ContainSingle(i => i.Code == FdReserved && i.Path == "0x1A00:41");
        findings.Should().ContainSingle(i => i.Code == FdMapping && i.Message.Contains("FFh"));
        findings.Count(i => i.Code == FdAttribute && i.Path == "0x1A00:01").Should().Be(2);
        entries[0].DefaultValue = "0";
        entries.Remove(1);
        CanOpenFile.Validate(model).Should().Contain(i => i.Path == "0x1A00:01" && i.Code == FdMandatory);
    }

    [Fact]
    public void FixedMapping_ComparesOnlyActiveOverridesByValue()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var entries = model.ObjectDictionary.Objects[0x1A00].SubObjects;
        entries[0].ParameterValue = "0x02";
        entries[1].ParameterValue = "536870976";
        entries[3] = new() { DataType = 7, FdAccess = entries[1].FdAccess, DefaultValue = "0", ParameterValue = "1" };
        CanOpenFile.Validate(model).Should().BeEmpty();
        entries[0].ParameterValue = "1";
        entries[1].ParameterValue = entries[2].DefaultValue;
        CanOpenFile.Validate(model).Where(i => i.Code == FdMapping).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1A00:00", "0x1A00:01");
        model.DeviceInfo.Granularity = 8;
        CanOpenFile.Validate(model).Should().BeEmpty();
    }

    [Theory]
    [InlineData("0x51500100", "2", "$NODEID+0x40000180", false)]
    [InlineData("0x51500100", "1", "$NODEID+0x40000180", true)]
    [InlineData("0x51500100", "1", "$NODEID+0xC0000180", true)]
    [InlineData("0x51500100", "1", "$NODEID+0x40000280", false)]
    [InlineData("0x51500100", "1", "$NODEID+0x4000017F", false)]
    [InlineData("0x51500100", "1", "0x40000181", false)]
    [InlineData("0x51500100", "0", "$NODEID+0x40000180", false)]
    [InlineData("0x51500100", "255", "$NODEID+0x40000180", false)]
    [InlineData("0x51500110", "1", "$NODEID+0x40000180", false)]
    [InlineData(null, "1", "$NODEID+0x40000180", false)]
    public void LegacyWarning_IsScopedToObservedTemplates(string? version, string count, string value, bool warn)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1800].SubObjects[1].DefaultValue = value;
        objects[0x1030].SubObjects[0].DefaultValue = count;
        objects[0x1030].SubObjects[1].DefaultValue = version;
        var issues = CanOpenFile.Validate(model, new() { FdCompatibility = true });
        issues.Should().ContainSingle(i => i.Code == FdPdoParameter).Which.Severity
            .Should().Be(warn ? ValidationSeverity.Warning : ValidationSeverity.Error);
        CanOpenFile.Validate(model).Should().Contain(i => i.Path == "0x1800:01" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void AmbiguousEdition_NeverDowngradesBit30()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1800].SubObjects[1].DefaultValue = "$NODEID+0x40000180";
        var array = objects[0x1030];
        var entries = array.SubObjects;
        entries[1].DefaultValue = "0x51500100";
        entries[0xFF] = new();
        void Expect(bool warning = false)
        {
            var issue = CanOpenFile.Validate(model, new() { FdCompatibility = true })
                .Should().ContainSingle(i => i.Code == FdPdoParameter).Which;
            issue.Severity.Should().Be(warning ? ValidationSeverity.Warning : ValidationSeverity.Error);
            issue.Message.Contains("unverified").Should().Be(warning);
        }

        Expect(true);
        entries[2] = new() { DataType = 7, DefaultValue = "0x19100300" };
        Expect();
        entries[0].DefaultValue = "2";
        Expect(true);
        entries[2].DefaultValue = "0x51500110";
        Expect();
        entries[2].DefaultValue = "0x51500100";
        Expect();
        entries[2].DefaultValue = null;
        Expect(true);
        entries.Remove(2);
        entries[0].DefaultValue = "1";
        entries[1].DefaultValue = null;
        Expect();
        entries[1].DefaultValue = "0x51500100";
        entries[1].ParameterValue = "0x51500110";
        Expect();
        entries[1].ParameterValue = null;
        entries[1].DataType = 6;
        Expect();
        entries.Remove(1);
        Expect();
        entries[0].DefaultValue = null;
        Expect();
        entries[0].DataType = 6;
        Expect();
        entries.Remove(0);
        Expect();
        array.DataType = 6;
        Expect();
        array.ObjectType = 9;
        Expect();
        objects.Remove(0x1030);
        Expect();
    }
}
