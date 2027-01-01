namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdHeartbeatTests
{
    private static CanOpenObject Consumers(string? first, string? last = "0") => new()
    {
        Index = 0x1016, ObjectType = 8, DataType = 7,
        SubObjects =
        {
            [0] = new() { DataType = 5, DefaultValue = "127", FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false) },
            [1] = Slot(first),
            [127] = Slot(last)
        }
    };

    private static CanOpenSubObject Slot(string? value) => new()
    {
        DataType = 7, DefaultValue = value, FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: true)
    };

    [Theory]
    [InlineData("0", null, 0)]
    [InlineData("0x10001", "0x7FFFFF", 0)]
    [InlineData("0x10000", "0", 1)]
    [InlineData("0x800001", null, 1)]
    [InlineData("0x10001", "0x01010001", 1)]
    [InlineData("65535", null, 1)]
    [InlineData(null, "0x70001", 1)]
    [InlineData("0x70001", "0", 0)]
    public void PackedValuesAndCommissionedNode(string? factory, string? actual, int errors)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        var consumers = config.ObjectDictionary.Objects[0x1016] = Consumers(factory);
        consumers.SubObjects[1].ParameterValue = actual;
        var issues = CanOpenFile.Validate(config).Where(i => i.Path.StartsWith("0x1016", StringComparison.Ordinal));
        issues.Should().HaveCount(errors).And.NotContain(i => i.Code != FdValue || i.Path != "0x1016:01");
    }

    [Theory]
    [InlineData("0x10000", "0x20001", true, false)]
    [InlineData("0x20001", "0x10000", false, true)]
    [InlineData("0x10000", "0x20000", true, true)]
    [InlineData("0x10000", "0x10000", true, true)]
    [InlineData("0x10000", null, true, false)]
    [InlineData("0x70001", null, true, false)]
    [InlineData("0x10001", "0x70001", false, true)]
    public void InvalidConsumersIdentifyTheDeclaredSource(string factory, string? actual, bool expectDefault, bool expectActual)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        var consumers = config.ObjectDictionary.Objects[0x1016] = Consumers(factory);
        consumers.SubObjects[1].ParameterValue = actual;
        AssertSources(CanOpenFile.Validate(config), "0x1016:01", expectDefault, expectActual);
    }

    [Theory]
    [InlineData("0x10002", "0", null, true, false)]
    [InlineData("0x20002", "0x20001", null, false, true)]
    [InlineData("0x20002", "0x30001", null, false, false)]
    [InlineData("0x10002", null, null, true, false)]
    [InlineData("0x10002", "0x10003", null, true, false)]
    [InlineData("0x10002", null, "0x10003", true, true)]
    [InlineData("0x10002", "0x20001", "0x20002", true, true)]
    public void DuplicateProducerViewsAreIndependent(string last, string? firstActual, string? lastActual,
        bool expectDefault, bool expectActual)
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        var array = config.ObjectDictionary.Objects[0x1016] = Consumers("0x10001", last);
        array.SubObjects[1].ParameterValue = firstActual;
        array.SubObjects[127].ParameterValue = lastActual;
        var findings = CanOpenFile.Validate(config);
        AssertSources(findings, "0x1016:7F", expectDefault, expectActual);
        findings.Should().NotContain(i => i.Path == "0x1016:7F" && !i.Message.Contains("Duplicate"));
    }

    private static void AssertSources(IEnumerable<ValidationIssue> findings, string path, bool expectDefault, bool expectActual)
    {
        var messages = findings.Where(i => i.Code == FdValue && i.Path == path).Select(i => i.Message).ToList();
        messages.Should().HaveCount((expectDefault ? 1 : 0) + (expectActual ? 1 : 0));
        messages.Count(m => m.StartsWith("Default value. ", StringComparison.Ordinal)).Should().Be(expectDefault ? 1 : 0);
        messages.Count(m => m.StartsWith("Configured value. ", StringComparison.Ordinal)).Should().Be(expectActual ? 1 : 0);
    }

    [Fact]
    public void UnassignedNodeDoesNotImplyProducerOne()
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        config.DeviceCommissioning.NodeId = 0;
        config.ObjectDictionary.Objects[0x1016] = Consumers("0x10001");
        CanOpenFile.Validate(config, new() { FdCompatibility = true })
            .Should().NotContain(i => i.Path.StartsWith("0x1016", StringComparison.Ordinal));
    }

    [Fact]
    public void FactoryDuplicateForOneNodeCannotHideConfiguredDuplicateForAnother()
    {
        var config = CanOpenFile.Xdc.ReadString(Probe);
        config.DeviceCommissioning.NodeId = 0;
        var array = config.ObjectDictionary.Objects[0x1016] = Consumers("$NODEID+0x5FFFE", "0x50002");
        array.SubObjects[1].ParameterValue = "0x50001";
        var options = new CanOpenValidationOptions { FdCompatibility = true };

        // Node 1 already has a factory collision. For node 3 only the override collides.
        AssertSources(CanOpenFile.Validate(config, options), "0x1016:7F", true, true);
        config.DeviceCommissioning.NodeId = 1;
        AssertSources(CanOpenFile.Validate(config, options), "0x1016:7F", true, false);
        config.DeviceCommissioning.NodeId = 3;
        AssertSources(CanOpenFile.Validate(config, options), "0x1016:7F", false, true);
    }

    [Fact]
    public void RelativeTimeoutChecksAllNodesWithoutAssumingSelf()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        model.ObjectDictionary.Objects[0x1016] = Consumers("$NODEID+0x1FFFE");
        CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Should().ContainSingle(i => i.Path == "0x1016:01").Which.Message.Should().Contain("time");
    }

    [Fact]
    public void MalformedArrayChecksCountTypeRightsAndSlots()
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var array = model.ObjectDictionary.Objects[0x1016] = Consumers("0");
        var subs = array.SubObjects;
        array.ObjectType = 9;
        subs.Remove(1);
        subs[0].DataType = 7;
        subs[0].DefaultValue = "128";
        subs[0].FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: true);
        subs[127].DataType = 5;
        subs[127].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Transmit, Modification: false);
        subs[128] = Slot(null);
        subs[255] = Slot(null);
        var findings = CanOpenFile.Validate(model);
        findings.Where(i => i.Code == FdType).Select(i => i.Path).Should().BeEquivalentTo("0x1016", "0x1016:00", "0x1016:7F");
        findings.Count(i => i.Code == FdAttribute).Should().Be(5);
        findings.Should().ContainSingle(i => i.Code == FdReserved && i.Path == "0x1016:80");
        findings.Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x1016:00");
        findings.Should().ContainSingle(i => i.Code == FdMandatory && i.Path == "0x1016:01");
        array.ObjectType = 8;
        array.DataType = 5;
        subs.Remove(0);
        CanOpenFile.Validate(model).Should().Contain(i => i.Code == FdType && i.Path == "0x1016");
    }
}
