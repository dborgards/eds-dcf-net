namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;
using static EdsDcfNet.Models.UsdoAccess;
using static EdsDcfNet.Models.ProcessDataAccess;

public class CanOpenFdOptionalTests
{
    private static CanOpenSubObject Member(ushort type, UsdoAccess usdo, bool variable, string? value = null,
        ProcessDataAccess pdo = ProcessDataAccess.None) => new()
    {
        DataType = type, DefaultValue = value, FdAccess = new(usdo, pdo, Modification: variable)
    };

    private static CanOpenObject Group(ushort type, params CanOpenSubObject[] members)
    {
        var obj = new CanOpenObject { ObjectType = type >= 0x20 ? (byte)9 : (byte)8, DataType = type };
        obj.SubObjects[0] = Member(5, ReadOnly, false, members.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        for (byte i = 0; i < members.Length; i++)
            obj.SubObjects[(byte)(i + 1)] = members[i];
        return obj;
    }

    private static CanOpenObject History() => Group(0x26, Member(7, ReadOnly, true, "0x00010001"),
        Member(6, ReadWrite, true, "10"), Member(6, ReadWrite, true), Member(15, ReadOnly, true),
        Member(7, ReadWrite, true, "0xE0000007"));

    [Theory]
    [InlineData(0x1002, 7, ReadOnly, true, Transmit)]
    [InlineData(0x1008, 9, ReadOnly, false, ProcessDataAccess.None)]
    [InlineData(0x1009, 9, ReadOnly, false, ProcessDataAccess.None)]
    [InlineData(0x100A, 9, ReadOnly, false, ProcessDataAccess.None)]
    [InlineData(0x1013, 7, WriteOnly, true, Receive)]
    [InlineData(0x1013, 7, ReadOnly, true, Transmit)]
    [InlineData(0x1013, 7, ReadWrite, true, Both)]
    [InlineData(0x1015, 6, ReadWrite, true, ProcessDataAccess.None)]
    [InlineData(0x1024, 5, WriteOnly, true, ProcessDataAccess.None)]
    public void VariableRules(ushort index, ushort type, UsdoAccess usdo, bool variable, ProcessDataAccess pdo)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var obj = model.ObjectDictionary.Objects[index] = new()
            { ObjectType = 7, DataType = type, FdAccess = new(usdo, pdo, Modification: variable) };
        CanOpenFile.Validate(model).Should().BeEmpty();
        obj.DataType = 8;
        obj.FdAccess = new(UsdoAccess.None, ProcessDataAccess.None, Modification: !variable);
        var issues = CanOpenFile.Validate(model);
        issues.Should().Contain(i => i.Code == FdType);
        issues.Count(i => i.Code == FdAttribute).Should().Be(pdo == ProcessDataAccess.None ? 2 : 3);
        obj.ObjectType = 9;
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdType);
    }

    [Theory]
    [InlineData(0x1010, 7, "7", "0x65766173", "8")]
    [InlineData(0x1011, 7, "1", "0x64616F6C", "2")]
    [InlineData(0x1028, 7, "0x80000000", "0x80000180", "0x180")]
    [InlineData(0x1028, 7, "0x81", "0x20000800", "0x40000081")]
    [InlineData(0x1029, 5, "2", "128", "3")]
    [InlineData(0x1029, 5, "255", "0", "127")]
    [InlineData(0x1040, 7, "0x00FF7F01", "0x00FFFFFF", "0x00FF8001")]
    [InlineData(0x1041, 7, "0x0001007F", "0x007F80FF", "0x01010001")]
    [InlineData(0x1041, 7, "0x0001007F", "0x007F80FF", "0x00010000")]
    public void ArrayRules(ushort index, ushort type, string factory, string actual, string invalid)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var entry = Member(type, index >= 0x1040 ? ReadOnly : ReadWrite, true, factory);
        model.ObjectDictionary.Objects[index] = Group(type, entry);
        entry.ParameterValue = actual;
        CanOpenFile.Validate(model).Should().BeEmpty();
        entry.DefaultValue = invalid;
        entry.ParameterValue = invalid;
        var errors = CanOpenFile.Validate(model).Where(i => i.Code == FdValue).ToList();
        errors.Should().HaveCount(2).And.OnlyContain(i => i.Path == $"0x{index:X4}:01");
        errors.Select(i => i.Message).Distinct().Should().HaveCount(2);
    }

    [Theory]
    [InlineData(0x1040)]
    [InlineData(0x1041)]
    public void RouterArraysEndAtSlot127(ushort index)
    {
        // CiA 1301 v1.1.0 Tables 207 and 210. The port field itself can reach FFh.
        var model = CanOpenFile.Xdd.ReadString(Description);
        var entries = Enumerable.Range(1, 127).Select(i =>
            Member(7, ReadOnly, true, FormattableString.Invariant($"0x00{i:X2}{i:X2}01"))).ToArray();
        var table = model.ObjectDictionary.Objects[index] = Group(7, entries);
        CanOpenFile.Validate(model, CanOpenValidationOptions.Strict).Should().BeEmpty();

        table.SubObjects[128] = Member(7, ReadOnly, true, "0x00FFFFFF");
        table.SubObjects[254] = Member(7, ReadOnly, true, "0x00FFFFFF");
        CanOpenFile.Validate(model).Where(i => i.Code == FdReserved).Select(i => i.Path)
            .Should().BeEquivalentTo($"0x{index:X4}:80", $"0x{index:X4}:FE");
        table.SubObjects[0].DefaultValue = "128";
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdValue && i.Path == $"0x{index:X4}:00");
    }

    [Fact]
    public void SignaturesAreWritesOnlyAndRelativeConsumerIsChecked()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1010] = Group(7, Member(7, ReadWrite, true, "0x65766173"));
        objects[0x1011] = Group(7, Member(7, ReadWrite, true, "0x64616F6C"));
        objects[0x1028] = Group(7, Member(7, ReadOnly, false, "$NODEID+0x100"));
        objects[0x1016] = Group(7, Member(7, ReadWrite, true, "0x10001"));
        CanOpenFile.Validate(model, new() { FdCompatibility = true }).Where(i => i.Code == FdValue).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1010:01", "0x1011:01", "0x1028:01");
    }

    [Theory]
    [InlineData(0x1023, 0x25, true)]
    [InlineData(0x1025, 0x24, false)]
    public void OsRecords(ushort index, ushort type, bool variable)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var record = model.ObjectDictionary.Objects[index] = Group(type, Member(10, WriteOnly, true),
            Member(5, ReadOnly, variable), Member(10, ReadOnly, variable));
        CanOpenFile.Validate(model).Should().BeEmpty();
        record.ObjectType = 8;
        record.SubObjects[1] = Member(10, ReadOnly, true);
        record.SubObjects[2].DataType = 7;
        record.SubObjects.Remove(3);
        record.SubObjects[4] = Member(5, ReadOnly, variable);
        var issues = CanOpenFile.Validate(model);
        foreach (var code in new[] { FdType, FdAttribute, FdMandatory, FdReserved })
            issues.Should().Contain(i => i.Code == code);
    }

    [Fact]
    public void PromptAndConfigurationRequireSecondEntry()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1020] = Group(7, Member(7, ReadWrite, true), Member(7, ReadWrite, true));
        objects[0x1026] = Group(5, Member(5, WriteOnly, true, pdo: Receive),
            Member(5, ReadOnly, true, pdo: Transmit), Member(5, ReadOnly, true, pdo: Transmit));
        CanOpenFile.Validate(model).Should().BeEmpty();
        objects[0x1026].SubObjects[1] = Member(5, ReadWrite, true, pdo: Transmit);
        objects[0x1026].SubObjects.Remove(2);
        objects[0x1020].SubObjects.Remove(2);
        var issues = CanOpenFile.Validate(model);
        issues.Count(i => i.Code == FdAttribute).Should().Be(2);
        issues.Where(i => i.Code == FdMandatory).Select(i => i.Path).Should().BeEquivalentTo("0x1026:02", "0x1020:02");
    }

    [Theory]
    [InlineData("0", null, false)]
    [InlineData(null, "0", false)]
    [InlineData("0", "0", false)]
    [InlineData("1", null, true)]
    [InlineData("1", "0", true)]
    [InlineData("0", "1", true)]
    [InlineData("2", "2", true)]
    public void FirstModuleRequiredOnlyForNonemptyViews(string? factory, string? actual, bool missing)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        var modules = config.ObjectDictionary.Objects[0x1027] = Group(6);
        modules.SubObjects[0].DefaultValue = factory;
        modules.SubObjects[0].ParameterValue = actual;
        var findings = CanOpenFile.Validate(config, CanOpenValidationOptions.Strict);
        if (missing)
        {
            var issue = findings.Should().ContainSingle().Which;
            issue.Path.Should().Be("0x1027:01");
            issue.Code.Should().Be(FdMandatory);
        }
        else
            findings.Should().BeEmpty();
    }

    [Fact]
    public void MissingModuleCountIsNotAnEmptyList()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var modules = model.ObjectDictionary.Objects[0x1027] = Group(6);
        modules.SubObjects[0].DefaultValue = null;
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Path.Should().Be("0x1027:00");
        modules.SubObjects[0].DefaultValue = "0";
        CanOpenFile.Validate(model).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HistoryProcessingAllowsEitherModificationWithReadWriteAccess(bool compatible)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var history = model.ObjectDictionary.Objects[0x1031] = History();
        var options = new CanOpenValidationOptions { FdCompatibility = compatible };
        var processing = history.SubObjects[5];
        processing.FdAccess = new(ReadWrite, ProcessDataAccess.None, Modification: false);
        CanOpenFile.Validate(model, options).Should().BeEmpty();
        processing.FdAccess = processing.FdAccess with { Modification = true };
        CanOpenFile.Validate(model, options).Should().BeEmpty();
        processing.FdAccess = new(ReadOnly, ProcessDataAccess.None, Modification: false);
        var issue = CanOpenFile.Validate(model, options).Should().ContainSingle().Which;
        issue.Path.Should().Be("0x1031:05");
        issue.Code.Should().Be(FdAttribute);
        issue.Severity.Should().Be(ValidationSeverity.Error);
        issue.Message.Should().Contain("accessUSDO=rw");
    }

    [Fact]
    public void HistoryCommandAndInputRemainVariable()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var history = model.ObjectDictionary.Objects[0x1031] = History();
        foreach (byte slot in new byte[] { 2, 3 })
            history.SubObjects[slot].FdAccess = new(ReadWrite, ProcessDataAccess.None, Modification: false);
        CanOpenFile.Validate(model, CanOpenValidationOptions.Strict)
            .Where(i => i.Code == FdAttribute && i.Message.Contains("modification=true")).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1031:02", "0x1031:03");
    }

    [Fact]
    public void ConnectedModulesCanBeEmptyButMustBeConsecutive()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var modules = model.ObjectDictionary.Objects[0x1027] = Group(6, Member(6, ReadOnly, false));
        var count = modules.SubObjects[0];
        count.ParameterValue = "0";
        CanOpenFile.Validate(model).Should().BeEmpty();
        count.ParameterValue = "3";
        modules.SubObjects[3] = Member(6, ReadOnly, false);
        CanOpenFile.Validate(model).Should().ContainSingle(i => i.Path == "0x1027:00" && i.Code == FdValue);
        count.DefaultValue = count.ParameterValue = null;
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdMandatory && i.Path == "0x1027:00");
        count.DefaultValue = "255";
        for (byte k = 2; k < 255; k++)
            modules.SubObjects[k] = Member(6, ReadOnly, false);
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdValue && i.Path == "0x1027:00");
        modules.SubObjects.Remove(0);
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdType && i.Path == "0x1027:00");
    }

    [Fact]
    public void ActiveHistoryValidatesBothViews()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var history = model.ObjectDictionary.Objects[0x1031] = History();
        CanOpenFile.Validate(model).Should().BeEmpty();
        history.SubObjects[1].DefaultValue = "0x10002";
        history.SubObjects[2].ParameterValue = "11";
        history.SubObjects[5].DefaultValue = "0x01000000";
        CanOpenFile.Validate(model).Where(i => i.Code == FdValue).Select(i => i.Path)
            .Should().BeEquivalentTo("0x1031:01", "0x1031:02", "0x1031:05");
        history.DataType = 0;
        CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Should().Contain(i => i.Path == "0x1031" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void OnlyCompleteLegacyHistoryMayUseTypeZero()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var objects = model.ObjectDictionary.Objects;
        var history = objects[0x1031] = History();
        ValidationSeverity Severity(bool compatible = true) => CanOpenFile.Validate(model, new() { FdCompatibility = compatible })
            .Single(i => i.Path == "0x1031" && i.Code == FdType).Severity;
        history.DataType = 0;
        Severity().Should().Be(ValidationSeverity.Error);
        objects[0x1030].SubObjects[1].DefaultValue = "0x51500100";
        Severity(false).Should().Be(ValidationSeverity.Error);
        Severity().Should().Be(ValidationSeverity.Warning);
        history.DataType = 7;
        Severity().Should().Be(ValidationSeverity.Error);
        history.DataType = 0;
        history.ObjectType = 8;
        Severity().Should().Be(ValidationSeverity.Error);
        history.ObjectType = 9;
        history.SubObjects[2].DataType = 7;
        Severity().Should().Be(ValidationSeverity.Error);
        history.SubObjects.Remove(2);
        Severity().Should().Be(ValidationSeverity.Error);
        objects.Remove(0x1030);
        Severity().Should().Be(ValidationSeverity.Error);
    }
}
