namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdAccessRuleTests
{
    [Theory]
    [InlineData(0x1005, true)]
    [InlineData(0x1006, false)]
    [InlineData(0x1007, false)]
    [InlineData(0x1019, true)]
    [InlineData(0x1012, false)]
    [InlineData(0x1014, true)]
    [InlineData(0x1017, true)]
    [InlineData(0x1F80, true)]
    public void RoleObjects_CheckExplicitAccessEvenWithoutRole(ushort index, bool permitsConstant)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var obj = model.ObjectDictionary.Objects[0x1017];
        model.ObjectDictionary.Objects[index] = obj;
        var path = $"0x{index:X4}";
        int Count() => CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Count(i => i.Code == FdAttribute && i.Path == path);
        Count().Should().Be(0);
        obj.FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, ProcessDataAccess.None, false);
        Count().Should().Be(permitsConstant ? 0 : 2);
        obj.FdAccess = new(UsdoAccess.WriteOnly, ProcessDataAccess.Receive, ProcessDataAccess.Both, true);
        Count().Should().Be(3);
    }

    [Theory]
    [InlineData(0x1005)]
    [InlineData(0x1014)]
    [InlineData(0x1017)]
    [InlineData(0x1F80)]
    public void ConstantWithWritableAccess_ConflictsOnlyWhenExplicit(ushort index)
    {
        var model = CanOpenFile.Xdd.ReadString(Description);
        var obj = model.ObjectDictionary.Objects[index] = model.ObjectDictionary.Objects[0x1017];
        var path = $"0x{index:X4}";
        obj.FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: false);
        var issue = CanOpenFile.Validate(model, CanOpenValidationOptions.Strict)
            .Should().ContainSingle(i => i.Path == path && i.Code == FdAttribute).Which;
        issue.Message.Should().Contain("accessUSDO=rw").And.Contain("modification=true");
        issue.Severity.Should().Be(ValidationSeverity.Error);
        CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Should().ContainSingle(i => i.Path == path && i.Code == FdAttribute).Which.Severity.Should().Be(ValidationSeverity.Warning);
        obj.FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: true);
        CanOpenFile.Validate(model).Should().NotContain(i => i.Path == path && i.Code == FdAttribute);
    }

    [Fact]
    public void Rights_MessagesUseXmlTokens()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1001].FdAccess = new(UsdoAccess.None, ProcessDataAccess.None, Modification: true);
        objects[0x1017].FdAccess = new(UsdoAccess.None, ProcessDataAccess.Receive, Modification: true);
        objects[0x1006] = objects[0x1017];
        var messages = CanOpenFile.Validate(model).Where(i => i.Code == FdAttribute).Select(i => i.Message);
        messages.Should().Contain(["Expected accessUSDO=ro.", "Expected accessUSDO=rw.", "Expected accessUSDO=ro or rw.",
            "Expected accessPDO=t.", "Expected accessPDO=no."]);
    }

    [Fact]
    public void Compatibility_OnlySoftensLegacyAttributes()
    {
        var model = CanOpenFile.Xdc.ReadString(Probe);
        var objects = model.ObjectDictionary.Objects;
        objects[0x1001].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: false);
        objects[0x1018].SubObjects[1].FdAccess = new(UsdoAccess.ReadWrite, ProcessDataAccess.None, Modification: true);
        objects[0x1030].SubObjects[1].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.None, Modification: true);
        CanOpenFile.Validate(model).Should().HaveCount(5).And.OnlyContain(i => i.Severity == ValidationSeverity.Error);
        var roundTrip = CanOpenFile.Xdc.ReadString(CanOpenFile.Xdc.WriteToString(model));
        var issues = CanOpenFile.Validate(roundTrip, new() { FdCompatibility = true });
        issues.Should().ContainSingle(i => i.Severity == ValidationSeverity.Error).Which.Path.Should().Be("0x1018:01");
        issues.Count(i => i.Severity == ValidationSeverity.Warning).Should().Be(4);
        objects[0x1001].FdAccess = new(UsdoAccess.ReadOnly, ProcessDataAccess.Both, Modification: true);
        CanOpenFile.Validate(model, new() { FdCompatibility = true })
            .Should().ContainSingle(i => i.Path == "0x1001" && i.Severity == ValidationSeverity.Error);
    }
}
