namespace EdsDcfNet.Tests;

using EdsDcfNet.Models;
using EdsDcfNet.Validation;
using static CanOpenFdReaderTests;
using static EdsDcfNet.Validation.ValidationIssueCodes;

public class CanOpenFdCompatibilityTests
{
    private static readonly CanOpenValidationOptions Compatible = new() { FdCompatibility = true };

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
