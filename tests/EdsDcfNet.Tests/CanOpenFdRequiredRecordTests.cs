namespace EdsDcfNet.Tests;

using EdsDcfNet.Exceptions;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdRequiredRecordTests
{
    [Theory]
    [InlineData(0x1018)]
    [InlineData(0x1030)]
    [InlineData(0x1032)]
    public void RequiredEntry_AppliesToDescriptionsAndConfigurations(ushort index)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        var node = CanOpenFile.Xdc.ReadString(Probe);
        eds.ObjectDictionary.Objects[index].SubObjects.Remove(1);
        node.ObjectDictionary.Objects[index].SubObjects.Remove(1);
        var path = $"0x{index:X4}:01";
        CanOpenFile.Validate(eds).Should().ContainSingle(i => i.Code == FdMandatory && i.Path == path);
        CanOpenFile.Validate(node, new() { FdCompatibility = true }).Should().ContainSingle(i => i.Code == FdMandatory && i.Path == path);
        Assert.Throws<ModelValidationException>(() => CanOpenFile.Xdc.WriteToString(node, CanOpenWriteOptions.Validated));
    }

    [Theory]
    [InlineData(0x1018, "0", "1")]
    [InlineData(0x1018, "1", "5")]
    [InlineData(0x1030, "0", "1")]
    [InlineData(0x1030, "1", "255")]
    [InlineData(0x1030, "2", "1")]
    public void Highest_InvalidDeclarationCannotBeMasked(ushort index, string initial, string actual)
    {
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var count = node.ObjectDictionary.Objects[index].SubObjects[0];
        count.DefaultValue = initial;
        count.ParameterValue = actual;
        CanOpenFile.Validate(node).Should().ContainSingle(i => i.Code == FdValue && i.Path == $"0x{index:X4}:00");
    }

    [Theory]
    [InlineData(0x1018, 4)]
    [InlineData(0x1030, 254)]
    public void Highest_ExcludesStructureAndAcceptsUpperBoundary(ushort index, byte highest)
    {
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var entries = node.ObjectDictionary.Objects[index].SubObjects;
        entries[highest] = entries[1];
        entries[0xFF] = entries[1];
        entries[0].DefaultValue = null;
        entries[0].ParameterValue = highest.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var path = $"0x{index:X4}:00";
        CanOpenFile.Validate(node).Should().NotContain(i => i.Path == path);
        entries[0].ParameterValue = "1";
        CanOpenFile.Validate(node).Should().Contain(i => i.Path == path && i.Code == FdValue);
    }

    [Theory]
    [InlineData(0x1018, true)]
    [InlineData(0x1030, false)]
    public void MissingCount_DependsOnConstantDeclaration(ushort index, bool required)
    {
        var eds = CanOpenFile.Xdd.ReadString(Description);
        eds.ObjectDictionary.Objects[index].SubObjects[0].DefaultValue = null;
        CanOpenFile.Validate(eds, CanOpenValidationOptions.Strict).Any(i => i.Code == FdMandatory &&
            i.Path == $"0x{index:X4}:00").Should().Be(required);
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var count = model.ObjectDictionary.Objects[index].SubObjects[0];
        count.DefaultValue = "";
        count.ParameterValue = " ";
        CanOpenFile.Validate(model).Any(i => i.Code == FdMandatory).Should().Be(required);
        count.ParameterValue = "1";
        CanOpenFile.Validate(model).Should().BeEmpty();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OptionalIdentity_ReservedZeroInEitherView(byte sub)
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var entries = model.ObjectDictionary.Objects[0x1018].SubObjects;
        entries[0].DefaultValue = sub.ToString(System.Globalization.CultureInfo.InvariantCulture);
        entries[sub] = new() { DataType = 7, FdAccess = entries[1].FdAccess, DefaultValue = "0", ParameterValue = "1" };
        CanOpenFile.Validate(model).Should().ContainSingle().Which.Path.Should().Be($"0x1018:{sub:X2}");
        entries[sub].DefaultValue = "1";
        entries[sub].ParameterValue = "0x0";
        CanOpenFile.Validate(model, new() { FdCompatibility = true }).Should().ContainSingle()
            .Which.Severity.Should().Be(ValidationSeverity.Warning);
    }

    [Fact]
    public void ReservedErrorBitAndIdentitySlot_AreDiagnosedIndependently()
    {
        var node = CanOpenFile.Xdc.ReadString(Probe);
        var objects = node.ObjectDictionary.Objects;
        objects[0x1018].SubObjects[5] = objects[0x1018].SubObjects[1];
        var error = objects[0x1001];
        error.DefaultValue = "0x41";
        error.ParameterValue = "0";
        var issues = CanOpenFile.Validate(node);
        issues.Should().NotContain(i => i.Path == "0x1018:00");
        issues.Should().ContainSingle(i => i.Code == FdReserved && i.Path == "0x1018:05");
        issues.Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x1001");
        error.DefaultValue = "0";
        error.ParameterValue = "64";
        CanOpenFile.Validate(node).Should().ContainSingle(i => i.Code == FdValue && i.Path == "0x1001");
    }
}
